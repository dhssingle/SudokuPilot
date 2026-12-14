using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using SudokuPilot.Capture;
using SudokuPilot.Recognition;
using SudokuPilot.Solver;

namespace SudokuPilot.Gameplay;

internal sealed record LiveGameFrame(WindowPosition Position, ObservedBoard? Board, GameHud? Hud, GameEnd End);

internal sealed record SingleGameResult(GameEnd End, int Entries, int InputAttempts, string? Reason, int ExitCode);

internal sealed record GameTarget(GameMode Mode, string Difficulty, bool IsChallenge)
{
    public bool Matches(GameHud hud) => hud.Mode == Mode && Difficulty.Equals(hud.Difficulty, StringComparison.OrdinalIgnoreCase)
        && IsChallenge == (hud.Challenge is not null || hud.Ice is not null);
}

internal sealed class SingleGame(WindowsDesktop desktop, GameHudReader hudReader, Rectangle? manualBounds,
    GameTimeouts timeouts, CancellationToken cancellationToken)
{
    public SingleGameResult Play(LiveGameFrame frame, GameMode expected, RunControl control, int? interval, ILogger? logger,
        GameTarget? target = null, PlaySpeed? speed = null)
    {
        int entries = 0;
        int attempts = 0;
        var gameClock = Stopwatch.StartNew();
        double solveMs = 0, selectionMs = 0, readbackMs = 0, observationMs = 0;
        int observations = 0;
        var position = frame.Position;
        try
        {
            ObservedBoard board = RequireActive(frame, expected, target);
            GameMode mode = board.Mode;
            PlaySpeed timing = (speed ?? PlaySpeed.Safe).ForBoard(frame.Hud!);
            int firstRead = timing.InitialDelay(mode, interval);
            bool retryOrdinaryIrregular = mode == GameMode.Irregular && frame.Hud!.Challenge is null;
            bool canRetrySelection = target is not null || retryOrdinaryIrregular;
            int idleReads = 0;
            while (entries < SudokuBoard.CellCount)
            {
                if (control.Check()) RefreshAfterPause();
                long stepStart = Stopwatch.GetTimestamp();
                SolveResult solved = Solve(board, cancellationToken);
                solveMs += Stopwatch.GetElapsedTime(stepStart).TotalMilliseconds;
                IcePlan? ice = mode == GameMode.IceBreaker ? IcePlanner.Plan(board, solved, frame.Hud?.Ice, cancellationToken) : null;
                FillSuggestion? action = ice is not null ? ice.Next
                    : GameInteraction.Plan(board, solved, frame.Hud?.Challenge).FirstOrDefault();
                if (action is null)
                {
                    if (board.Cells.All(cell => cell.Reading.Digit is > 0)
                        || frame.Hud?.Ice is { } goal && goal.Cleared == goal.Goal)
                    {
                        frame = WaitForEnd(position.Handle);
                        if (frame.End == GameEnd.Complete) return Finish(GameEnd.Complete, null, 0);
                        if (frame.End is GameEnd.Failed or GameEnd.Interrupted)
                            return Finish(frame.End, EndReason(frame.End), attempts == 0 ? 2 : 1);
                        return Finish(GameEnd.None,
                            $"The game did not confirm completion within {timeouts.Result.TotalSeconds:0}s.", 1);
                    }
                    if (board.Cells.Any(cell => cell.Reading.State == DigitState.Notes) && idleReads++ < 2)
                    {
                        // A transient cell overlay can resemble a small candidate mark after an entry.
                        control.Wait(350);
                        RefreshAfterPause();
                        continue;
                    }
                    return Finish(GameEnd.None, ice?.Reason ?? solved.Reason ?? "There is no reliable next entry or confirmed completion.", 1);
                }

                int row = action.Row - 1;
                int column = action.Column - 1;
                position = frame.Position;
                long selectionStart = Stopwatch.GetTimestamp();
                desktop.Click(position, board.Geometry.Center(row, column));
                if (control.Wait(timing.SelectMs))
                {
                    RefreshAfterPause();
                    continue;
                }
                // The game's cursor glow can hide the selection or resemble a candidate mark.
                desktop.MovePointer(position, new Point(board.Geometry.Bounds.Left / 2,
                    board.Geometry.Bounds.Top + board.Geometry.Bounds.Height / 2));
                Point? button = null;
                bool paused = false;
                bool blank = false;
                bool selected = false;
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    if (control.Wait(attempt == 0 ? timing.SettleMs : 115))
                    {
                        paused = true;
                        break;
                    }
                    Rectangle area = timing == PlaySpeed.Fast
                        ? GameInteraction.SelectionArea(board.Geometry, row, position.Client.Height)
                        : new Rectangle(Point.Empty, position.Client.Size);
                    using Bitmap selection = desktop.Capture(position, area);
                    var pixels = new PixelImage(selection);
                    Rectangle localBounds = board.Geometry.Bounds;
                    localBounds.Offset(-area.X, -area.Y);
                    var localBoard = new BoardGeometry(localBounds);
                    Rectangle cell = localBoard.Cell(row, column);
                    blank = DigitReader.Read(pixels, cell, mode == GameMode.Irregular).State == DigitState.Blank;
                    selected = GameInteraction.CellIsSelected(pixels, cell);
                    if (blank && selected)
                    {
                        Point localButton = GameInteraction.FindNumberButton(pixels, localBoard, action.Digit)
                            ?? throw new InvalidOperationException($"The game's number button {action.Digit} is unavailable.");
                        button = new Point(localButton.X + area.X, localButton.Y + area.Y);
                        break;
                    }
                }
                if (paused)
                {
                    canRetrySelection = false;
                    RefreshAfterPause();
                    continue;
                }
                if (button is null && blank && !selected && canRetrySelection)
                {
                    canRetrySelection = false;
                    ObservedBoard before = board;
                    RefreshAfterPause();
                    if (!GameInteraction.IsSameBoard(before, board))
                        return Finish(GameEnd.None, "The board changed before the cell selection could be retried.", 1);
                    logger?.LogInformation("Retrying selection of empty R{Row}C{Column}.", action.Row, action.Column);
                    continue;
                }
                if (button is null)
                    return Finish(GameEnd.None,
                        $"Could not confirm selection of empty R{action.Row}C{action.Column} (selected: {selected}, blank: {blank}).", 1);
                canRetrySelection = false;
                if (control.Check())
                {
                    RefreshAfterPause();
                    continue;
                }
                desktop.Click(position, button.Value);
                selectionMs += Stopwatch.GetElapsedTime(selectionStart).TotalMilliseconds;
                attempts++;
                logger?.LogInformation("Sent {Digit} to R{Row}C{Column}; checking game response.", action.Digit, action.Row, action.Column);

                long readbackStart = Stopwatch.GetTimestamp();
                frame = WaitForEntry(position.Handle, frame, action);
                readbackMs += Stopwatch.GetElapsedTime(readbackStart).TotalMilliseconds;
                if (frame.End is GameEnd.Failed or GameEnd.Interrupted)
                    return Finish(frame.End, EndReason(frame.End), 1);
                entries++;
                canRetrySelection = retryOrdinaryIrregular;
                idleReads = 0;
                if (frame.End == GameEnd.Complete) return Finish(GameEnd.Complete, null, 0);
                board = RequireActive(frame, mode, target);
            }
            return Finish(GameEnd.None, "The maximum number of board entries was reached.", 1);

            void RefreshAfterPause()
            {
                frame = Observe(desktop.ReadPosition(position.Handle), mode);
                board = RequireActive(frame, mode, target);
            }

            LiveGameFrame WaitForEntry(nint handle, LiveGameFrame previous, FillSuggestion action)
            {
                var waiting = Stopwatch.StartNew();
                if (control.Wait(firstRead)) waiting.Restart();
                // A cell-only probe can defer expensive scans during the digit animation.
                // It never counts as either of the two required full-board observations.
                if (timing == PlaySpeed.Fast && timeouts.Readback.TotalMilliseconds > 1000)
                {
                    var cell = previous.Board!.Geometry.Cell(action.Row - 1, action.Column - 1);
                    while (waiting.ElapsedMilliseconds < 600)
                    {
                        using Bitmap probe = desktop.Capture(previous.Position, cell);
                        DigitReading reading = DigitReader.Read(new PixelImage(probe), new Rectangle(Point.Empty, cell.Size),
                            mode == GameMode.Irregular);
                        if (reading.Digit == action.Digit) break;
                        if (control.Wait(timing.PollMs))
                        {
                            waiting.Restart();
                            break;
                        }
                    }
                }
                int stableReads = 0;
                while (waiting.Elapsed < timeouts.Readback)
                {
                    long observationStart = Stopwatch.GetTimestamp();
                    var currentPosition = desktop.ReadPosition(handle);
                    var cached = timing != PlaySpeed.Safe && currentPosition == previous.Position && entries % 10 != 9
                        ? previous.Board!.Geometry : null;
                    var candidate = Observe(currentPosition, mode, cached);
                    observations++;
                    observationMs += Stopwatch.GetElapsedTime(observationStart).TotalMilliseconds;
                    if (candidate.End != GameEnd.None) return candidate;

                    if (candidate.Board is not null && candidate.Hud?.Mode == mode
                        && (target is null || target.Matches(candidate.Hud))
                        && GameInteraction.MatchesReadback(previous.Board!, candidate.Board, action)
                        && (mode == GameMode.IceBreaker
                            ? IcePlanner.MatchesReadback(previous.Board!, candidate.Board, action, previous.Hud?.Ice, candidate.Hud.Ice)
                            : ChallengeStillActive(previous.Hud?.Challenge, candidate.Hud.Challenge)))
                    {
                        if (++stableReads >= 2 && waiting.ElapsedMilliseconds >= timing.StableMs) return candidate;
                    }
                    else
                    {
                        stableReads = 0;
                    }
                    if (control.Wait(timing.NextReadDelay(waiting.ElapsedMilliseconds, stableReads)))
                    {
                        waiting.Restart();
                        stableReads = 0;
                    }
                }
                throw new InvalidOperationException(
                    $"Game readback could not confirm R{action.Row}C{action.Column} = {action.Digit} or a win within {timeouts.Readback.TotalSeconds:0}s.");
            }

            LiveGameFrame WaitForEnd(nint handle)
            {
                var waiting = Stopwatch.StartNew();
                LiveGameFrame current = Observe(desktop.ReadPosition(handle), mode);
                while (current.End == GameEnd.None && waiting.Elapsed < timeouts.Result)
                {
                    if (control.Wait(180)) waiting.Restart();
                    current = Observe(desktop.ReadPosition(handle), mode);
                }
                return current;
            }
        }
        catch (OperationCanceledException) when (target is not null && cancellationToken.IsCancellationRequested)
        {
            return Finish(GameEnd.None, "Canceled.", 130);
        }
        catch (Exception exception) when (IsRunError(exception))
        {
            return Finish(GameEnd.None, exception.Message, attempts == 0 ? 2 : 1);
        }

        SingleGameResult Finish(GameEnd end, string? reason, int exitCode)
        {
            logger?.LogInformation("Timing (ms): total={Total} solve={Solve:F1} selection={Selection:F1} readback={Readback:F1} including {Frames} frames timed at {Observation:F1}",
                gameClock.ElapsedMilliseconds, solveMs, selectionMs, readbackMs, observations, observationMs);
            return new(end, entries, attempts, reason, exitCode);
        }
    }

    internal static bool IsRunError(Exception exception) => exception is ArgumentException or ExternalException or IOException
        or UnauthorizedAccessException or InvalidOperationException;

    private static string EndReason(GameEnd end) => $"The game reported {end.ToString().ToLowerInvariant()}.";

    public LiveGameFrame Observe(WindowPosition window, GameMode mode, BoardGeometry? cached = null)
    {
        using Bitmap screenshot = desktop.Capture(window);
        var pixels = new PixelImage(screenshot);
        BoardGeometry? geometry = manualBounds is null && cached is not null && BoardLocator.MatchesGrid(pixels, cached.Bounds)
            ? cached : Locate(pixels, manualBounds, cancellationToken);
        if (geometry is null) return new(window, null, null, hudReader.ReadEnd(pixels, cancellationToken));

        GameHud hud = hudReader.Read(pixels, geometry, cancellationToken);
        if (hud.Mode == GameMode.Unknown || (!hud.HasActiveTitle && !hud.HasTimer && hud.Challenge is null && hud.Ice is null))
            return new(window, null, hud, hudReader.ReadEnd(pixels, cancellationToken));

        GameMode requested = mode == GameMode.Unknown ? hud.Mode : mode;
        var observed = BoardReader.Read(pixels, geometry, requested, cancellationToken);
        return new(window, observed, hud, GameEnd.None);
    }

    private static bool ChallengeStillActive(ChallengeProgress? before, ChallengeProgress? after)
    {
        if (before is null) return after is null || after.Completed < after.Goal;
        return after is not null && after.Unit == before.Unit && after.Goal == before.Goal
            && after.Completed >= before.Completed && after.Completed < after.Goal
            && (before.Mistakes is null || after.Mistakes == before.Mistakes);
    }

    public static SolveResult Solve(ObservedBoard board, CancellationToken cancellationToken)
    {
        SudokuBoard puzzle = board.ToPuzzle()
            ?? throw new InvalidOperationException("A valid region map for the observed mode is required.");
        return SudokuSolver.Solve(puzzle, cancellationToken);
    }

    public static ObservedBoard RequireActive(LiveGameFrame frame, GameMode expected, GameTarget? target = null)
    {
        if (frame.End != GameEnd.None || frame.Board is null || frame.Hud is null)
            throw new InvalidOperationException("A live, unobstructed numeric game board is required.");
        if (expected != GameMode.Unknown && frame.Hud.Mode != expected)
            throw new InvalidOperationException("The displayed game mode differs from the requested mode.");
        if (target is not null && !target.Matches(frame.Hud))
            throw new InvalidOperationException("The difficulty or game entry differs from the requested game.");
        if (frame.Board.Regions is null)
            throw new InvalidOperationException("The game board does not have a verified region map.");
        if (frame.Board.Cells.Any(cell => !cell.HasIce && cell.Reading.State == DigitState.Unknown))
            throw new InvalidOperationException("A visible digit or cell state could not be confirmed.");
        return frame.Board;
    }

    public static BoardGeometry? Locate(PixelImage pixels, Rectangle? bounds, CancellationToken token)
    {
        if (bounds is null) return BoardLocator.Locate(pixels, token);
        if (!BoardGeometry.IsValid(bounds.Value, new Size(pixels.Width, pixels.Height)))
            throw new ArgumentException("The manual board must be nearly square and fully inside the image.");
        return new BoardGeometry(bounds.Value);
    }
}
