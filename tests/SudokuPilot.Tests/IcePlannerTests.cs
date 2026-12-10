using System.Drawing;
using SudokuPilot.Capture;
using SudokuPilot.Gameplay;
using SudokuPilot.Recognition;
using SudokuPilot.Solver;
using Xunit;

namespace SudokuPilot.Tests;

public sealed class IcePlannerTests
{
    [Fact]
    public void BacktracksWhenTheFirstMoveCannotReachTheGoalInBudget()
    {
        var cells = Enumerable.Repeat(new ObservedCell(new(DigitState.Blank), false), 81).ToArray();
        foreach (int index in new[] { 0, 4, 27, 31 }) cells[index] = new(new(DigitState.Unknown), true, 1);
        var board = new ObservedBoard(GameMode.IceBreaker, new BoardGeometry(new Rectangle(0, 0, 450, 450)), RegionMap.Classic, cells);
        var first = new FillSuggestion(1, 3, 2);
        var reachable = new FillSuggestion(5, 1, 6);
        var solved = new SolveResult(SolveStatus.Multiple, null, [first, reachable, new FillSuggestion(5, 5, 4)]);

        IcePlan result = IcePlanner.Plan(board, solved, new IceProgress(0, 4, 2), default);

        Assert.Equal(reachable, result.Next);
        Assert.Equal(2, result.PlannedMoves);
        Assert.Null(IcePlanner.Plan(board, solved, new IceProgress(0, 4, 1), default).Next);
    }

    [Fact]
    public void ReadsAllDamageStatesAndVerifiesRealIceTransition()
    {
        ObservedBoard start = Read("ice-initial.png");
        ObservedBoard after = Read("ice-after-one-move.png");
        Assert.Equal(new int?[] { 2, 2, 1, 3, 1, 3 }, start.Cells.Where(cell => cell.HasIce).Select(cell => cell.IceHits));
        Assert.Equal(new int?[] { 1, 2, 1, 3, 3 }, after.Cells.Where(cell => cell.HasIce).Select(cell => cell.IceHits));

        var progress = new IceProgress(0, 6, 13);
        var played = new FillSuggestion(1, 2, 6);
        Assert.True(IcePlanner.MatchesReadback(start, after, played, progress, new IceProgress(1, 6, 12)));
        Assert.False(IcePlanner.MatchesReadback(start, after, played, progress, new IceProgress(1, 6, 11)));

        SolveResult solved = SudokuSolver.Solve(start.ToPuzzle()!);
        IcePlan result = IcePlanner.Plan(start, solved, progress, default);
        FillSuggestion selected = Assert.IsType<FillSuggestion>(result.Next);
        Assert.InRange(result.PlannedMoves, 1, 13);
        Assert.Equal(DigitState.Blank, start.Cells[(selected.Row - 1) * 9 + selected.Column - 1].Reading.State);
    }

    private static ObservedBoard Read(string file)
    {
        using var bitmap = new Bitmap(Path.Combine(AppContext.BaseDirectory, "fixtures", file));
        return BoardReader.Read(new PixelImage(bitmap), new BoardGeometry(new Rectangle(Point.Empty, bitmap.Size)), GameMode.IceBreaker, default);
    }
}
