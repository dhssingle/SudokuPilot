using SudokuPilot.Recognition;
using Xunit;

namespace SudokuPilot.Tests;

public sealed class GameHudTests
{
    [Fact]
    public void ReadsIceProgressWithoutTreatingItAsCompletion()
    {
        const string text = "Ice Breaker Easy Time: 02:05 1 / 6 Cleared 12 Moves";

        GameHud hud = GameHudReader.Parse(text);

        Assert.Equal(GameMode.IceBreaker, hud.Mode);
        Assert.True(hud.HasTimer);
        Assert.Equal(new IceProgress(1, 6, 12), hud.Ice);
        Assert.Equal(GameEnd.None, GameHudReader.ParseEnd("6/6 Cleared 7 Moves"));
        Assert.Equal(GameEnd.Complete, GameHudReader.ParseEnd("Challenge Complete 200 XP"));
    }

    [Theory]
    [InlineData("Ice Breaker Hard 7/6 Cleared 8 Moves")]
    [InlineData("Ice Breaker Easy 0/6 Cleared Moves")]
    [InlineData("Classic Easy 1/6 Cleared 8 Moves")]
    public void DoesNotUseUntrustedMoveBudget(string text)
    {
        Assert.Null(GameHudReader.Parse(text).Ice);
    }

    [Fact]
    public void DistinguishesFailureAndPauseFromWinning()
    {
        Assert.Equal(GameEnd.Failed, GameHudReader.ParseEnd("Challenge Failed"));
        Assert.Equal(GameEnd.Interrupted, GameHudReader.ParseEnd("Leave Challenge?"));
        Assert.Equal(GameEnd.None, GameHudReader.ParseEnd("Complete 3 Columns"));
        Assert.Equal(GameEnd.Complete, GameHudReader.ParseEnd("Congratulations! Easy Time 16:13 Best Time 00:41 Mistakes 0"));
        Assert.Equal(GameEnd.None, GameHudReader.ParseEnd("Congratulations! A new award is unlocked."));
    }

    [Fact]
    public void ReadsTheActualIrregularChallengeGoal()
    {
        GameHud hud = GameHudReader.Parse("Irregular Medium Time: 00:22 0/3 rows Mistakes: 0/3");

        Assert.Equal(GameMode.Irregular, hud.Mode);
        Assert.Equal(new ChallengeProgress(0, 3, ChallengeUnit.Rows, 0), hud.Challenge);
    }

    [Theory]
    [InlineData("Classic Easy Time: 11:3O", true)]
    [InlineData("Microsoft Sudoku Classic Irregular Daily Challenges", false)]
    [InlineData("Irregular Grandmastéime: 04:29", true)]
    [InlineData("Irregular Grandmastéime: 04:99", false)]
    [InlineData("Irregular Grandmastéime:", false)]
    [InlineData("Irregular Grandmastéime: 04:29 0/3 rows", false)]
    public void UsesTheModeAndDifficultyEvenWhenTheClockIsPartlyUnreadable(string text, bool active)
    {
        Assert.Equal(active, GameHudReader.Parse(text).HasActiveTitle);
    }
}
