using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace SudokuPilot.Capture;

internal readonly record struct Rgb(byte Red, byte Green, byte Blue)
{
    public int Difference(Rgb other) => Math.Max(Math.Abs(Red - other.Red),
        Math.Max(Math.Abs(Green - other.Green), Math.Abs(Blue - other.Blue)));

    public int Lightness => (Red * 299 + Green * 587 + Blue * 114) / 1000;
}

internal sealed class PixelImage
{
    private readonly byte[] pixels;
    private readonly int stride;

    public PixelImage(Bitmap source)
    {
        Width = source.Width;
        Height = source.Height;
        var bounds = new Rectangle(0, 0, Width, Height);
        using var bitmap = new Bitmap(Width, Height, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.PageUnit = GraphicsUnit.Pixel;
            graphics.Clear(Color.White);
            graphics.DrawImage(source, bounds, 0, 0, Width, Height, GraphicsUnit.Pixel);
        }

        BitmapData data = bitmap.LockBits(bounds, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        try
        {
            stride = Math.Abs(data.Stride);
            pixels = new byte[checked(stride * Height)];
            for (int row = 0; row < Height; row++)
                Marshal.Copy(data.Scan0 + row * data.Stride, pixels, row * stride, stride);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    public int Width { get; }
    public int Height { get; }

    public Rgb this[int x, int y]
    {
        get
        {
            int index = y * stride + x * 3;
            return new Rgb(pixels[index + 2], pixels[index + 1], pixels[index]);
        }
    }
}
