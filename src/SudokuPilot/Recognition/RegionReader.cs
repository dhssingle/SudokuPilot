using System.Drawing;
using SudokuPilot.Capture;
using SudokuPilot.Solver;

namespace SudokuPilot.Recognition;

internal static class RegionReader
{
    public static RegionMap? Read(PixelImage image, BoardGeometry board)
    {
        var betweenColumns = new bool[9, 8];
        var betweenRows = new bool[8, 9];
        for (int row = 0; row < 9; row++)
        for (int column = 0; column < 9; column++)
        {
            Rectangle cell = board.Cell(row, column);
            if (column < 8) betweenColumns[row, column] = HasBorder(image, cell, vertical: true);
            if (row < 8) betweenRows[row, column] = HasBorder(image, cell, vertical: false);
        }

        int[] ids = Enumerable.Repeat(-1, SudokuBoard.CellCount).ToArray();
        int next = 0;
        for (int index = 0; index < ids.Length; index++)
        {
            if (ids[index] != -1) continue;
            if (next == 9) return null;

            var queue = new Queue<int>();
            Link(index);
            int count = 0;
            while (queue.TryDequeue(out int cell))
            {
                count++;
                int row = cell / 9;
                int column = cell % 9;
                if (column > 0 && !betweenColumns[row, column - 1]) Link(cell - 1);
                if (column < 8 && !betweenColumns[row, column]) Link(cell + 1);
                if (row > 0 && !betweenRows[row - 1, column]) Link(cell - 9);
                if (row < 8 && !betweenRows[row, column]) Link(cell + 9);
            }

            if (count != 9) return null;
            next++;

            void Link(int cell)
            {
                if (ids[cell] != -1) return;
                ids[cell] = next;
                queue.Enqueue(cell);
            }
        }

        return next == 9 ? new RegionMap(ids) : null;
    }

    public static bool IsClassic(RegionMap regions)
        => Enumerable.Range(0, SudokuBoard.CellCount)
            .All(index => regions[index] == regions[index / 27 * 27 + index % 9 / 3 * 3]);

    public static bool HasClassicLayout(PixelImage image, BoardGeometry board, ObservedCell[] cells)
    {
        int checkedEdges = 0;
        int checkedRegionEdges = 0;
        int disagreements = 0;
        for (int row = 0; row < 9; row++)
        for (int column = 0; column < 9; column++)
        {
            int index = row * 9 + column;
            if (cells[index].HasIce) continue;

            Rectangle rect = board.Cell(row, column);
            if (column < 8 && !cells[index + 1].HasIce) Compare(column % 3 == 2, vertical: true);
            if (row < 8 && !cells[index + 9].HasIce) Compare(row % 3 == 2, vertical: false);

            void Compare(bool expected, bool vertical)
            {
                checkedEdges++;
                if (expected) checkedRegionEdges++;
                if (HasBorder(image, rect, vertical) != expected) disagreements++;
            }
        }

        return checkedEdges >= 70 && checkedRegionEdges >= 18 && disagreements <= 2;
    }

    private static bool HasBorder(PixelImage image, Rectangle cell, bool vertical)
    {
        int edge = vertical ? cell.Right : cell.Bottom;
        int along = vertical ? cell.Top : cell.Left;
        int span = vertical ? cell.Height : cell.Width;
        int across = vertical ? cell.Width : cell.Height;
        int reach = Math.Max(4, across * 14 / 100);
        int tolerance = Math.Max(1, across / 12);
        int votes = 0;
        for (int sample = 2; sample <= 8; sample++)
        {
            int offset = along + sample * span / 10;
            Rgb left = Pixel(edge - reach);
            Rgb right = Pixel(edge + reach);
            int strongest = 0;
            for (int position = edge - tolerance; position <= edge + tolerance; position++)
            {
                Rgb middle = Pixel(position);
                strongest = Math.Max(strongest, Math.Min(middle.Difference(left), middle.Difference(right)));
            }
            if (strongest >= 48) votes++;

            Rgb Pixel(int position) => vertical ? image[position, offset] : image[offset, position];
        }
        return votes >= 5;
    }
}
