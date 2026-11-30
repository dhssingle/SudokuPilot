using System.Drawing;
using SudokuPilot.Capture;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Security.Cryptography;

namespace SudokuPilot.Recognition;

internal sealed record TextWord(string Text, Rectangle Bounds);

internal sealed class GameTextReader
{
    private readonly OcrEngine engine = OcrEngine.TryCreateFromLanguage(new Language("en-US"))
        ?? throw new InvalidOperationException("The Windows English OCR language is unavailable.");

    public string Read(PixelImage image, Rectangle region, CancellationToken cancellationToken)
        => Recognize(image, region, cancellationToken).Result.Text;

    public TextWord[][] ReadWords(PixelImage image, Rectangle region, CancellationToken cancellationToken)
    {
        var (result, scale) = Recognize(image, region, cancellationToken);
        return result.Lines.Select(line => line.Words.Select(word =>
        {
            var bounds = word.BoundingRect;
            return new TextWord(word.Text, Rectangle.Ceiling(new RectangleF(
                region.X + (float)bounds.X * scale, region.Y + (float)bounds.Y * scale,
                (float)bounds.Width * scale, (float)bounds.Height * scale)));
        }).ToArray()).ToArray();
    }

    private (OcrResult Result, int Scale) Recognize(PixelImage image, Rectangle region, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int divisor = Math.Max(1, (int)Math.Ceiling(Math.Max(region.Width, region.Height) / (double)OcrEngine.MaxImageDimension));
        int width = Math.Max(1, region.Width / divisor);
        int height = Math.Max(1, region.Height / divisor);
        var grayscale = new byte[checked(width * height)];
        for (int y = 0; y < height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (int x = 0; x < width; x++)
                grayscale[y * width + x] = (byte)image[region.Left + x * divisor, region.Top + y * divisor].Lightness;
        }

        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(CryptographicBuffer.CreateFromByteArray(grayscale),
            BitmapPixelFormat.Gray8, width, height);
        OcrResult result = engine.RecognizeAsync(bitmap).AsTask(cancellationToken).GetAwaiter().GetResult();
        return (result, divisor);
    }
}
