using System.Drawing;

namespace SudokuPilot.Capture;

internal sealed class BoardGeometry(Rectangle bounds)
{
    public Rectangle Bounds { get; } = bounds;

    public Rectangle Cell(int row, int column)
    {
        return Rectangle.FromLTRB(
            Bounds.Left + column * Bounds.Width / 9,
            Bounds.Top + row * Bounds.Height / 9,
            Bounds.Left + (column + 1) * Bounds.Width / 9,
            Bounds.Top + (row + 1) * Bounds.Height / 9);
    }

    public Point Center(int row, int column)
    {
        Rectangle cell = Cell(row, column);
        return new Point(cell.Left + cell.Width / 2, cell.Top + cell.Height / 2);
    }

    public static bool IsValid(Rectangle bounds, Size image)
    {
        return bounds is { X: >= 0, Y: >= 0, Width: >= 90, Height: >= 90 }
            && (long)bounds.X + bounds.Width <= image.Width
            && (long)bounds.Y + bounds.Height <= image.Height
            && Math.Abs(bounds.Width - bounds.Height) <= Math.Max(bounds.Width, bounds.Height) / 15;
    }
}
