using System.Drawing;
using System.Numerics;
using System.Text.Json;
using SudokuPilot.Capture;

namespace SudokuPilot.Recognition;

internal enum DigitState { Unknown, Blank, Given, Entered, Notes }

internal sealed record DigitReading(DigitState State, int? Digit = null, double Confidence = 0)
{
    public int? SolverValue => State is DigitState.Blank or DigitState.Notes ? 0 : Digit;
}

internal static class DigitReader
{
    private const int TemplateWidth = 20;
    private const int TemplateHeight = 28;
    private static readonly Lazy<DigitTemplate[]> Templates = new(LoadTemplates);

    public static DigitReading Read(PixelImage image, Rectangle cell, bool coloredBorders = false)
    {
        int marginX = Math.Max(1, cell.Width / (coloredBorders ? 6 : 10));
        int marginY = Math.Max(1, cell.Height / (coloredBorders ? 8 : 10));
        Rectangle area = Rectangle.Inflate(cell, -marginX, -marginY);
        Span<int> histogram = stackalloc int[256];
        histogram.Clear();
        for (int y = area.Top; y < area.Bottom; y++)
        for (int x = area.Left; x < area.Right; x++)
            histogram[image[x, y].Lightness]++;

        int size = area.Width * area.Height;
        int background = 0;
        for (int remaining = size / 2; background < 255; background++)
        {
            remaining -= histogram[background];
            if (remaining < 0) break;
        }
        if (background < 147) return new(DigitState.Unknown);

        int threshold = background - Math.Max(31, background / 6);
        var ink = new bool[size];
        int count = 0;
        for (int y = 0; y < area.Height; y++)
        for (int x = 0; x < area.Width; x++)
        {
            Rgb pixel = image[area.X + x, area.Y + y];
            if (pixel.Lightness > threshold || (coloredBorders && pixel.Lightness > 150 && !IsBlueInk(pixel))) continue;
            ink[y * area.Width + x] = true;
            count++;
        }

        if (count <= Math.Max(2, size / 320))
            return new(DigitState.Blank, Confidence: 1);
        if (count > size * 0.35)
            return new(DigitState.Unknown);

        List<int> component = LargestComponent(ink, area.Width, area.Height);
        Rectangle bounds = Rectangle.FromLTRB(
            component.Min(index => index % area.Width), component.Min(index => index / area.Width),
            component.Max(index => index % area.Width) + 1, component.Max(index => index / area.Width) + 1);
        if (coloredBorders && count == component.Count && IsRegionShadow(image, area, bounds, component))
            return new(DigitState.Blank, Confidence: 1);
        // At minimum window size the top or bottom grid line can extend into a blank cell.
        if (!coloredBorders && count == component.Count && bounds.Width == area.Width
            && bounds.Height <= 2 && (bounds.Top == 0 || bounds.Bottom == area.Height))
            return new(DigitState.Blank, Confidence: 1);
        if (bounds.Height < cell.Height * 0.38)
            return count < size * 0.10 ? new(DigitState.Notes, Confidence: 0.8) : new(DigitState.Unknown);

        double xCenter = (bounds.Left + bounds.Right) / (2.0 * area.Width);
        double yCenter = (bounds.Top + bounds.Bottom) / (2.0 * area.Height);
        if (bounds.Height > cell.Height * 0.75 || bounds.Width > cell.Width * 0.65
            || xCenter is < 0.32 or > 0.68 || yCenter is < 0.32 or > 0.68
            || component.Count < count * 0.69)
            return new(DigitState.Unknown);

        Array.Clear(ink);
        int blue = 0;
        int red = 0;
        foreach (int index in component)
        {
            ink[index] = true;
            Rgb pixel = image[area.Left + index % area.Width, area.Top + index / area.Width];
            if (IsBlueInk(pixel)) blue++;
            if (pixel.Red > pixel.Blue + 38 && pixel.Red > pixel.Green + 32) red++;
        }
        if (red > component.Count / 3) return new(DigitState.Unknown);

        uint[] silhouette = Normalize(ink, area.Width, bounds);
        double aspect = bounds.Width / (double)bounds.Height;
        var matches = Templates.Value.Select(template => new
            { template.Digit, Score = Compare(silhouette, aspect, template) })
            .GroupBy(match => match.Digit)
            .Select(group => group.MaxBy(match => match.Score)!)
            .OrderByDescending(match => match.Score)
            .Take(2)
            .ToArray();
        if (matches[0].Score < 0.67 || matches[0].Score - matches[1].Score < 0.075)
            return new(DigitState.Unknown, Confidence: Math.Max(0, matches[0].Score));

        DigitState state = blue > component.Count / 2 ? DigitState.Entered : DigitState.Given;
        return new(state, matches[0].Digit, matches[0].Score);
    }

