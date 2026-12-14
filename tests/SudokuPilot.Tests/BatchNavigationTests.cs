using System.Drawing;
using SudokuPilot.Capture;
using SudokuPilot.Gameplay;
using SudokuPilot.Recognition;
using Xunit;

namespace SudokuPilot.Tests;

public sealed class BatchNavigationTests
{
    [Fact]
    public void SpeedProfilesPreserveChallengeTimingAndWaitForStableReads()
    {
        Assert.Same(PlaySpeed.Safe, PlaySpeed.Parse(null));
        Assert.Throws<ArgumentException>(() => PlaySpeed.Parse("turbo"));
        var fast = PlaySpeed.Parse("fast");
        Assert.Same(fast, fast.ForBoard(GameHudReader.Parse("Classic Easy Time: 00:10")));
        Assert.Same(PlaySpeed.Safe, fast.ForBoard(GameHudReader.Parse("Ice Breaker Hard")));
        Assert.Same(PlaySpeed.Safe, fast.ForBoard(GameHudReader.Parse("Irregular Easy 1/3 rows")));
        Assert.Equal(fast.PollMs, fast.NextReadDelay(150, 0));
        Assert.Equal(fast.StableMs - 150, fast.NextReadDelay(150, 1));
        Assert.Equal(fast.PollMs, fast.NextReadDelay(800, 1));
        Assert.Equal(700, PlaySpeed.Safe.InitialDelay(GameMode.IceBreaker, 100));
        Assert.Equal(280, PlaySpeed.Safe.InitialDelay(GameMode.Classic, 100));
        Assert.Equal(220, PlaySpeed.Balanced.InitialDelay(GameMode.Irregular, null));
        Assert.Equal(900, fast.InitialDelay(GameMode.Classic, 900));
    }

    [Theory]
    [InlineData(0, 8)]
    [InlineData(8, 0)]
    public void CroppedSelectionPreservesClientCoordinates(int row, int column)
    {
        var board = new BoardGeometry(new Rectangle(94, 178, 618, 612));
        Rectangle area = GameInteraction.SelectionArea(board, row, 925);
        var local = board.Bounds;
        local.Offset(-area.X, -area.Y);
        var cropped = new BoardGeometry(local);
        var cell = cropped.Cell(row, column);
        Assert.True(new Rectangle(Point.Empty, area.Size).Contains(cell));
        cell.Offset(area.Location);
        Assert.Equal(board.Cell(row, column), cell);
        using var image = new Bitmap(area.Width, area.Height);
        using (var graphics = Graphics.FromImage(image)) graphics.Clear(Color.Blue);
        var point = GameInteraction.FindNumberButton(new PixelImage(image), cropped, column + 1);
        Assert.NotNull(point);
        var client = point.Value;
        client.Offset(area.Location);
        Assert.Equal(board.Center(8, column).X, client.X);
        Assert.InRange(client.Y, board.Bounds.Bottom, area.Bottom - 1);
    }

