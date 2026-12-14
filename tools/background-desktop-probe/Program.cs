using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (args.Length != 1 && (args.Length != 4 || args[1] != "--click"))
        {
            Console.Error.WriteLine("Usage: BackgroundDesktopProbe OUTPUT_DIR [--click CLIENT_X CLIENT_Y]");
            return 2;
        }

        Point? click = null;
        if (args.Length == 4)
        {
            if (!short.TryParse(args[2], out short x) || !short.TryParse(args[3], out short y) || x < 0 || y < 0)
            {
                Console.Error.WriteLine("Click coordinates must be nonnegative client pixels.");
                return 2;
            }

            click = new(x, y);
        }

        try
        {
            string output = Path.GetFullPath(args[0]);
            if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
                throw new InvalidOperationException("Use an empty output directory.");

            Directory.CreateDirectory(output);
            if (!SetProcessDpiAwarenessContext(new(-4)))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            using Process game = FindGame();
            nint window = game.MainWindowHandle;
            nint frameWindow = FindWindow("ApplicationFrameWindow", "Microsoft Sudoku");
            nint desktopWindow = frameWindow != 0 ? frameWindow : window;
            Point clientOrigin = default;
            if (!GetClientRect(window, out Rect client) || !ClientToScreen(window, ref clientOrigin))
                throw new Win32Exception(Marshal.GetLastWin32Error());

            Marshal.ThrowExceptionForHR(DwmGetWindowAttribute(window, 9, out Rect bounds, Marshal.SizeOf<Rect>()));
            Console.WriteLine($"gamePid={game.Id} hwnd=0x{window:X} desktopHwnd=0x{desktopWindow:X} client={client.Right}x{client.Bottom} dpi={GetDpiForWindow(window)} "
                + $"clientOffsetInFrame={clientOrigin.X - bounds.Left},{clientOrigin.Y - bounds.Top}");

            var desktops = (IVirtualDesktopManager)Activator.CreateInstance(Type.GetTypeFromCLSID(
                new Guid("AA509086-5CA9-4C25-8F95-589D3C07B48A"), throwOnError: true)!)!;
            var initial = ReadState(desktopWindow, desktops);
            Console.WriteLine($"initial {initial}");
            if (click.HasValue)
                EnsureBackground(initial, window, desktopWindow);

            long start = WindowCapture.CurrentFrameClock();
            using var capture = new WindowCapture(window);
            bool before = await capture.SampleAsync(Path.Combine(output, "before.png"), start);
            if (click is { } target)
            {
                if (!before)
                    throw new InvalidOperationException("The capture did not provide a frame for the input test.");

                if (target.X >= client.Right || target.Y >= client.Bottom)
                    throw new InvalidOperationException("Click coordinates fall outside the game client area.");

                var prior = ReadState(desktopWindow, desktops);
                EnsureBackground(prior, window, desktopWindow);
                Point currentOrigin = default;
                uint windowThread = GetWindowThreadProcessId(window, out uint gamePid);
                if (prior.DesktopId != initial.DesktopId || !GetClientRect(window, out Rect currentClient)
                    || currentClient != client || !ClientToScreen(window, ref currentOrigin) || currentOrigin != clientOrigin
                    || windowThread == 0 || gamePid != game.Id)
                    throw new InvalidOperationException("The game window changed before input.");

                PostClick(window, target);
                var immediate = ReadState(desktopWindow, desktops);
                Console.WriteLine($"postClick {immediate}");
                Console.WriteLine($"duringPost foregroundUnchanged={prior.Foreground == immediate.Foreground} cursorUnchanged={prior.Cursor == immediate.Cursor}");
            }

            await Task.Delay(750);
            long after = WindowCapture.CurrentFrameClock();
            bool fresh = await capture.SampleAsync(Path.Combine(output, "after.png"), after);
            if (click.HasValue)
            {
                await Task.Delay(2500);
                bool settled = await capture.SampleAsync(Path.Combine(output, "settled.png"), WindowCapture.CurrentFrameClock());
                fresh = fresh && settled;
                Console.WriteLine("Check the game state in the screenshots. Queued messages do not confirm a click took effect.");
            }

            var final = ReadState(desktopWindow, desktops);
            Console.WriteLine($"final {final}");
            Console.WriteLine($"initialToFinal foregroundUnchanged={initial.Foreground == final.Foreground} cursorUnchanged={initial.Cursor == final.Cursor}");
            return before && fresh ? 0 : 1;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"{error.Message} (0x{error.HResult:X8})");
            return 1;
        }
    }

    private static Process FindGame()
    {
        var candidates = Process.GetProcessesByName("Microsoft Sudoku");
        var matches = candidates.Where(candidate => candidate.MainWindowHandle != 0 && candidate.MainWindowTitle == "Microsoft Sudoku").ToArray();
        if (matches.Length == 1)
        {
            foreach (var candidate in candidates)
                if (candidate != matches[0]) candidate.Dispose();

            return matches[0];
        }

        foreach (var candidate in candidates)
            candidate.Dispose();

        throw new InvalidOperationException("Open one Microsoft Sudoku window before running the probe.");
    }

    private static DesktopState ReadState(nint window, IVirtualDesktopManager desktops)
    {
        Marshal.ThrowExceptionForHR(desktops.IsWindowOnCurrentVirtualDesktop(window, out bool current));
        Marshal.ThrowExceptionForHR(desktops.GetWindowDesktopId(window, out Guid desktop));
        Marshal.ThrowExceptionForHR(DwmGetWindowAttribute(window, 14, out uint cloaked, sizeof(uint)));
        if (!GetCursorPos(out Point cursor))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        return new(current, desktop, cloaked, IsIconic(window), GetForegroundWindow(), cursor);
    }

    private static void EnsureBackground(DesktopState state, nint game, nint frame)
    {
        if (state.OnCurrentDesktop || state.Cloaked == 0 || state.Minimized || state.Foreground == 0
            || state.Foreground == game || state.Foreground == frame)
            throw new InvalidOperationException("The click test requires the game on a different virtual desktop, unminimized, with another window in the foreground.");
    }

    private static void PostClick(nint window, Point point)
    {
        nint position = (point.Y << 16) | point.X;
        if (!PostMessage(window, 0x0201, 1, position) || !PostMessage(window, 0x0202, 0, position))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        Console.WriteLine($"mouse messages queued to 0x{window:X} at {point.X},{point.Y}");
    }

    private sealed record DesktopState(bool OnCurrentDesktop, Guid DesktopId, uint Cloaked, bool Minimized, nint Foreground, Point Cursor);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Point(int X, int Y);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Rect(int Left, int Top, int Right, int Bottom);

    [ComImport, Guid("A5CD92FF-29BE-454C-8D04-D82879FB3F1B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IVirtualDesktopManager
    {
        [PreserveSig] int IsWindowOnCurrentVirtualDesktop(nint window, [MarshalAs(UnmanagedType.Bool)] out bool current);
        [PreserveSig] int GetWindowDesktopId(nint window, out Guid id);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetProcessDpiAwarenessContext(nint value);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindow(string className, string windowName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetClientRect(nint window, out Rect rect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ClientToScreen(nint window, ref Point point);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, uint attribute, out Rect value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, uint attribute, out uint value, int size);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetCursorPos(out Point cursor);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool PostMessage(nint window, uint message, nint wParam, nint lParam);
}
