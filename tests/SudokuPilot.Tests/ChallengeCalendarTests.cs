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

    private static GameScreen DrawCalendar(DateOnly today)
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
        for (int slot = 0; slot < weeks * 7; slot++)
        {
            int number = slot - offset + 1;
            int x = left + slot % 7 * strideX;
            int y = top + slot / 7 * strideY;
            var brush = number is < 1 || number > today.Day ? unavailable : number == 1 ? completed : pending;
            graphics.FillRectangle(brush, x, y, strideX - 7, strideY - 8);
            if (number is >= 1 && number <= days)
                lines.Add([new(number.ToString(CultureInfo.InvariantCulture), new(x + 5, y + 5, 24, 18))]);
        }
        return new GameScreen(new PixelImage(bitmap), lines.ToArray());
    }
}
