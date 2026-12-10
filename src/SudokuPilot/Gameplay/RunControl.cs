using System.Diagnostics;
using SudokuPilot.Capture;

namespace SudokuPilot.Gameplay;

internal sealed class RunControl(TextWriter messages, CancellationToken cancellationToken)
{
    private bool pauseKeyWasDown;

    public bool Check()
    {
        CheckStop();
        if (!PausePressed()) return false;

        messages.WriteLine("Paused. Press F8 to resume or Esc to stop.");
        while (true)
        {
            cancellationToken.WaitHandle.WaitOne(50);
            CheckStop();
            if (PausePressed()) return true;
        }
    }

    public bool Wait(int milliseconds)
    {
        var timer = Stopwatch.StartNew();
        bool paused = false;
        while (timer.ElapsedMilliseconds < milliseconds)
        {
            paused |= Check();
            cancellationToken.WaitHandle.WaitOne((int)Math.Min(40, Math.Max(0, milliseconds - timer.ElapsedMilliseconds)));
        }
        return Check() || paused;
    }

    private void CheckStop()
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (WindowsDesktop.KeyIsDown(0x1B))
            throw new InvalidOperationException("Stopped by Esc.");
    }

    private bool PausePressed()
    {
        bool down = WindowsDesktop.KeyIsDown(0x77);
        bool pressed = down && !pauseKeyWasDown;
        pauseKeyWasDown = down;
        return pressed;
    }
}
