using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Text.Json;
using SudokuPilot.Capture;
using SudokuPilot.Recognition;
using SudokuPilot.Solver;

namespace SudokuPilot.Gameplay;

internal static class RunCommand
{
    private const string Usage = "Usage: SudokuPilot run [--mode auto|classic|irregular|ice-breaker] [--dry-run] "
        + "[--input IMAGE] [--board X,Y,WIDTH,HEIGHT] [--interval-ms N]" + PlaySpeed.Usage + GameTimeouts.Usage;

    public static int Run(string[] args, TextWriter output, TextWriter messages, CancellationToken cancellationToken, ILogger? logger)
    {
        if (args is ["--help" or "-h"])
        {
            output.WriteLine(Usage);
            output.WriteLine($"Open a game board and switch to it within {GameTimeouts.Default.Foreground.TotalSeconds:0} seconds by default. F8 pauses or resumes, Esc stops.");
            return 0;
        }

        int entries = 0;
        int attempts = 0;
        GameMode mode = GameMode.Unknown;
        var timer = Stopwatch.StartNew();
        try
        {
            var options = new CliOptions(args, ["--mode", "--input", "--board", "--interval-ms", "--speed", GameTimeouts.Option], ["--dry-run"]);
            GameTimeouts timeouts = GameTimeouts.Parse(options);
            mode = BoardReader.ParseMode(options.Value("--mode"));
            bool dryRun = options.Has("--dry-run");
            string? input = options.Value("--input");
            Rectangle? manualBounds = CaptureCommand.ParseBounds(options.Value("--board"));
            int? interval = ParseInterval(options.Value("--interval-ms"));
            PlaySpeed speed = PlaySpeed.Parse(options.Value("--speed"));

            if (input is not null)
            {
                if (!dryRun) throw new ArgumentException("An image input requires --dry-run.");
                using var image = new Bitmap(input);
                var pixels = new PixelImage(image);
                BoardGeometry geometry = SingleGame.Locate(pixels, manualBounds, cancellationToken)
                    ?? throw new InvalidOperationException("No complete 9×9 board was detected in the input image.");
                ObservedBoard observation = BoardReader.Read(pixels, geometry, mode, cancellationToken);
                GameHud? offlineHud = geometry.Bounds.Top >= 45
                    ? GameHudReader.TryCreate()?.Read(pixels, geometry, cancellationToken) : null;
                return DryRun(observation, offlineHud, output, cancellationToken);
            }

            if (!dryRun) messages.WriteLine("Waiting for Microsoft Sudoku. F8 pauses or resumes, Esc stops.");
            var desktop = new WindowsDesktop();
            WindowPosition position = desktop.WaitForGame(timeouts.Foreground, cancellationToken);
            var game = new SingleGame(desktop, new GameHudReader(new GameTextReader()), manualBounds, timeouts, cancellationToken);
            var waiting = Stopwatch.StartNew();
            LiveGameFrame frame = game.Observe(position, mode);
            while (frame.Board is null && frame.End == GameEnd.None && waiting.Elapsed < timeouts.BoardReady)
            {
                cancellationToken.WaitHandle.WaitOne(150);
                cancellationToken.ThrowIfCancellationRequested();
                frame = game.Observe(desktop.ReadPosition(position.Handle), mode);
            }
            if (frame.End == GameEnd.Complete) return Finish("complete", null, 0);
            if (frame.Board is null && frame.End == GameEnd.None)
                throw new InvalidOperationException($"Could not confirm an active game board within {timeouts.BoardReady.TotalSeconds:0}s.");

            ObservedBoard board = SingleGame.RequireActive(frame, mode);
            mode = board.Mode;
            if (dryRun) return DryRun(board, frame.Hud, output, cancellationToken);

            using var control = new RunControl(messages, cancellationToken);
            frame = game.Observe(desktop.ReadPosition(position.Handle), mode);
            if (frame.End == GameEnd.Complete) return Finish("complete", null, 0);

            SingleGameResult result = game.Play(frame, mode, control, interval, logger, speed: speed);
            entries = result.Entries;
            attempts = result.InputAttempts;
            if (result.Reason is not null) messages.WriteLine(result.Reason);
            return Finish(result.End == GameEnd.Complete ? "complete" : "stopped", result.Reason, result.ExitCode);
        }
        catch (Exception ex) when (SingleGame.IsRunError(ex))
        {
            messages.WriteLine(ex.Message);
            return Finish("stopped", ex.Message, attempts == 0 ? 2 : 1);
        }

        int Finish(string status, string? reason, int exitCode)
        {
            var report = new RunReport(status, mode, entries, attempts, reason, timer.Elapsed.TotalMilliseconds);
            output.WriteLine(JsonSerializer.Serialize(report, CliJsonContext.Wire.RunReport));
            return exitCode;
        }
    }

    private static int DryRun(ObservedBoard board, GameHud? hud, TextWriter output, CancellationToken cancellationToken)
    {
        SolveResult solved = SingleGame.Solve(board, cancellationToken);
        IcePlan? ice = board.Mode == GameMode.IceBreaker ? IcePlanner.Plan(board, solved, hud?.Ice, cancellationToken) : null;
        FillSuggestion[] actions = ice switch
        {
            null => GameInteraction.Plan(board, solved, hud?.Challenge),
            { Next: { } step } => [step],
            _ => []
        };
        var report = new DryRunReport("dryRun", board.Mode, CaptureCommand.Box(board.Geometry.Bounds),
            board.Cells.Select(cell => cell.Reading.SolverValue).Chunk(9).ToArray(),
            Enumerable.Range(0, 81).Select(index => board.Regions![index]).Chunk(9).ToArray(),
            hud, solved.Status, solved.Reason ?? ice?.Reason, ice?.PlannedMoves, actions, Entries: 0, InputAttempts: 0);
        output.WriteLine(JsonSerializer.Serialize(report, CliJsonContext.Wire.DryRunReport));
        return solved.Status is SolveStatus.Invalid or SolveStatus.Unsolvable || ice is { Next: null } ? 1 : 0;
    }

    private static int? ParseInterval(string? value)
    {
        if (value is null) return null;
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int milliseconds)
            || milliseconds is < 100 or > 2500)
            throw new ArgumentException("--interval-ms must be between 100 and 2500.");
        return milliseconds;
    }

    internal sealed record RunReport(string Status, GameMode Mode, int Entries, int InputAttempts, string? Reason,
        double ElapsedMilliseconds);
    internal sealed record DryRunReport(string Status, GameMode Mode, CaptureCommand.BoundsReport Board, int?[][] Cells,
        int[][] Regions, GameHud? Hud, SolveStatus Solve, string? Reason, int? IcePlanMoves, FillSuggestion[] Actions,
        int Entries, int InputAttempts);
}
