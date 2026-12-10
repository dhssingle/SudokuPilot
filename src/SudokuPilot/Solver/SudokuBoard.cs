namespace SudokuPilot.Solver;

internal sealed class SudokuBoard
{
    public const int Size = 9;
    public const int CellCount = Size * Size;

    private readonly int?[] cells;

    public SudokuBoard(IEnumerable<int?> values, RegionMap regions)
    {
        cells = values.ToArray();
        if (cells.Length != CellCount || cells.Any(value => value is < 0 or > 9))
            throw new ArgumentException("The board must contain 81 digits (1–9), blanks (0) or unknown cells (null).");

        Regions = regions;
    }

    public RegionMap Regions { get; }

    // A null cell is unobserved, while zero is an observed blank.
    public int? this[int index] => cells[index];
}
