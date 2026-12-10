using System.Drawing;
using SudokuPilot.Capture;

namespace SudokuPilot.Recognition;

internal static class IceReader
{
    public static bool IsIce(PixelImage image, Rectangle cell)
    {
        int votes = 0;
        for (int y = 1; y < 8; y++)
        for (int x = 1; x < 8; x++)
        {
            Rgb pixel = image[cell.Left + x * cell.Width / 8, cell.Top + y * cell.Height / 8];
            if (pixel.Green >= 130 && pixel.Blue >= 145 && Math.Min(pixel.Green, pixel.Blue) > pixel.Red + 37)
                votes++;
        }
        return votes >= 28;
    }

    public static int? HitsRemaining(PixelImage image, Rectangle cell)
    {
        int dark = 0;
        int sum = 0;
        for (int y = 15; y < 85; y += 2)
        for (int x = 15; x < 85; x += 2)
        {
            byte value = image[cell.Left + x * cell.Width / 100, cell.Top + y * cell.Height / 100].Green;
            sum += value;
            if (value < 195) dark++;
        }

        const double SampleCount = 35 * 35;
        double proportion = dark / SampleCount;
        double mean = sum / SampleCount;
        // Interior dark crack pixels separate the three observed tile textures.
        if (proportion < 0.025 && mean >= 236) return 3;
        if (proportion is >= 0.035 and <= 0.11 && mean is >= 226 and <= 240) return 2;
        if (proportion is >= 0.12 and <= 0.27 && mean is >= 216 and <= 234) return 1;
        return null;
    }
}
