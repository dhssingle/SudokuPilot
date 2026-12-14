using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Drawing;
using SudokuPilot.Capture;
using SudokuPilot.Recognition;

namespace SudokuPilot.Gameplay;

internal sealed class GameNavigator(
    WindowsDesktop desktop, nint handle, GameTextReader text, RunControl? control, GameTimeouts timeouts, CancellationToken token)
{
    public GameScreen Read() => Observe().Screen;

    public void Replay(GameTarget target)
    {
        if (control is null || target.IsChallenge)
            throw new InvalidOperationException("Replay requires an ordinary game with input enabled.");

        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < timeouts.Navigation)
        {
            if (control.Check()) timer.Restart();
            var (position, screen) = Observe();
            if (screen.BlockingPrompt is { } prompt) throw new InvalidOperationException($"The game displayed {prompt}.");
            if (screen.PlayAgain() is not null)
            {
                Click(s => s.PlayAgain(), s => s.End == GameEnd.None
                    && s.HasBoardTitle(target.Mode, target.Difficulty, false), "starting another puzzle",
                    waitForStableButton: true);
                return;
            }
            if (screen.VictoryAnimation() is { } banner && !control.Check())
                desktop.Click(position, GameScreen.Center(banner));
            if (control.Wait(180)) timer.Restart();
        }
        throw new InvalidOperationException("Could not confirm Play Again on the ordinary results screen.");
    }

    public SingleGameResult Play(GameTarget game, ILogger? logger, PlaySpeed? speed = null)
    {
        if (control is null) throw new InvalidOperationException("A read-only session cannot send game input.");

        // The title becomes visible before the new board accepts clicks.
        control.Wait(850);
        WaitFor(screen => screen.HasBoardTitle(game.Mode, game.Difficulty, game.IsChallenge), "opening the requested board");
        var player = new SingleGame(desktop, new GameHudReader(text), null, timeouts, token);
        var waiting = Stopwatch.StartNew();
        bool requireSettledBoard = game is { Mode: GameMode.Irregular, IsChallenge: false };
        ObservedBoard? previous = null;
        while (true)
        {
            if (control.Check())
            {
                waiting.Restart();
                previous = null;
            }
            LiveGameFrame frame = player.Observe(desktop.ReadPosition(handle), game.Mode);
            try
            {
                ObservedBoard board = SingleGame.RequireActive(frame, game.Mode, game);
                if (!requireSettledBoard || previous is not null && GameInteraction.IsSameBoard(previous, board))
                    return player.Play(frame, game.Mode, control, null, logger, game, speed);
                previous = board;
            }
            catch (InvalidOperationException) when (frame.End == GameEnd.None && waiting.Elapsed < timeouts.BoardReady)
            {
                previous = null;
            }
            if (waiting.Elapsed >= timeouts.BoardReady)
                throw new InvalidOperationException("The new board did not settle before the first cell selection.");
            // The title and grid may be visible while the new Irregular board is still loading.
            if (control.Wait(previous is null ? 250 : 1200))
            {
                waiting.Restart();
                previous = null;
            }
        }
    }

    public GameScreen Click(Func<GameScreen, Rectangle?> target, Func<GameScreen, bool> expected, string description,
        bool retryTab = false, bool waitForStableButton = false)
    {
        if (control is null) throw new InvalidOperationException("A read-only session cannot send game input.");

        int attempts = 0;
        var waiting = Stopwatch.StartNew();
        Rectangle? previousButton = null;
        while (true)
        {
            if (control.Check()) waiting.Restart();
            var (position, screen) = Observe();
            if (screen.BlockingPrompt is { } prompt) throw new InvalidOperationException($"The game displayed {prompt}.");
            if (retryTab && expected(screen)) return screen;
            Rectangle? button = target(screen);
            if (waitForStableButton && (button is null || button != previousButton))
            {
                // The result card can slide sideways while the promotion beside it loads.
                if (waiting.Elapsed >= timeouts.Navigation)
                    throw new InvalidOperationException($"Could not confirm a stable control for {description}.");
                previousButton = button;
                if (control.Wait(200)) waiting.Restart();
                continue;
            }
            if (button is null) throw new InvalidOperationException($"Could not confirm the control for {description}.");
            Point point = GameScreen.Center(button.Value);
            desktop.MovePointer(position, point);
            if (control.Wait(60)) continue;
            desktop.Click(position, point);
            if (!retryTab) return WaitFor(expected, description);

            control.Wait(100);
            desktop.MovePointer(position, new Point(screen.Image.Width * 9 / 10, screen.Image.Height / 8));
            if (++attempts == 3) return WaitFor(expected, description);
            if (WaitUntil(expected, TimeSpan.FromSeconds(3)) is { } changed) return changed;
        }
    }

    public GameScreen WaitFor(Func<GameScreen, bool> expected, string description)
        => WaitUntil(expected, timeouts.Navigation)
            ?? throw new InvalidOperationException($"Could not confirm the game screen within {timeouts.Navigation.TotalSeconds:0}s after {description}.");

    public GameScreen? WaitUntil(Func<GameScreen, bool> expected, TimeSpan limit)
    {
        var waiting = Stopwatch.StartNew();
        do
        {
            if (control?.Check() == true) waiting.Restart();
            GameScreen screen = Read();
            if (screen.BlockingPrompt is { } prompt) throw new InvalidOperationException($"The game displayed {prompt}.");
            if (expected(screen)) return screen;
            if (control?.Wait(200) == true) waiting.Restart();
            if (control is null) token.WaitHandle.WaitOne(200);
        }
        while (waiting.Elapsed < limit);
        return null;
    }

    private (WindowPosition Position, GameScreen Screen) Observe()
    {
        token.ThrowIfCancellationRequested();
        WindowPosition position = desktop.ReadPosition(handle);
        using Bitmap image = desktop.Capture(position);
        return (position, GameScreen.Read(text, new PixelImage(image), token));
    }
}
