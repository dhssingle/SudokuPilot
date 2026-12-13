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
    private static readonly (int Magnification, int Threshold)[] DateLabelPasses =
        [(3, 0), (3, 165), (4, 165), (2, 205), (3, 125), (4, 205)];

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

    internal IEnumerable<string> ReadDateLabels(PixelImage image, Rectangle region, CancellationToken cancellationToken)
    {
        // White lettering has a brighter blue component than the amber background.
        const int textBlue = 170;
        int left = region.Right, top = region.Bottom, right = region.Left, bottom = region.Top;
        for (int y = region.Top; y < region.Bottom; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (int x = region.Left; x < region.Right; x++)
            {
                if (image[x, y].Blue < textBlue) continue;
                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x + 1);
                bottom = Math.Max(bottom, y + 1);
            }
        }
        if (right <= left || bottom <= top) yield break;

        var textArea = Rectangle.FromLTRB(left - 4, top - 4, right + 4, bottom + 4);
        textArea.Intersect(new Rectangle(0, 0, image.Width, image.Height));
        foreach (var (magnification, threshold) in DateLabelPasses)
        {
            // Contrast stretching preserves antialiasing, while thresholding can expose thin digits.
            Rectangle crop = threshold == 0 ? region : textArea;
            int scale = Math.Min(magnification, (int)OcrEngine.MaxImageDimension / Math.Max(crop.Width, crop.Height));
            if (scale == 0) continue;

            int width = crop.Width * scale, height = crop.Height * scale;
            var grayscale = new byte[checked(width * height)];
            for (int y = 0; y < height; y++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                for (int x = 0; x < width; x++)
                {
                    int blue = image[crop.Left + x / scale, crop.Top + y / scale].Blue;
                    int shade = threshold == 0 ? 255 - Math.Clamp((blue - 85) * 3 / 2, 0, 255)
                        : blue >= threshold ? 0 : 255;
                    grayscale[y * width + x] = (byte)shade;
                }
            }
            yield return RecognizeGrayscale(grayscale, width, height, cancellationToken).Text.Trim();
        }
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

        return (RecognizeGrayscale(grayscale, width, height, cancellationToken), divisor);
    }

    private OcrResult RecognizeGrayscale(byte[] grayscale, int width, int height, CancellationToken cancellationToken)
    {
        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(CryptographicBuffer.CreateFromByteArray(grayscale),
            BitmapPixelFormat.Gray8, width, height);
        return engine.RecognizeAsync(bitmap).AsTask(cancellationToken).GetAwaiter().GetResult();
    }
}
