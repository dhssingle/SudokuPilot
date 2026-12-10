using System.Drawing;
using SudokuPilot.Capture;
using SudokuPilot.Solver;

namespace SudokuPilot.Recognition;

internal enum GameMode { Unknown, Classic, Irregular, IceBreaker }

internal sealed record ObservedCell(DigitReading Reading, bool HasIce, int? IceHits = 0);

internal sealed record ObservedBoard(GameMode Mode, BoardGeometry Geometry, RegionMap? Regions, ObservedCell[] Cells)
{
    public SudokuBoard? ToPuzzle() => Regions is null ? null : new(Cells.Select(cell => cell.Reading.SolverValue), Regions);
}

internal static class BoardReader
{
    public static GameMode ParseMode(string? mode) => mode?.ToLowerInvariant() switch
    {
        null or "auto" => GameMode.Unknown,
        "classic" => GameMode.Classic,
        "irregular" => GameMode.Irregular,
        "ice-breaker" => GameMode.IceBreaker,
        _ => throw new ArgumentException("Mode must be auto, classic, irregular or ice-breaker.")
    };

    public static ObservedBoard Read(PixelImage image, BoardGeometry board, GameMode requestedMode,
        CancellationToken cancellationToken, RegionMap? correctedRegions = null)
    {
        bool[] ice = Enumerable.Range(0, SudokuBoard.CellCount)
            .Select(index => IceReader.IsIce(image, board.Cell(index / 9, index % 9))).ToArray();
        bool anyIce = ice.Contains(true);
        RegionMap? regions = correctedRegions ?? RegionReader.Read(image, board);
        if (regions is null && anyIce && RegionReader.HasClassicLayout(image, board, ice))
            regions = RegionMap.Classic;
        bool classicRegions = regions is not null && RegionReader.IsClassic(regions);
        GameMode auto = anyIce ? GameMode.IceBreaker : regions is null ? GameMode.Unknown
            : classicRegions ? GameMode.Classic : GameMode.Irregular;
        GameMode mode = requestedMode == GameMode.Unknown ? auto : requestedMode;

        // A mismatched board remains visible in the report without authorizing a solve.
        if ((anyIce && mode != GameMode.IceBreaker) || (mode == GameMode.Classic && !classicRegions)
            || (mode == GameMode.Irregular && classicRegions))
            regions = null;

        var cells = new ObservedCell[SudokuBoard.CellCount];
        for (int index = 0; index < cells.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Rectangle cell = board.Cell(index / 9, index % 9);
            DigitReading reading = ice[index] ? new(DigitState.Unknown)
                : DigitReader.Read(image, cell, mode == GameMode.Irregular);
            cells[index] = new(reading, ice[index], ice[index] ? IceReader.HitsRemaining(image, cell) : 0);
        }
        return new ObservedBoard(mode, board, regions, cells);
    }
}
