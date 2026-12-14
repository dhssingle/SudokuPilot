using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using WinRT;

internal sealed class WindowCapture : IDisposable
{
    private readonly GraphicsCaptureItem item;
    private readonly Direct3D11CaptureFramePool pool;
    private readonly GraphicsCaptureSession session;

    public WindowCapture(nint window)
    {
        if (!GraphicsCaptureSession.IsSupported())
            throw new InvalidOperationException("Windows Graphics Capture is unavailable in this session.");

        item = CreateWindowItem(window);
        Console.WriteLine($"captureItem={item.DisplayName} size={item.Size.Width}x{item.Size.Height}");
        var device = CreateDevice();
        pool = Direct3D11CaptureFramePool.CreateFreeThreaded(device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, item.Size);
        try
        {
            session = pool.CreateCaptureSession(item);
            try
            {
                session.IsCursorCaptureEnabled = false;
                session.StartCapture();
            }
            catch
            {
                session.Dispose();
                throw;
            }
        }
        catch
        {
            pool.Dispose();
            throw;
        }
    }

    public async Task<bool> SampleAsync(string path, long afterTicks)
    {
        var waiting = Stopwatch.StartNew();
        while (waiting.Elapsed < TimeSpan.FromSeconds(4))
        {
            using var frame = pool.TryGetNextFrame();
            if (frame is not null && frame.SystemRelativeTime.Ticks >= afterTicks)
            {
                using var image = await SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface, BitmapAlphaMode.Ignore);
                using var stream = new InMemoryRandomAccessStream();
                var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
                encoder.SetSoftwareBitmap(image);
                await encoder.FlushAsync();
                stream.Seek(0);
                await using var file = File.Create(path);
                await stream.AsStreamForRead().CopyToAsync(file);
                Console.WriteLine($"{Path.GetFileName(path)} systemRelativeTicks={frame.SystemRelativeTime.Ticks} content={frame.ContentSize.Width}x{frame.ContentSize.Height}");
                return true;
            }

            await Task.Delay(25);
        }

        Console.WriteLine($"{Path.GetFileName(path)} no fresh frame in {waiting.Elapsed.TotalSeconds:F1}s");
        return false;
    }

    public static long CurrentFrameClock() =>
        (long)(Stopwatch.GetTimestamp() * ((double)TimeSpan.TicksPerSecond / Stopwatch.Frequency));

    public void Dispose()
    {
        session.Dispose();
        pool.Dispose();
    }

    private static unsafe GraphicsCaptureItem CreateWindowItem(nint window)
    {
        const string className = "Windows.Graphics.Capture.GraphicsCaptureItem";
        Guid interopId = new("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");
        Guid itemId = new("79C3F95B-31F7-4EC2-A464-632EF5D30760");
        nint name = 0;
        nint factory = 0;
        nint item = 0;
        try
        {
            Marshal.ThrowExceptionForHR(WindowsCreateString(className, className.Length, out name));
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(name, in interopId, out factory));
            var createForWindow = (delegate* unmanaged[Stdcall]<nint, nint, Guid*, nint*, int>)(*(nint**)factory)[3];
            Marshal.ThrowExceptionForHR(createForWindow(factory, window, &itemId, &item));
            return GraphicsCaptureItem.FromAbi(item);
        }
        finally
        {
            if (item != 0) Marshal.Release(item);
            if (factory != 0) Marshal.Release(factory);
            if (name != 0) WindowsDeleteString(name);
        }
    }

    private static IDirect3DDevice CreateDevice()
    {
        const uint bgraSupport = 0x20;
        const uint sdkVersion = 7;
        Guid dxgiDeviceId = new("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
        nint device = 0;
        nint dxgi = 0;
        nint inspectable = 0;
        try
        {
            int result = D3D11CreateDevice(0, 1, 0, bgraSupport, 0, 0, sdkVersion, out device, 0, 0);
            if (result < 0)
                result = D3D11CreateDevice(0, 5, 0, bgraSupport, 0, 0, sdkVersion, out device, 0, 0);
            Marshal.ThrowExceptionForHR(result);
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(device, in dxgiDeviceId, out dxgi));
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out inspectable));
            return MarshalInterface<IDirect3DDevice>.FromAbi(inspectable);
        }
        finally
        {
            if (inspectable != 0) Marshal.Release(inspectable);
            if (dxgi != 0) Marshal.Release(dxgi);
            if (device != 0) Marshal.Release(device);
        }
    }

    [DllImport("combase.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int WindowsCreateString(string source, int length, out nint value);

    [DllImport("combase.dll")]
    private static extern int WindowsDeleteString(nint value);

    [DllImport("combase.dll")]
    private static extern int RoGetActivationFactory(nint name, in Guid iid, out nint factory);

    [DllImport("d3d11.dll")]
    private static extern int D3D11CreateDevice(nint adapter, int driverType, nint software, uint flags,
        nint featureLevels, uint featureLevelCount, uint sdkVersion, out nint device, nint featureLevel, nint context);

    [DllImport("d3d11.dll")]
    private static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgiDevice, out nint graphicsDevice);
}
