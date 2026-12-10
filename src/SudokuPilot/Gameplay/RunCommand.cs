using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using SudokuPilot.Capture;
using SudokuPilot.Recognition;
using SudokuPilot.Solver;

namespace SudokuPilot.Gameplay;

internal static class RunCommand
{
    private const string Usage = "Usage: SudokuPilot run [--mode auto|classic|irregular|ice-breaker] [--dry-run] "
        + "[--input IMAGE] [--board X,Y,WIDTH,HEIGHT] [--interval-ms N]";

    public static int Run(string[] args, TextWriter output, TextWriter messages, CancellationToken cancellationToken, ILogger? logger)
    {
        if (args is ["--help" or "-h"])
        {
            output.WriteLine(Usage);
            output.WriteLine("Open a game board and switch to it within eight seconds. F8 pauses or resumes, Esc stops.");
            return 0;
        }

        int entries = 0;
        int attempts = 0;
        GameMode mode = GameMode.Unknown;
        var timer = Stopwatch.StartNew();
        try
        {
            var options = new CliOptions(args, ["--mode", "--input", "--board", "--interval-ms"], ["--dry-run"]);
            mode = BoardReader.ParseMode(options.Value("--mode"));
            bool dryRun = options.Has("--dry-run");
            string? input = options.Value("--input");
            Rectangle? manualBounds = CaptureCommand.ParseBounds(options.Value("--board"));
            int interval = ParseInterval(options.Value("--interval-ms"));

            if (input is not null)
            {
                if (!dryRun) throw new ArgumentException("An image input requires --dry-run.");
                using var image = new Bitmap(input);
                var pixels = new PixelImage(image);
                BoardGeometry geometry = Locate(pixels, manualBounds, cancellationToken)
                    ?? throw new InvalidOperationException("No complete 9×9 board was detected in the input image.");
                ObservedBoard observation = BoardReader.Read(pixels, geometry, mode, cancellationToken);
                GameHud? offlineHud = geometry.Bounds.Top >= 45
                    ? GameHudReader.TryCreate()?.Read(pixels, geometry, cancellationToken) : null;
                return DryRun(observation, offlineHud, output, cancellationToken);
            }

            if (!dryRun) messages.WriteLine("Waiting for Microsoft Sudoku. F8 pauses or resumes, Esc stops.");
            var desktop = new WindowsDesktop();
            WindowPosition position = desktop.WaitForGame(cancellationToken);
            var hudReader = new GameHudReader(new GameTextReader());
            LiveFrame frame = Observe(position);
            for (int retry = 0; retry < 2 && frame.Board is null && frame.End == GameEnd.None; retry++)
            {
                cancellationToken.WaitHandle.WaitOne(150);
                frame = Observe(desktop.ReadPosition(position.Handle));
            }
            if (frame.End == GameEnd.Complete) return Finish("complete", null, 0);

            ObservedBoard board = RequireActive(frame, mode);
            mode = board.Mode;
            if (dryRun) return DryRun(board, frame.Hud, output, cancellationToken);

            using var control = new RunControl(messages, cancellationToken);
            frame = Observe(desktop.ReadPosition(position.Handle));
            if (frame.End == GameEnd.Complete) return Finish("complete", null, 0);
            board = RequireActive(frame, mode);
            while (entries < SudokuBoard.CellCount)
            {
                if (control.Check()) RefreshAfterPause();
                SolveResult solved = Solve(board, cancellationToken);
                IcePlan? ice = mode == GameMode.IceBreaker ? IcePlanner.Plan(board, solved, frame.Hud?.Ice, cancellationToken) : null;
                FillSuggestion? action = ice is not null ? ice.Next
                    : GameInteraction.Plan(board, solved, frame.Hud?.Challenge).FirstOrDefault();
                if (action is null)
                {
                    if (board.Cells.All(cell => cell.Reading.Digit is > 0)
                        || frame.Hud?.Ice is { } goal && goal.Cleared == goal.Goal)
                    {
                        frame = WaitForEnd(position.Handle);
                        if (frame.End == GameEnd.Complete) return Finish("complete", null, 0);
                    }
                    return Finish("stopped", ice?.Reason ?? solved.Reason ?? "There is no reliable next entry or confirmed completion.", 1);
                }

                int row = action.Row - 1;
                int column = action.Column - 1;
                position = frame.Position;
                desktop.Click(position, board.Geometry.Center(row, column));
                if (control.Wait(135))
                {
                    RefreshAfterPause();
                    continue;
                }
                using (Bitmap selection = desktop.Capture(position))
                {
                    var pixels = new PixelImage(selection);
                    Rectangle cell = board.Geometry.Cell(row, column);
                    if (!GameInteraction.CellIsSelected(pixels, cell)
                        || DigitReader.Read(pixels, cell, mode == GameMode.Irregular).State != DigitState.Blank)
                        return Finish("stopped", $"Could not confirm selection of empty R{action.Row}C{action.Column}.", 1);

                    Point button = GameInteraction.FindNumberButton(pixels, board.Geometry, action.Digit)
                        ?? throw new InvalidOperationException($"The game's number button {action.Digit} is unavailable.");
                    if (control.Check())
                    {
                        RefreshAfterPause();
                        continue;
                    }
                    desktop.Click(position, button);
                }
                attempts++;
                logger?.LogInformation("Sent {Digit} to R{Row}C{Column}; checking game response.", action.Digit, action.Row, action.Column);

                frame = WaitForEntry(position.Handle, frame, action);
                entries++;
                if (frame.End == GameEnd.Complete) return Finish("complete", null, 0);
                board = RequireActive(frame, mode);
            }
            return Finish("stopped", "The maximum number of board entries was reached.", 1);

            void RefreshAfterPause()
            {
                frame = Observe(desktop.ReadPosition(position.Handle));
                board = RequireActive(frame, mode);
            }

            LiveFrame Observe(WindowPosition window)
            {
                using Bitmap screenshot = desktop.Capture(window);
                var pixels = new PixelImage(screenshot);
                BoardGeometry? geometry = Locate(pixels, manualBounds, cancellationToken);
                if (geometry is null) return new(window, null, null, hudReader.ReadEnd(pixels, cancellationToken));

                GameHud hud = hudReader.Read(pixels, geometry, cancellationToken);
                if (hud.Mode == GameMode.Unknown || (!hud.HasActiveTitle && !hud.HasTimer && hud.Challenge is null && hud.Ice is null))
                    return new(window, null, hud, hudReader.ReadEnd(pixels, cancellationToken));

                GameMode requested = mode == GameMode.Unknown ? hud.Mode : mode;
                var observed = BoardReader.Read(pixels, geometry, requested, cancellationToken);
                return new(window, observed, hud, GameEnd.None);
            }

            LiveFrame WaitForEntry(nint handle, LiveFrame previous, FillSuggestion action)
            {
                var waiting = Stopwatch.StartNew();
                if (control.Wait(Math.Max(interval, mode == GameMode.IceBreaker ? 700 : 280))) waiting.Restart();
                int stableReads = 0;
                while (waiting.Elapsed < TimeSpan.FromSeconds(6))
                {
                    var candidate = Observe(desktop.ReadPosition(handle));
                    if (candidate.End == GameEnd.Complete) return candidate;
                    if (candidate.End is GameEnd.Failed or GameEnd.Interrupted)
                        throw new InvalidOperationException($"The game reported {candidate.End.ToString().ToLowerInvariant()}.");

                    if (candidate.Board is not null && candidate.Hud?.Mode == mode
                        && GameInteraction.MatchesReadback(previous.Board!, candidate.Board, action)
                        && (mode == GameMode.IceBreaker
                            ? IcePlanner.MatchesReadback(previous.Board!, candidate.Board, action, previous.Hud?.Ice, candidate.Hud.Ice)
                            : ChallengeStillActive(previous.Hud?.Challenge, candidate.Hud.Challenge)))
                    {
                        if (++stableReads >= 2 && waiting.ElapsedMilliseconds >= 650) return candidate;
                    }
                    else
                    {
                        stableReads = 0;
                    }
                    if (control.Wait(160)) waiting.Restart();
                }
                throw new InvalidOperationException($"Game readback could not confirm R{action.Row}C{action.Column} = {action.Digit} or a win.");
            }

            LiveFrame WaitForEnd(nint handle)
            {
                var waiting = Stopwatch.StartNew();
                LiveFrame current = Observe(desktop.ReadPosition(handle));
                while (current.End == GameEnd.None && waiting.Elapsed < TimeSpan.FromSeconds(5))
                {
                    if (control.Wait(180)) waiting.Restart();
                    current = Observe(desktop.ReadPosition(handle));
                }
                return current;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or ExternalException or IOException
            or UnauthorizedAccessException or InvalidOperationException)
        {
            messages.WriteLine(ex.Message);
            return Finish("stopped", ex.Message, attempts == 0 ? 2 : 1);
        }

        int Finish(string status, string? reason, int exitCode)
        {
            output.WriteLine(JsonSerializer.Serialize(new
                { Status = status, Mode = mode, Entries = entries, InputAttempts = attempts, Reason = reason, ElapsedMilliseconds = timer.Elapsed.TotalMilliseconds },
                RecognizeCommand.Json));
            return exitCode;
        }
    }

    private static bool ChallengeStillActive(ChallengeProgress? before, ChallengeProgress? after)
    {
        if (before is null) return after is null || after.Completed < after.Goal;
        return after is not null && after.Unit == before.Unit && after.Goal == before.Goal
            && after.Completed >= before.Completed && after.Completed < after.Goal
            && (before.Mistakes is null || after.Mistakes == before.Mistakes);
    }

    private static int DryRun(ObservedBoard board, GameHud? hud, TextWriter output, CancellationToken cancellationToken)
    {
        SolveResult solved = Solve(board, cancellationToken);
        IcePlan? ice = board.Mode == GameMode.IceBreaker ? IcePlanner.Plan(board, solved, hud?.Ice, cancellationToken) : null;
        FillSuggestion[] actions = ice switch
        {
            null => GameInteraction.Plan(board, solved, hud?.Challenge),
            { Next: { } step } => [step],
            _ => []
        };
        output.WriteLine(JsonSerializer.Serialize(new
        {
            Status = "dryRun",
            board.Mode,
            Board = CaptureCommand.Box(board.Geometry.Bounds),
            Cells = board.Cells.Select(cell => cell.Reading.SolverValue).Chunk(9),
            Regions = Enumerable.Range(0, 81).Select(index => board.Regions![index]).Chunk(9),
            Hud = hud,
            Solve = solved.Status,
            Reason = solved.Reason ?? ice?.Reason,
            IcePlanMoves = ice?.PlannedMoves,
            Actions = actions,
            Entries = 0,
            InputAttempts = 0
        }, RecognizeCommand.Json));
        return solved.Status is SolveStatus.Invalid or SolveStatus.Unsolvable || ice is { Next: null } ? 1 : 0;
    }

    private static SolveResult Solve(ObservedBoard board, CancellationToken cancellationToken)
    {
        SudokuBoard puzzle = board.ToPuzzle()
            ?? throw new InvalidOperationException("A valid region map for the observed mode is required.");
        return SudokuSolver.Solve(puzzle, cancellationToken);
    }

    private static ObservedBoard RequireActive(LiveFrame frame, GameMode expected)
    {
        if (frame.End != GameEnd.None || frame.Board is null || frame.Hud is null)
            throw new InvalidOperationException("A live, unobstructed numeric game board is required.");
        if (expected != GameMode.Unknown && frame.Hud.Mode != expected)
            throw new InvalidOperationException("The displayed game mode differs from the requested mode.");
        if (frame.Board.Regions is null)
            throw new InvalidOperationException("The game board does not have a verified region map.");
        if (frame.Board.Cells.Any(cell => !cell.HasIce && cell.Reading.State == DigitState.Unknown))
            throw new InvalidOperationException("A visible digit or cell state could not be confirmed.");
        return frame.Board;
    }

    private static BoardGeometry? Locate(PixelImage pixels, Rectangle? bounds, CancellationToken token)
    {
        if (bounds is null) return BoardLocator.Locate(pixels, token);
        if (!BoardGeometry.IsValid(bounds.Value, new Size(pixels.Width, pixels.Height)))
            throw new ArgumentException("The manual board must be nearly square and fully inside the image.");
        return new BoardGeometry(bounds.Value);
    }

    private static int ParseInterval(string? value)
    {
        if (value is null) return 300;
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int milliseconds)
            || milliseconds is < 100 or > 2500)
            throw new ArgumentException("--interval-ms must be between 100 and 2500.");
        return milliseconds;
    }

    private sealed record LiveFrame(WindowPosition Position, ObservedBoard? Board, GameHud? Hud, GameEnd End);
}
