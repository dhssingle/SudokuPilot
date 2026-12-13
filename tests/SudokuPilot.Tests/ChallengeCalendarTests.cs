using System.Drawing;
using System.Globalization;
using SudokuPilot.Capture;
using SudokuPilot.Recognition;
using Xunit;

namespace SudokuPilot.Tests;

public sealed class ChallengeCalendarTests
{
    [Theory]
    [InlineData(2026, 11, 30)]
    [InlineData(2026, 12, 11)]
    [InlineData(2026, 8, 19)]
    [InlineData(2026, 2, 28)]
    public void ReadsEveryDateFromTheVisibleMonthAndKeepsFutureDatesUnavailable(int year, int month, int day)
    {
        var today = new DateOnly(year, month, day);
        GameScreen screen = DrawCalendar(today);

        CalendarDay[] days = Assert.IsType<CalendarDay[]>(ChallengeCalendar.ReadDays(screen, today));
        Assert.Equal(DateTime.DaysInMonth(year, month), days.Length);
        Assert.Equal(ChallengeAvailability.Completed, days[0].Availability);
        Assert.Equal(today, days[day - 1].Date);
        Assert.Equal(ChallengeAvailability.Pending, days[day - 1].Availability);
        Assert.All(days[day..], future => Assert.Equal(ChallengeAvailability.Unavailable, future.Availability));
    }

    [Fact]
    public void RefusesAnUnexpectedCalendarLayout()
    {
        GameScreen screen = DrawCalendar(new DateOnly(2026, 11, 30));

        Assert.Null(ChallengeCalendar.ReadDays(screen, new DateOnly(2026, 12, 1)));
    }

    [Fact]
    public void AnAlreadyFinishedMonthHasNoPendingDatesAndStillSeparatesFutureDates()
    {
        var today = new DateOnly(2026, 12, 11);
        GameScreen screen = DrawCalendar(today, allOpenedDatesCompleted: true, selectedDate: today.Day);

        CalendarDay[] days = Assert.IsType<CalendarDay[]>(ChallengeCalendar.ReadDays(screen, today));
        Assert.All(days[..today.Day], day => Assert.Equal(ChallengeAvailability.Completed, day.Availability));
        Assert.All(days[today.Day..], day => Assert.Equal(ChallengeAvailability.Unavailable, day.Availability));
    }

    [Fact]
    public void OnlyExposesChallengeCardsOnTheRequestedDate()
    {
        var today = new DateOnly(2026, 11, 30);
        using var bitmap = new Bitmap(1284, 884);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.White);
        TextWord[][] words =
        [
            [new("Microsoft", new(130, 15, 165, 30)), new("Sudoku", new(308, 15, 128, 30))],
            [new("November", new(192, 108, 95, 15)), new("24", new(295, 108, 17, 15))],
            [new("Calendar", new(422, 113, 74, 15))],
            [new("Expert", new(107, 260, 65, 16))],
            [new("XP", new(283, 302, 28, 16))],
            [new("Classic", new(222, 661, 94, 25))],
            [new("Easy", new(483, 261, 38, 17))],
            [new("XP", new(650, 302, 28, 16))],
            [new("Irregular", new(580, 661, 124, 26))],
            [new("Medium", new(853, 260, 68, 15))],
            [new("Ice", new(936, 663, 38, 23)), new("Breaker", new(985, 661, 110, 25))]
        ];
        var screen = new GameScreen(new PixelImage(bitmap), words);

