using System.Drawing;
using System.Text.Json;
using SudokuPilot.Capture;
using SudokuPilot.Gameplay;
using SudokuPilot.Recognition;
using SudokuPilot.Solver;
using Xunit;

namespace SudokuPilot.Tests;

public sealed class GameplayTests
{
    [Fact]
    public void ListsDryRunActionsWithoutAccessingTheDesktop()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "fixtures", "classic-windowed.png");
        using var image = new Bitmap(path);
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exit = Program.Run(["run", "--dry-run", "--input", path, "--board", $"0,0,{image.Width},{image.Height}"], output, error);

        Assert.Equal(0, exit);
        Assert.Empty(error.ToString());
        using var report = JsonDocument.Parse(output.ToString());
        Assert.Equal(0, report.RootElement.GetProperty("entries").GetInt32());
        Assert.Equal("classic", report.RootElement.GetProperty("mode").GetString());
        Assert.Equal(39, report.RootElement.GetProperty("actions").GetArrayLength());
    }

    [Fact]
    public void ImageCannotBeUsedForLiveInput()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        int exit = Program.Run(["run", "--input", "board.png"], output, error);

        Assert.Equal(2, exit);
        Assert.Contains("requires --dry-run", error.ToString());
    }

    [Fact]
    public void ReadbackRejectsChangesOutsideThePlannedCell()
    {
        var geometry = new BoardGeometry(new Rectangle(0, 0, 450, 450));
        var blank = new ObservedCell(new DigitReading(DigitState.Blank), false);
        ObservedCell[] initial = Enumerable.Repeat(blank, 81).ToArray();
        initial[2] = new(new(DigitState.Given, 3), false);
        var before = new ObservedBoard(GameMode.Classic, geometry, RegionMap.Classic, initial);
        ObservedCell[] current = (ObservedCell[])initial.Clone();
        var after = before with { Cells = current };
        var action = new FillSuggestion(1, 1, 9);

        current[2] = new(new(DigitState.Given, 3, 0.9), false);
        Assert.True(GameInteraction.IsSameBoard(before, after));
        Assert.False(GameInteraction.MatchesReadback(before, after, action));
        current[0] = new(new(DigitState.Entered, 9), false);
        Assert.False(GameInteraction.IsSameBoard(before, after));
        Assert.True(GameInteraction.MatchesReadback(before, after, action));
        current[1] = new(new(DigitState.Entered, 2), false);
        Assert.False(GameInteraction.MatchesReadback(before, after, action));
    }
}
