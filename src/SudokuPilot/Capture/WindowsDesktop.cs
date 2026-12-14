using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace SudokuPilot.Capture;

internal sealed record WindowPosition(nint Handle, Rectangle Client, uint Dpi);

internal sealed class WindowsDesktop
{
    private const string GamePackage = "Microsoft.MicrosoftSudoku_8wekyb3d8bbwe";
    private static readonly nint PerMonitorAwareV2 = new(-4);

    public WindowsDesktop()
    {
        if (Native.SetThreadDpiAwarenessContext(PerMonitorAwareV2) == 0)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not enable physical-pixel coordinates.");
    }

    public WindowPosition WaitForGame(TimeSpan timeout, CancellationToken cancellationToken, bool activate = false)
    {
        var waiting = Stopwatch.StartNew();
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            nint foreground = Native.GetForegroundWindow();
            if (foreground != 0 && IsGameWindow(foreground))
                return ReadPosition(foreground);

            if (activate)
            {
                ActivateGame();
                activate = false;
            }

            cancellationToken.WaitHandle.WaitOne(100);
        }
        while (waiting.Elapsed < timeout);

        cancellationToken.ThrowIfCancellationRequested();
        throw new InvalidOperationException(
            $"Microsoft Sudoku did not reach the foreground within {timeout.TotalSeconds:0}s. Open the game and switch to it.");
    }

    private static void ActivateGame()
    {
        string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        using Process? shell = Process.Start(new ProcessStartInfo(explorer)
        {
            ArgumentList = { $@"shell:AppsFolder\{GamePackage}!App" },
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Hidden
        });
    }

    public WindowPosition ReadPosition(nint window)
    {
        if (Native.GetForegroundWindow() != window || Native.IsIconic(window))
            throw new InvalidOperationException("The game window lost focus or was minimized.");

        var origin = new Native.Point();
        if (!Native.GetClientRect(window, out var client) || !Native.ClientToScreen(window, ref origin))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not read the game client area.");

        uint dpi = Native.GetDpiForWindow(window);
        if (client.Right <= 0 || client.Bottom <= 0 || dpi == 0)
            throw new InvalidOperationException("The game client area or DPI is unavailable.");

        return new WindowPosition(window, new Rectangle(origin.X, origin.Y, client.Right, client.Bottom), dpi);
    }

    public Bitmap Capture(WindowPosition position, Rectangle? region = null)
    {
        EnsureSamePosition(position);
        Rectangle source = region ?? new Rectangle(Point.Empty, position.Client.Size);
        source.Offset(position.Client.Location);
        if (!position.Client.Contains(source)) throw new InvalidOperationException("Capture area is outside the game.");
        var bitmap = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
        try
        {
            using (var graphics = Graphics.FromImage(bitmap))
                graphics.CopyFromScreen(source.Location, Point.Empty, source.Size);

            EnsureSamePosition(position);
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    public void Click(WindowPosition expected, Point clientPoint)
    {
        MovePointer(expected, clientPoint);
        Native.Input[] events = [MouseInput(0x0002), MouseInput(0x0004)];
        uint sent = Native.SendInput((uint)events.Length, events, Marshal.SizeOf<Native.Input>());
        if (sent != events.Length)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows did not accept all input events.");
    }

    public void MovePointer(WindowPosition expected, Point clientPoint)
    {
        EnsureSamePosition(expected);
        var screen = new Point(expected.Client.X + clientPoint.X, expected.Client.Y + clientPoint.Y);
        if (!expected.Client.Contains(screen) || !PointBelongsTo(expected.Handle, screen))
            throw new InvalidOperationException("The intended input point is outside the unobstructed game window.");

        if (KeyIsDown(0x01) || KeyIsDown(0x10) || KeyIsDown(0x11) || KeyIsDown(0x12))
            throw new InvalidOperationException("Release the mouse button and keyboard modifiers before input.");
        if (!Native.SetCursorPos(screen.X, screen.Y))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not position the pointer.");

        EnsureSamePosition(expected);
        if (!Native.GetCursorPos(out var cursor) || cursor.X != screen.X || cursor.Y != screen.Y
            || !PointBelongsTo(expected.Handle, screen))
            throw new InvalidOperationException("The game input point is no longer unobstructed.");

    }

    public static bool KeyIsDown(int key) => (Native.GetAsyncKeyState(key) & 0x8000) != 0;

    private static Native.Input MouseInput(uint flags) => new() { Mouse = new() { Flags = flags } };

    private static bool PointBelongsTo(nint window, Point screen)
    {
        nint child = Native.WindowFromPoint(new Native.Point { X = screen.X, Y = screen.Y });
        nint root = Native.GetAncestor(window, 2);
        return child != 0 && root != 0 && Native.GetAncestor(child, 2) == root;
    }

    private void EnsureSamePosition(WindowPosition expected)
    {
        if (ReadPosition(expected.Handle) != expected)
            throw new InvalidOperationException("The game window changed position, size or DPI.");
    }

    private static bool IsGameWindow(nint window)
    {
        if (IsGameProcess(window)) return true;

        var title = new StringBuilder(256);
        Native.GetWindowText(window, title, title.Capacity);
        if (!title.ToString().Contains("Microsoft Sudoku", StringComparison.OrdinalIgnoreCase)) return false;

        // Some versions of the packaged application are hosted by ApplicationFrameHost.
        bool found = false;
        Native.EnumChildWindows(window, (child, _) =>
        {
            found = IsGameProcess(child);
            return !found;
        }, 0);
        return found;
    }

    private static bool IsGameProcess(nint window)
    {
        Native.GetWindowThreadProcessId(window, out uint processId);
        if (processId == 0) return false;

        const uint QueryLimitedInformation = 0x1000;
        nint process = Native.OpenProcess(QueryLimitedInformation, false, processId);
        if (process == 0) return false;

        try
        {
            var family = new StringBuilder(256);
            uint length = (uint)family.Capacity;
            return Native.GetPackageFamilyName(process, ref length, family) == 0
                && family.ToString().Equals(GamePackage, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Native.CloseHandle(process);
        }
    }

    private static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct Point { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct Rect { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MouseInput
        {
            public int X, Y;
            public uint Data, Flags, Time;
            public nuint ExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Input { public uint Type; public MouseInput Mouse; }

        public delegate bool WindowCallback(nint window, nint parameter);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern nint SetThreadDpiAwarenessContext(nint context);

        [DllImport("user32.dll")]
        public static extern nint GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool IsIconic(nint window);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int key);

        [DllImport("user32.dll")]
        public static extern nint WindowFromPoint(Point point);

        [DllImport("user32.dll")]
        public static extern nint GetAncestor(nint window, uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetCursorPos(int x, int y);

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out Point point);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint count, Input[] input, int size);

        [DllImport("user32.dll")]
        public static extern uint GetDpiForWindow(nint window);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool GetClientRect(nint window, out Rect rect);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool ClientToScreen(nint window, ref Point point);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(nint window, StringBuilder text, int capacity);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(nint window, out uint processId);

        [DllImport("user32.dll")]
        public static extern bool EnumChildWindows(nint window, WindowCallback callback, nint parameter);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern nint OpenProcess(uint access, bool inherit, uint processId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        public static extern int GetPackageFamilyName(nint process, ref uint length, StringBuilder family);

        [DllImport("kernel32.dll")]
        public static extern bool CloseHandle(nint handle);
    }
}