        Assert.Null(ChallengeCalendar.ReadCards(screen, today, today));
        var cards = Assert.IsType<ChallengeCard[]>(ChallengeCalendar.ReadCards(screen, today.AddDays(-6), today));
        Assert.Equal(new[] { GameMode.Classic, GameMode.Irregular, GameMode.IceBreaker }, cards.Select(card => card.Mode));
        Assert.Equal(ChallengeAvailability.Pending, cards[0].Availability);
        Assert.Equal(ChallengeAvailability.Pending, cards[1].Availability);
        Assert.Equal(ChallengeAvailability.Unknown, cards[2].Availability);
    }

    [Theory]
    [InlineData(3, 10, "Easy", "Hard", "Easy")]
    [InlineData(4, 1, "Expert", "Easy", "Easy")]
    [InlineData(5, 1, "Medium", "Medium", "Medium")]
    [InlineData(7, 1, "Easy", "Easy", "Hard")]
    [InlineData(7, 5, "Medium", "Easy", "Easy")]
    [InlineData(7, 6, "Easy", "Easy", "Hard")]
    public void ReadsTheDateLabelMissedByFullScreenOcr(int month, int day,
        string classic, string irregular, string iceBreaker)
    {
        var selected = new DateOnly(2026, month, day);
        var today = new DateOnly(2026, month, DateTime.DaysInMonth(2026, month));
        using var bitmap = new Bitmap(Path.Combine(AppContext.BaseDirectory, "fixtures", $"calendar-date-{selected:yyyy-MM-dd}.png"));
        var image = new PixelImage(bitmap);
        var reader = new GameTextReader();
        TextWord[][] words = reader.ReadWords(image, new Rectangle(Point.Empty, bitmap.Size), CancellationToken.None);

        Assert.Null(ChallengeCalendar.ReadCards(new GameScreen(image, words), selected, today));

        var screen = new GameScreen(image, words, reader);
        var cards = Assert.IsType<ChallengeCard[]>(ChallengeCalendar.ReadCards(screen, selected, today));
        Assert.Equal(new[] { GameMode.Classic, GameMode.Irregular, GameMode.IceBreaker }, cards.Select(card => card.Mode));
        Assert.Equal(new[] { classic, irregular, iceBreaker }, cards.Select(card => card.Difficulty));
        Assert.All(cards, card => Assert.Equal(ChallengeAvailability.Pending, card.Availability));
        Assert.Null(ChallengeCalendar.ReadCards(screen, selected.AddDays(1), today));

        TextWord[] differentDate = [new(selected.ToString("MMMM", CultureInfo.InvariantCulture), new(574, 205, 44, 18)),
            new((day + 1).ToString(CultureInfo.InvariantCulture), new(628, 205, 22, 18))];
        var conflictingScreen = new GameScreen(image, [.. words, differentDate], reader);
        Assert.Null(ChallengeCalendar.ReadCards(conflictingScreen, selected, today));
    }

    [Fact]
    public void MonthEndNoticeRequiresTheMonthHeadingAndDismissInstruction()
    {
        using var bitmap = new Bitmap(1284, 884);
        var image = new PixelImage(bitmap);
        TextWord[] heading =
            [new("November", new(474, 270, 188, 40)), new("is", new(669, 270, 25, 40)), new("over", new(699, 270, 82, 40))];
        TextWord[] instruction =
        [
            new("Tap", new(491, 595, 40, 28)), new("anywhere", new(539, 595, 109, 28)),
            new("to", new(652, 595, 28, 28)), new("continue", new(689, 595, 100, 28))
        ];

        TextWord[] welcome = [new("Happy", new(474, 270, 90, 40)), new("December!", new(572, 270, 210, 40))];
        Assert.Null(ChallengeCalendar.MonthNotice(new GameScreen(image, [instruction]), welcome: false));
        Assert.NotNull(ChallengeCalendar.MonthNotice(new GameScreen(image, [heading, instruction]), welcome: false));
        Assert.Null(ChallengeCalendar.MonthNotice(new GameScreen(image, [heading, instruction]), welcome: true));
        Assert.NotNull(ChallengeCalendar.MonthNotice(new GameScreen(image, [welcome, instruction]), welcome: true));
    }

    private static GameScreen DrawCalendar(DateOnly today, bool allOpenedDatesCompleted = false, int selectedDate = 0)
    {
        const int strideX = 150, strideY = 94, left = 80, top = 246;
        using var bitmap = new Bitmap(1284, 884);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.FromArgb(255, 190, 36));
        List<TextWord[]> lines =
        [
            [new("Microsoft", new(74, 15, 166, 30)), new("Sudoku", new(251, 16, 128, 29))]
        ];
        string[] headings = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
        int offset = (int)new DateOnly(today.Year, today.Month, 1).DayOfWeek;
        int days = DateTime.DaysInMonth(today.Year, today.Month);
        int weeks = (days + offset + 6) / 7;
        for (int column = 0; column < 7; column++)
            lines.Add([new(headings[column], new(left + 56 + strideX * column, 213, 38, 20))]);

        using var pending = new SolidBrush(Color.FromArgb(255, 74, 4));
        using var completed = new SolidBrush(Color.FromArgb(6, 128, 16));
        using var unavailable = new SolidBrush(Color.FromArgb(164, 151, 106));
        using var future = new SolidBrush(Color.FromArgb(255, 173, 102));
        for (int slot = 0; slot < weeks * 7; slot++)
        {
            int number = slot - offset + 1;
            int x = left + slot % 7 * strideX;
            int y = top + slot / 7 * strideY;
            var brush = number is < 1 || number > days ? unavailable : number > today.Day ? future
                : number == 1 || allOpenedDatesCompleted ? completed : pending;
            graphics.FillRectangle(brush, x, y, strideX - 7, strideY - 8);
            if (number == selectedDate && brush == completed)
                graphics.FillRectangle(Brushes.White, x + 4, y + 4, strideX - 15, strideY - 16);
            if (number is >= 1 && number <= days)
                lines.Add([new(number.ToString(CultureInfo.InvariantCulture), new(x + 5, y + 5, 24, 18))]);
        }
        return new GameScreen(new PixelImage(bitmap), lines.ToArray());
    }
}
