using SudokuPilot.Solver;
using Xunit;

namespace SudokuPilot.Tests;

public sealed class SudokuSolverTests
{
    private const string Puzzle = "530070000600195000098000060800060003400803001700020006060000280000419005000080079";
    private const string Solution = "534678912672195348198342567859761423426853791713924856961537284287419635345286179";

    [Theory]
    [InlineData(Puzzle, Solution)]
    [InlineData(
        "100007090030020008009600500005300900010080002600004000300000010040000007007000300",
        "162857493534129678789643521475312986913586742628794135356478219241935867897261354")]
    [InlineData(Solution, Solution)]
    public void FindsUniqueClassicSolutionWithoutMutatingInput(string puzzle, string solution)
    {
        int?[] snapshot = Parse(puzzle);
        var board = new SudokuBoard(snapshot, RegionMap.Classic);

        SolveResult result = SudokuSolver.Solve(board);

        Assert.Equal(SolveStatus.Unique, result.Status);
        Assert.Equal(Parse(solution).Select(digit => digit!.Value), result.Solution);
        Assert.Equal(snapshot.Count(digit => digit == 0), result.Suggestions.Count);
        Assert.Equal(snapshot, Enumerable.Range(0, 81).Select(index => board[index]));
        AssertValidSolution(result.Solution!, board.Regions);
    }

    [Theory]
    [InlineData(14, 24)]
    [InlineData(29, 48)]
    public void SolvesDistinctIrregularLayouts(int first, int second)
    {
        int[] regions = Enumerable.Range(0, 81).Select(index => RegionMap.Classic[index]).ToArray();
        (regions[first], regions[second]) = (regions[second], regions[first]);
        var map = new RegionMap(regions);
        int?[] cells = Parse(Solution);
        cells[first] = 0;
        cells[second] = 0;

        SolveResult result = SudokuSolver.Solve(new SudokuBoard(cells, map));

        Assert.Equal(SolveStatus.Unique, result.Status);
        Assert.Equal(2, result.Suggestions.Count);
        AssertValidSolution(result.Solution!, map);
    }

    [Fact]
    public void RejectsWrongSizeWrongCountsAndDisconnectedRegions()
    {
        int[] regions = Enumerable.Range(0, 81).Select(index => RegionMap.Classic[index]).ToArray();
        Assert.Throws<ArgumentException>(() => new RegionMap(regions[..80]));
        Assert.Throws<ArgumentException>(() => new RegionMap(Enumerable.Repeat(0, 81)));
        (regions[0], regions[80]) = (regions[80], regions[0]);
        Assert.Throws<ArgumentException>(() => new RegionMap(regions));
    }

    [Theory]
    [InlineData("533070000600195000098000060800060003400803001700020006060000280000419005000080079", "Invalid")]
    [InlineData("531070000600195000098000060800060003400803001700020006060000280000419005000080079", "Unsolvable")]
    public void DistinguishesDuplicateGivensFromUnsatisfiableBoard(string puzzle, string expected)
    {
        SolveResult result = SudokuSolver.Solve(new SudokuBoard(Parse(puzzle), RegionMap.Classic));

        Assert.Equal(expected, result.Status.ToString());
        Assert.Null(result.Solution);
        Assert.Empty(result.Suggestions);
    }

    [Fact]
    public void DoesNotSuggestFillingUnknownCellInUniqueBoard()
    {
        int?[] cells = Parse(Puzzle);
        cells[2] = null;

        SolveResult result = SudokuSolver.Solve(new SudokuBoard(cells, RegionMap.Classic));

        Assert.Equal(SolveStatus.Unique, result.Status);
        Assert.DoesNotContain(result.Suggestions, action => action.Row == 1 && action.Column == 3);
        Assert.Contains(new FillSuggestion(1, 4, 6), result.Suggestions);
    }

    [Fact]
    public void ProvesForcedDigitsInsteadOfComparingTwoSampleSolutions()
    {
        int?[] cells = Parse(Solution);
        for (int index = 0; index < cells.Length; index++)
        {
            if (cells[index] is >= 1 and <= 3) cells[index] = 0;
        }
        cells[2] = 0; // This 4 is forced even though 1, 2 and 3 can be permuted.

        SolveResult result = SudokuSolver.Solve(new SudokuBoard(cells, RegionMap.Classic));

        Assert.Equal(SolveStatus.Multiple, result.Status);
        Assert.Null(result.Solution);
        Assert.Equal(new FillSuggestion(1, 3, 4), Assert.Single(result.Suggestions));
    }

    private static int?[] Parse(string digits) => digits.Select(digit => (int?)(digit - '0')).ToArray();

    private static void AssertValidSolution(int[] digits, RegionMap map)
    {
        int[] expected = Enumerable.Range(1, 9).ToArray();
        for (int unit = 0; unit < 9; unit++)
        {
            Assert.Equal(expected, digits.Skip(unit * 9).Take(9).Order());
            Assert.Equal(expected, Enumerable.Range(0, 9).Select(row => digits[row * 9 + unit]).Order());
            Assert.Equal(expected, Enumerable.Range(0, 81).Where(index => map[index] == unit).Select(index => digits[index]).Order());
        }
    }
}
