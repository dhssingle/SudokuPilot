using System.Drawing;
using SudokuPilot.Capture;
using SudokuPilot.Recognition;
using Xunit;

namespace SudokuPilot.Tests;

public sealed class BatchNavigationTests
{
    [Fact]
    public void MainMenuRequiresAllThreeAlignedTilesAndNoBlockingPrompt()
    {
        TextWord[][] words =
        [
            [new("Microsoft", new(74, 15, 166, 30)), new("Sudoku", new(251, 16, 128, 29))],
            [new("Classic", new(150, 461, 95, 25))],
            [new("Irregular", new(534, 457, 124, 32))],
            [new("Daily", new(916, 457, 71, 33)), new("Challenges", new(996, 457, 158, 32))]
        ];
        PixelImage image = BlankImage();

        Assert.Equal(new Rectangle(150, 461, 95, 25), new GameScreen(image, words).MainMenuTarget("Classic"));
        Assert.Null(new GameScreen(image, words[..3]).MainMenuTarget("Classic"));
        TextWord[] prompt = [new("Save", new(511, 158, 80, 34)), new("Conflict", new(607, 158, 130, 34))];
        Assert.Null(new GameScreen(image, [.. words, prompt]).MainMenuTarget("Classic"));
    }

    [Fact]
    public void DifficultyButtonsAreVerifiedAgainstTheModeAndTheButtonColor()
    {
        TextWord[][] labels = GameScreen.Difficulties.Select((name, index) =>
            new[] { new TextWord(name, new Rectangle(440, 265 + index * 83, 140, 26)) }).ToArray();
        TextWord[][] words = [[new("Classic", new(580, 159, 120, 30))], .. labels];
        var active = new GameScreen(BlankImage(Color.FromArgb(24, 110, 198)), words);
        var inactive = new GameScreen(BlankImage(), words);

        Assert.Equal(labels[1][0].Bounds, active.DifficultyTarget(GameMode.Classic, "medium"));
        Assert.Null(active.DifficultyTarget(GameMode.Irregular, "Medium"));
        Assert.Null(inactive.DifficultyTarget(GameMode.Classic, "Medium"));
    }

    [Fact]
    public void DailyVictoryNeedsAVisibleDoneControlAndCannotBeAnOrdinaryVictory()
    {
        TextWord[] result = [new("Challenge", new(380, 160, 130, 36)), new("Complete", new(525, 160, 110, 36))];
        TextWord[] done = [new("Done", new(380, 630, 100, 36))];
        PixelImage image = BlankImage();

        Assert.Null(new GameScreen(image, [result]).Done(GameEnd.Complete, true));
        var completed = new GameScreen(image, [result, done]);
        Assert.Equal(done[0].Bounds, completed.Done(GameEnd.Complete, true));
        Assert.Null(completed.Done(GameEnd.Complete, false));
    }

    private static PixelImage BlankImage(Color? color = null)
    {
        using var image = new Bitmap(1284, 884);
        using var graphics = Graphics.FromImage(image);
        graphics.Clear(color ?? Color.White);
        return new PixelImage(image);
    }
}
