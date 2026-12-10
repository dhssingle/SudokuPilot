namespace SudokuPilot.Solver;

internal sealed class RegionMap
{
    private readonly int[] regions;

    public static RegionMap Classic { get; } = new(
        Enumerable.Range(0, SudokuBoard.CellCount)
            .Select(index => index / 27 * 3 + index % 9 / 3));

    public RegionMap(IEnumerable<int> cells)
    {
        regions = cells.ToArray();
        if (regions.Length != SudokuBoard.CellCount || regions.Any(region => region is < 0 or >= 9))
            throw new ArgumentException("The region map must contain 81 region IDs from 0 to 8.");

        for (int region = 0; region < 9; region++)
        {
            if (!IsConnectedRegion(region))
                throw new ArgumentException($"Region {region} must have exactly nine edge-connected cells.");
        }
    }

    public int this[int index] => regions[index];

    private bool IsConnectedRegion(int region)
    {
        int first = Array.IndexOf(regions, region);
        if (first < 0 || regions.Count(id => id == region) != 9)
            return false;

        var queue = new Queue<int>();
        var visited = new HashSet<int>();
        Visit(first);
        while (queue.TryDequeue(out int index))
        {
            int row = index / 9;
            int column = index % 9;
            if (row > 0) Visit(index - 9);
            if (row < 8) Visit(index + 9);
            if (column > 0) Visit(index - 1);
            if (column < 8) Visit(index + 1);
        }

        return visited.Count == 9;

        void Visit(int index)
        {
            if (regions[index] == region && visited.Add(index))
                queue.Enqueue(index);
        }
    }
}