    [Fact]
    public void TimerTextBesideGrandmasterDoesNotHideTheOrdinaryHeader()
    {
        using var bitmap = new Bitmap(1185, 1083);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.FromArgb(0, 73, 175));
            graphics.FillRectangle(Brushes.White, 538, 60, 4, 22);
        }
        TextWord[][] words =
        [
            [new("Classic", new(177, 57, 115, 29)), new("Grandmaster", new(301, 57, 210, 29)),
                new("Time:", new(523, 60, 65, 24))]
        ];
        var screen = new GameScreen(new PixelImage(bitmap), words);
        Assert.True(screen.HasBoardTitle(GameMode.Classic, "Grandmaster", false));
        Assert.False(screen.HasBoardTitle(GameMode.Classic, "Grandmaster", true));
    }

    [Fact]
    public void IrregularGrandmasterCanBeConfirmedWhenItsTimerOverlapsTheTitle()
    {
        using var bitmap = new Bitmap(Path.Combine(AppContext.BaseDirectory, "fixtures", "irregular-grandmaster-overlapping-timer.png"));
        var image = new PixelImage(bitmap);
        var reader = new GameTextReader();
        GameScreen screen = GameScreen.Read(reader, image, default);

        Assert.True(screen.HasBoardTitle(GameMode.Irregular, "Grandmaster", false));
        Assert.False(screen.HasBoardTitle(GameMode.Irregular, "Grandmaster", true));
        Assert.False(screen.HasBoardTitle(GameMode.Irregular, "Master", false));
        Assert.False(screen.HasBoardTitle(GameMode.Classic, "Grandmaster", false));
        var board = Assert.IsType<BoardGeometry>(BoardLocator.Locate(image));
        GameHud hud = new GameHudReader(reader).Read(image, board, default);
        Assert.True(new GameTarget(GameMode.Irregular, "Grandmaster", false).Matches(hud));
        Assert.True(hud.HasTimer);
    }

    [Fact]
    public void CountsOnlyVerifiedWinsAndNeverOpensAnotherGameAfterTheRequestedCount()
    {
        int opened = 0, replayed = 0;
        List<SingleGameResult> games = [];

        string? reason = PlayCommand.PlayRounds(2, games, () =>
        {
            opened++;
            return new(GameEnd.Complete, 40, 40, null, 0);
        }, () => replayed++);

        Assert.Null(reason);
        Assert.Equal(2, opened);
        Assert.Equal(1, replayed);
        Assert.All(games, game => Assert.Equal(GameEnd.Complete, game.End));
    }

    [Fact]
    public void AStoppedGameDoesNotReplay()
    {
        List<SingleGameResult> games = [];
        string? reason = PlayCommand.PlayRounds(3, games, () => new(GameEnd.None, 4, 5, "Readback stopped", 1),
            () => throw new InvalidOperationException("The batch should not replay."));

        Assert.Equal("Readback stopped", reason);
        Assert.Equal(GameEnd.None, Assert.Single(games).End);
    }

    [Fact]
    public void AnOpenedBoardMustMatchTheRequestedDifficultyAndEntry()
    {
        var request = new GameTarget(GameMode.Classic, "Medium", false);

        Assert.True(request.Matches(GameHudReader.Parse("Classic Medium Time: 00:10")));
        Assert.False(request.Matches(GameHudReader.Parse("Classic Easy Time: 00:10")));
        Assert.False(request.Matches(GameHudReader.Parse("Classic Medium 0/3 rows Mistakes: 0/3")));
    }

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

    [Fact]
    public void AnimationClicksStopBeforeReplayAndRequireAnOrdinaryVictory()
    {
        PixelImage image = BlankImage();
        TextWord[] banner = [new("Congratulations!", new(380, 180, 260, 36))];
        TextWord[] complete = [new("Puzzle", new(400, 260, 90, 36)), new("Complete!", new(500, 260, 120, 36))];
        TextWord[] done = [new("Done", new(380, 630, 100, 36))];
        TextWord[] replay = [new("Play", new(680, 630, 70, 36)), new("Again", new(760, 630, 100, 36))];
        TextWord[] challenge = [new("Challenge", new(380, 260, 110, 36)), complete[1]];
        TextWord[] conflict = [new("Save", new(400, 260, 90, 36)), new("Conflict", new(500, 260, 120, 36))];

        Assert.Null(new GameScreen(image, [banner]).VictoryAnimation());
        Assert.Equal(banner[0].Bounds, new GameScreen(image, [banner, complete]).VictoryAnimation());
        foreach (var line in new[] { done, replay, challenge, conflict })
        {
            var partial = new GameScreen(image, [banner, [new("LEVEL", new(400, 350, 120, 32))], line]);
            Assert.Null(partial.VictoryAnimation());
            Assert.Null(partial.PlayAgain());
        }

        var ready = new GameScreen(image, [banner, complete, done, replay]);
        Assert.Null(ready.VictoryAnimation());
        Assert.Equal(new Rectangle(680, 630, 180, 36), ready.PlayAgain());
        TextWord[] misplaced = [new("Done", new(380, 450, 100, 36))];
        Assert.Null(new GameScreen(image, [banner, complete, misplaced, replay]).PlayAgain());
    }

    private static PixelImage BlankImage(Color? color = null)
    {
        using var image = new Bitmap(1284, 884);
        using var graphics = Graphics.FromImage(image);
        graphics.Clear(color ?? Color.White);
        return new PixelImage(image);
    }
}
