using System.Drawing;

namespace SudokuPilot.Capture;

internal static class BoardLocator
{
    private const int EdgeThreshold = 12;
    private const int MinimumWidth = 90;

    public static BoardGeometry? Locate(PixelImage image, CancellationToken cancellationToken = default)
    {
        int width = image.Width;
        int height = image.Height;
        int maximumWidth = Math.Min(width, height);
        if (maximumWidth < MinimumWidth) return null;

        var vertical = new bool[checked(width * height)];
        var horizontal = new bool[vertical.Length];
        var columns = new int[width];
        var rows = new int[height];
        for (int y = 1; y < height - 1; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (int x = 1; x < width - 1; x++)
            {
                int index = y * width + x;
                if (image[x - 1, y].Difference(image[x + 1, y]) >= EdgeThreshold)
                {
                    vertical[index] = true;
                    columns[x]++;
                }
                if (image[x, y - 1].Difference(image[x, y + 1]) >= EdgeThreshold)
                {
                    horizontal[index] = true;
                    rows[y]++;
                }
            }
        }

        var candidates = new List<(Rectangle Bounds, double Score)>();
        List<AxisGrid> rowGrids = Propose(rows, maximumWidth, width / 70);
        foreach (AxisGrid columnGrid in Propose(columns, maximumWidth, height / 70))
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (AxisGrid rowGrid in rowGrids)
            {
                var bounds = new Rectangle(columnGrid.Start, rowGrid.Start, columnGrid.Length, rowGrid.Length);
                if (!BoardGeometry.IsValid(bounds, new Size(width, height))) continue;

                double xSupport = Support(columnGrid, rowGrid, image, vertical, transposed: false);
                if (xSupport == 0) continue;

                double ySupport = Support(rowGrid, columnGrid, image, horizontal, transposed: true);
                if (ySupport > 0)
                    candidates.Add((bounds, (xSupport + ySupport) / 2));
            }
        }

        if (candidates.Count == 0) return null;

        var best = candidates.MaxBy(candidate => candidate.Score);
        foreach (var competitor in candidates)
        {
            Rectangle shared = Rectangle.Intersect(best.Bounds, competitor.Bounds);
            double minArea = Math.Min(best.Bounds.Width * (double)best.Bounds.Height,
                                      competitor.Bounds.Width * (double)competitor.Bounds.Height);
            if (shared.Width * (double)shared.Height < minArea * 0.9 && best.Score - competitor.Score < 0.04)
                return null;
        }

        return new BoardGeometry(best.Bounds);
    }

    private static List<AxisGrid> Propose(int[] projection, int maximumWidth, int minimumVotes)
    {
        var peaks = new List<int>();
        foreach (int position in Enumerable.Range(2, projection.Length - 4)
            .Where(index => projection[index] >= Math.Max(6, minimumVotes))
            .OrderByDescending(index => projection[index]))
        {
            if (peaks.Any(peak => Math.Abs(peak - position) <= 3)) continue;
            peaks.Add(position);
            if (peaks.Count == 80) break;
        }
        peaks.Sort();

        var grids = new List<AxisGrid>();
        for (int left = 0; left < peaks.Count; left++)
        {
            for (int right = left + 1; right < peaks.Count; right++)
            {
                int start = peaks[left];
                int length = peaks[right] - start;
                if (length is < MinimumWidth || length > maximumWidth) continue;

                double score = 0;
                int tolerance = LineTolerance(length);
                for (int line = 0; line <= 9; line++)
                {
                    int position = start + line * length / 9;
                    int votes = 0;
                    for (int candidate = Math.Max(0, position - tolerance);
                         candidate <= Math.Min(projection.Length - 1, position + tolerance); candidate++)
                        votes = Math.Max(votes, projection[candidate]);
                    score += Math.Sqrt(votes);
                }
                grids.Add(new(start, length, score));
            }
        }

        var selected = new List<AxisGrid>();
        foreach (AxisGrid grid in grids.OrderByDescending(grid => grid.Score))
        {
            if (selected.Any(other => Math.Abs(other.Start - grid.Start) <= 5
                && Math.Abs(other.Start + other.Length - grid.Start - grid.Length) <= 5)) continue;
            selected.Add(grid);
            if (selected.Count == 30) break;
        }
        return selected;
    }

    internal static bool MatchesGrid(PixelImage image, Rectangle bounds)
    {
        if (!BoardGeometry.IsValid(bounds, new Size(image.Width, image.Height))) return false;
        var columns = new AxisGrid(bounds.Left, bounds.Width, 0);
        var rows = new AxisGrid(bounds.Top, bounds.Height, 0);
        return Support(columns, rows, image, null, transposed: false) > 0
            && Support(rows, columns, image, null, transposed: true) > 0;
    }

    private static double Support(AxisGrid across, AxisGrid along, PixelImage image, bool[]? edges, bool transposed)
    {
        double support = 0;
        int tolerance = LineTolerance(across.Length);
        int limit = transposed ? image.Height : image.Width;
        for (int line = 0; line <= 9; line++)
        {
            int position = across.Start + line * across.Length / 9;
            int hits = 0;
            int samples = 0;
            for (int offset = 2; offset < along.Length - 2; offset += 2)
            {
                int target = along.Start + offset;
                samples++;
                for (int candidate = Math.Max(1, position - tolerance);
                     candidate <= Math.Min(limit - 2, position + tolerance); candidate++)
                {
                    int x = transposed ? target : candidate;
                    int y = transposed ? candidate : target;
                    if (edges is not null)
                    {
                        if (!edges[y * image.Width + x]) continue;
                    }
                    else
                    {
                        int difference = transposed
                            ? image[x, y - 1].Difference(image[x, y + 1])
                            : image[x - 1, y].Difference(image[x + 1, y]);
                        if (difference < EdgeThreshold) continue;
                    }
                    hits++;
                    break;
                }
            }

            double proportion = (double)hits / samples;
            if (proportion < (line is 0 or 9 ? 0.58 : 0.35)) return 0;
            support += proportion;
        }
        return support / 10;
    }

    private static int LineTolerance(int side) => Math.Clamp(side / 150, 2, 8);

    private sealed record AxisGrid(int Start, int Length, double Score);
}
