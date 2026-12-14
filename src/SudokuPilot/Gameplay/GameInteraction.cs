using System.Drawing;
using SudokuPilot.Capture;
using SudokuPilot.Recognition;
using SudokuPilot.Solver;

namespace SudokuPilot.Gameplay;

internal static class GameInteraction
{
    public static Rectangle SelectionArea(BoardGeometry board, int row, int clientHeight)
    {
        Rectangle bounds = board.Bounds;
        return Rectangle.FromLTRB(bounds.Left, board.Cell(row, 0).Top, bounds.Right,
            Math.Min(clientHeight, bounds.Bottom + bounds.Height / 9 + 2));
    }

    public static bool CellIsSelected(PixelImage pixels, Rectangle cell)
    {
        int votes = 0;
        for (int y = 1; y <= 2; y++)
        for (int x = 1; x <= 2; x++)
        {
            Rgb color = pixels[cell.Left + cell.Width * x / 3, cell.Top + cell.Height * y / 3];
            if (color.Red >= 185 && color.Green >= 165 && color.Green > color.Blue + 22
                && color.Red >= color.Green - 8)
                votes++;
        }
        return votes >= 3;
    }

    public static Point? FindNumberButton(PixelImage pixels, BoardGeometry board, int digit)
    {
        Rectangle cell = board.Cell(8, digit - 1);
        int x = cell.Left + cell.Width / 2;
        int y = board.Bounds.Bottom + cell.Height * 6 / 10;
        if (y + cell.Height / 5 >= pixels.Height) return null;

        int votes = 0;
        for (int dx = -1; dx <= 1; dx += 2)
        for (int dy = -1; dy <= 1; dy += 2)
        {
            Rgb color = pixels[x + dx * cell.Width / 3, y + dy * cell.Height / 5];
            if (color.Red < 95 && color.Blue > color.Green + 25 && color.Blue > color.Red + 55)
                votes++;
        }
        return votes >= 3 ? new Point(x, y) : null;
    }

    public static FillSuggestion[] Plan(ObservedBoard board, SolveResult solved, ChallengeProgress? challenge)
    {
        var legal = solved.Suggestions.Where(suggestion =>
            board.Cells[(suggestion.Row - 1) * 9 + suggestion.Column - 1] is { HasIce: false, Reading.State: DigitState.Blank });
        if (challenge?.Unit is not (ChallengeUnit.Rows or ChallengeUnit.Columns or ChallengeUnit.Regions))
            return legal.ToArray();

        int Unit(int row, int column) => challenge.Unit switch
        {
            ChallengeUnit.Rows => row,
            ChallengeUnit.Columns => column,
            _ => board.Regions![row * 9 + column]
        };

        int[] blanks = new int[9];
        for (int index = 0; index < board.Cells.Length; index++)
        {
            if (board.Cells[index].Reading.Digit is null)
                blanks[Unit(index / 9, index % 9)]++;
        }
        return legal.OrderBy(action => blanks[Unit(action.Row - 1, action.Column - 1)]).ToArray();
    }

    public static bool IsSameBoard(ObservedBoard before, ObservedBoard after)
    {
        if (after.Mode != before.Mode || before.Regions is null || after.Regions is null) return false;
        for (int index = 0; index < before.Cells.Length; index++)
        {
            ObservedCell prior = before.Cells[index];
            ObservedCell current = after.Cells[index];
            if (before.Regions[index] != after.Regions[index] || prior.Reading.State != current.Reading.State
                || prior.Reading.Digit != current.Reading.Digit || prior.HasIce != current.HasIce || prior.IceHits != current.IceHits)
                return false;
        }
        return true;
    }

    public static bool MatchesReadback(ObservedBoard before, ObservedBoard after, FillSuggestion entry)
    {
        if (after.Mode != before.Mode || before.Regions is null || after.Regions is null) return false;

        int target = (entry.Row - 1) * 9 + entry.Column - 1;
        if (after.Cells[target].Reading.Digit != entry.Digit) return false;

        for (int index = 0; index < before.Cells.Length; index++)
        {
            if (before.Regions[index] != after.Regions[index]) return false;
            if (index == target) continue;

            int? prior = before.Cells[index].Reading.SolverValue;
            int? current = after.Cells[index].Reading.SolverValue;
            if (prior is not null && prior != current) return false;
            if (before.Cells[index].HasIce && current is > 0 && after.Cells[index].Reading.State != DigitState.Given)
                return false;
        }
        return true;
    }
}
