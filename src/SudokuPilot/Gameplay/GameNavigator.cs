using System.Diagnostics;
using System.Drawing;
using SudokuPilot.Capture;
using SudokuPilot.Recognition;

namespace SudokuPilot.Gameplay;

internal sealed class GameNavigator(
    WindowsDesktop desktop, nint handle, GameTextReader text, RunControl? control, CancellationToken token)
{
    public GameScreen Read() => Observe().Screen;

    public GameScreen Click(Func<GameScreen, Rectangle?> target, Func<GameScreen, bool> expected, string description)
    {
        if (control is null) throw new InvalidOperationException("A read-only session cannot send game input.");

        while (true)
        {
            control.Check();
            var (position, screen) = Observe();
            if (screen.BlockingPrompt is { } prompt) throw new InvalidOperationException($"The game displayed {prompt}.");
            Rectangle button = target(screen)
                ?? throw new InvalidOperationException($"Could not confirm the control for {description}.");
            if (control.Check()) continue;
            desktop.Click(position, GameScreen.Center(button));
            return WaitFor(expected, description);
        }
    }

    public GameScreen WaitFor(Func<GameScreen, bool> expected, string description)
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
        while (waiting.Elapsed < TimeSpan.FromSeconds(25));

        throw new InvalidOperationException($"Could not confirm the game screen after {description}.");
    }

    private (WindowPosition Position, GameScreen Screen) Observe()
    {
        token.ThrowIfCancellationRequested();
        WindowPosition position = desktop.ReadPosition(handle);
        using Bitmap image = desktop.Capture(position);
        return (position, GameScreen.Read(text, new PixelImage(image), token));
    }
}