    private static bool IsRegionShadow(PixelImage image, Rectangle area, Rectangle bounds, List<int> component)
    {
        // The region glow can extend into the inset as a pale blue strip along an edge.
        bool horizontal = (bounds.Top == 0 || bounds.Bottom == area.Height)
            && bounds.Height * 8 <= area.Height && bounds.Width * 4 >= area.Width * 3;
        bool vertical = (bounds.Left == 0 || bounds.Right == area.Width)
            && bounds.Width * 8 <= area.Width && bounds.Height * 4 >= area.Height * 3;
        // At an inside corner the same glow may only reach a few pixels into the crop.
        bool corner = (bounds.Top == 0 || bounds.Bottom == area.Height)
            && (bounds.Left == 0 || bounds.Right == area.Width)
            && bounds.Width * 4 <= area.Width && bounds.Height * 4 <= area.Height;
        // The mask only admits blue pixels above this lightness in Irregular mode.
        return (horizontal || vertical || corner) && component.All(index =>
            image[area.Left + index % area.Width, area.Top + index / area.Width].Lightness > 150);
    }

    private static bool IsBlueInk(Rgb pixel) => pixel.Red < 145 && pixel.Blue > pixel.Red + 40
        && pixel.Green > pixel.Red + 12 && pixel.Blue > pixel.Green + 29;

    private static List<int> LargestComponent(bool[] ink, int width, int height)
    {
        var largest = new List<int>();
        for (int index = 0; index < ink.Length; index++)
        {
            if (!ink[index]) continue;

            var queue = new List<int> { index };
            ink[index] = false;
            for (int item = 0; item < queue.Count; item++)
            {
                int x = queue[item] % width;
                int y = queue[item] / width;
                for (int ny = Math.Max(0, y - 1); ny <= Math.Min(height - 1, y + 1); ny++)
                for (int nx = Math.Max(0, x - 1); nx <= Math.Min(width - 1, x + 1); nx++)
                {
                    int neighbor = ny * width + nx;
                    if (!ink[neighbor]) continue;
                    ink[neighbor] = false;
                    queue.Add(neighbor);
                }
            }
            if (queue.Count > largest.Count) largest = queue;
        }
        return largest;
    }

    private static uint[] Normalize(bool[] ink, int stride, Rectangle bounds)
    {
        var rows = new uint[TemplateHeight];
        for (int y = 0; y < TemplateHeight; y++)
        for (int x = 0; x < TemplateWidth; x++)
        {
            int sx = bounds.Left + (2 * x + 1) * bounds.Width / (2 * TemplateWidth);
            int sy = bounds.Top + (2 * y + 1) * bounds.Height / (2 * TemplateHeight);
            if (ink[sy * stride + sx]) rows[y] |= 1u << x;
        }
        return rows;
    }

    private static double Compare(uint[] candidate, double aspect, DigitTemplate template)
    {
        int intersection = 0;
        int union = 0;
        for (int row = 0; row < TemplateHeight; row++)
        {
            intersection += BitOperations.PopCount(candidate[row] & template.Rows[row]);
            union += BitOperations.PopCount(candidate[row] | template.Rows[row]);
        }
        return (double)intersection / union - Math.Abs(Math.Log(aspect / template.Aspect)) * 0.18;
    }

    private static DigitTemplate[] LoadTemplates()
    {
        using Stream source = typeof(DigitReader).Assembly.GetManifestResourceStream("SudokuPilot.Recognition.digits.json")!;
        return JsonSerializer.Deserialize(source, CliJsonContext.Wire.DigitTemplateArray)!;
    }

    internal sealed record DigitTemplate(int Digit, double Aspect, uint[] Rows);
}
