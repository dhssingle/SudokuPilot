using System.Drawing;
using System.Globalization;
using SudokuPilot.Capture;

namespace SudokuPilot.Recognition;

internal enum ChallengeAvailability { Unknown, Pending, Completed, Unavailable }

internal sealed record CalendarDay(DateOnly Date, ChallengeAvailability Availability, Rectangle Target);

internal sealed record ChallengeCard(GameMode Mode, string? Difficulty, ChallengeAvailability Availability, Rectangle Target);

internal static class ChallengeCalendar
{
    private static readonly string[] Weekdays = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
    private static readonly string[] Labels = ["Classic", "Irregular", "Ice Breaker"];
    private static readonly GameMode[] Modes = [GameMode.Classic, GameMode.Irregular, GameMode.IceBreaker];

    public static Rectangle? CalendarTab(GameScreen screen) => screen.HasGameHeader() && screen.BlockingPrompt is null
        ? screen.Locate("Calendar", screen.Area(0.06, 0.08, 0.86, 0.25)) : null;

    public static Rectangle? MonthNotice(GameScreen screen, bool welcome)
    {
        Rectangle titleArea = screen.Area(0.2, 0.2, 0.8, 0.59);
        Rectangle? title = DateTimeFormatInfo.InvariantInfo.MonthNames.Take(12)
            .Select(month => screen.Locate(welcome ? $"Happy {month}" : $"{month} is over", titleArea))
            .FirstOrDefault(box => box is not null);
        Rectangle? dismiss = screen.Locate("Tap anywhere to continue", screen.Area(0.2, 0.44, 0.8, 0.89));
        return title is { } heading && dismiss is { } prompt && heading.Bottom < prompt.Top
            && Math.Abs(GameScreen.Center(heading).X - GameScreen.Center(prompt).X) <= heading.Width / 3
            ? prompt : null;
    }

    public static CalendarDay[]? ReadDays(GameScreen screen, DateOnly today)
    {
        if (!screen.HasGameHeader() || screen.BlockingPrompt is not null) return null;

        Rectangle header = screen.Area(0.02, 0.14, 0.97, 0.41);
        Rectangle?[] headings = Weekdays.Select(day => screen.Locate(day, header)).ToArray();
        var anchors = headings.Select((box, column) => (Box: box, Column: column))
            .Where(heading => heading.Box is not null).ToArray();
        if (anchors.Length < 5) return null;
        Point firstAnchor = GameScreen.Center(anchors[0].Box!.Value);
        Point lastAnchor = GameScreen.Center(anchors[^1].Box!.Value);
        int spacing = (lastAnchor.X - firstAnchor.X) / (anchors[^1].Column - anchors[0].Column);
        if (spacing < 30) return null;
        Point[] centers = Enumerable.Range(0, 7)
            .Select(column => new Point(firstAnchor.X + (column - anchors[0].Column) * spacing, firstAnchor.Y)).ToArray();
        if (centers[0].X < 0 || centers[^1].X >= screen.Image.Width
            || anchors.Any(anchor =>
            {
                Point actual = GameScreen.Center(anchor.Box!.Value);
                return Math.Abs(actual.X - centers[anchor.Column].X) > spacing / 6
                    || Math.Abs(actual.Y - firstAnchor.Y) > spacing / 8;
            }))
            return null;

        int startY = anchors.Max(anchor => anchor.Box!.Value.Bottom) + 2;
        DateOnly first = new(today.Year, today.Month, 1);
        int days = DateTime.DaysInMonth(first.Year, first.Month);
        int offset = (int)first.DayOfWeek;
        int weeks = (offset + days + 6) / 7;
        var rows = ReadRows(screen.Image, centers, startY, spacing, weeks);
        if (rows.Count != weeks) return null;

        List<CalendarDay> result = [];
        int dateLabels = 0;
        for (int week = 0; week < weeks; week++)
        {
            var (top, bottom) = rows[week];
            if (Math.Abs(bottom - top - (rows[0].Bottom - rows[0].Top)) > spacing / 6) return null;
            int y = (top + bottom) / 2;
            for (int weekday = 0; weekday < centers.Length; weekday++)
            {
                int x = centers[weekday].X;
                int number = week * 7 + weekday - offset + 1;
                ChallengeAvailability state = ReadDayTile(screen.Image, x, spacing, top, bottom);
                if (number < 1 || number > days)
                {
                    if (state != ChallengeAvailability.Unavailable) return null;
                    continue;
                }

                var date = first.AddDays(number - 1);
                // Weekday labels are centered slightly differently from the day tiles.
                // Leave a margin on both sides when looking for the printed day number.
                Rectangle tile = Rectangle.FromLTRB(Math.Max(0, x - spacing * 7 / 10), top,
                    Math.Min(screen.Image.Width, x + spacing * 6 / 10), bottom);
                Rectangle numberArea = Rectangle.FromLTRB(tile.Left, top, x, top + (bottom - top) / 2);
                bool printed = screen.Locate(number.ToString(CultureInfo.InvariantCulture), numberArea) is not null;
                if (printed) dateLabels++;
                if (date <= today && state == ChallengeAvailability.Unavailable && !printed)
                    state = ChallengeAvailability.Unknown;
                if (date > today && state is ChallengeAvailability.Pending or ChallengeAvailability.Completed)
                    state = ChallengeAvailability.Unknown;

                result.Add(new(date, state, new Rectangle(x - 3, y - 3, 6, 6)));
            }
        }

        return dateLabels >= weeks ? result.ToArray() : null;
    }

    public static ChallengeCard[]? ReadCards(GameScreen screen, DateOnly selected, DateOnly today)
    {
        Rectangle? tab = CalendarTab(screen);
        if (tab is null || selected > today || selected.Year != today.Year || selected.Month != today.Month
            || !MatchesSelectedDate(screen, tab.Value, selected, today))
            return null;

        var area = screen.Area(0.03, 0.34, 0.96, 0.85);
        Rectangle?[] footers = Labels.Select(label => screen.Locate(label, area)).ToArray();
        if (footers.Any(footer => footer is null)) return null;
        Point[] centers = footers.Select(footer => GameScreen.Center(footer!.Value)).ToArray();
        int step = (centers[2].X - centers[0].X) / 2;
        if (step < 70 || Math.Abs(centers[1].X - centers[0].X - step) > step / 10
            || centers.Any(center => Math.Abs(center.Y - centers[0].Y) > step / 10))
            return null;

        List<ChallengeCard> cards = [];
        for (int index = 0; index < Modes.Length; index++)
        {
            var center = centers[index];
            Rectangle upper = Rectangle.FromLTRB(Math.Max(0, center.X - step * 49 / 100), tab.Value.Bottom,
                Math.Min(screen.Image.Width, center.X + step * 49 / 100), center.Y - step / 3);
            var difficulty = GameScreen.Difficulties.Select(name => (Name: name, Box: screen.Locate(name, upper)))
                .Where(option => option.Box is not null).ToArray();
            ChallengeAvailability availability = ChallengeAvailability.Unknown;
            if (difficulty.Length == 1)
            {
                bool xp = screen.Locate("XP", upper) is not null;
                bool medal = HasMedal(screen.Image, center, GameScreen.Center(difficulty[0].Box!.Value).Y, step);
                if (xp ^ medal) availability = xp ? ChallengeAvailability.Pending : ChallengeAvailability.Completed;
            }
            cards.Add(new(Modes[index], difficulty.Length == 1 ? difficulty[0].Name : null, availability, footers[index]!.Value));
        }

        return cards.ToArray();
    }

    private static bool MatchesSelectedDate(GameScreen screen, Rectangle calendarTab, DateOnly selected, DateOnly today)
    {
        Rectangle tabs = Rectangle.FromLTRB(0, calendarTab.Top - calendarTab.Height * 2,
            calendarTab.Left, calendarTab.Bottom + 2);
        int matches = 0;
        foreach (TextWord[] line in screen.TextLines)
        {
            for (int index = 0; index < line.Length; index++)
            {
                TextWord word = line[index];
                if (!tabs.Contains(GameScreen.Center(word.Bounds))) continue;
                string first = word.Text.Trim('!', '?', ':', '.', ',');
                DateOnly? observed = ParseDateLabel(first, today);
                if (observed is null && index + 1 < line.Length && tabs.Contains(GameScreen.Center(line[index + 1].Bounds)))
                    observed = ParseDateLabel($"{first} {line[index + 1].Text.Trim('!', '?', ':', '.', ',')}", today);
                if (observed is null) continue;
                if (observed != selected || ++matches > 1) return false;
            }
        }
        if (matches == 1) return true;

        bool matched = false;
        foreach (string label in screen.ReadEnhancedDateLabels(calendarTab))
        {
            DateOnly? observed = ParseDateLabel(label, today);
            if (observed is null) continue;
            if (observed != selected) return false;
            matched = true;
        }
        return matched;
    }

    private static DateOnly? ParseDateLabel(string label, DateOnly today)
    {
        if (label.Equals("Today", StringComparison.OrdinalIgnoreCase)) return today;
        return DateOnly.TryParseExact(
            string.Create(CultureInfo.InvariantCulture, $"{label} {today.Year:D4}"), "MMMM d yyyy",
            CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out DateOnly date) ? date : null;
    }

    private static List<(int Top, int Bottom)> ReadRows(PixelImage image, Point[] centers, int startY, int spacing, int weeks)
    {
        List<(int Top, int Bottom)> rows = [];
        int top = -1;
        for (int y = startY; y < image.Height * 91 / 100 && rows.Count < weeks; y++)
        {
            bool tileRow = centers.Count(point => ReadTile(image[point.X, y]) != ChallengeAvailability.Unknown) >= 6;
            if (tileRow && top < 0) top = y;
            if (!tileRow && top >= 0)
            {
                if (y - top >= spacing / 3) rows.Add((top, y));
                top = -1;
            }
        }
        if (top >= 0 && rows.Count == weeks - 1 && rows.Count > 0)
        {
            // The windowed view shades the bottom of the calendar into the margin.
            int height = rows[0].Bottom - rows[0].Top;
            if (top + height <= image.Height) rows.Add((top, top + height));
        }
        return rows;
    }

    private static ChallengeAvailability ReadTile(Rgb color)
    {
        if (color.Red >= 165 && color.Green <= 155 && color.Red > color.Green + 80 && color.Blue < 130)
            return ChallengeAvailability.Pending;
        if (color.Green >= 85 && color.Green > color.Red + 35 && color.Green > color.Blue + 35)
            return ChallengeAvailability.Completed;
        if (color.Red is >= 95 and <= 220 && Math.Abs(color.Red - color.Green) <= 36
            && color.Green > color.Blue + 14 && color.Blue < 149)
            return ChallengeAvailability.Unavailable;
        // A future date is peach, distinct from the amber spacing and the gray padding.
        if (color.Red >= 195 && color.Green is >= 145 and <= 201 && color.Blue is >= 61 and <= 130
            && color.Red - color.Green is >= 55 and <= 105 && color.Green - color.Blue is >= 45 and <= 96)
            return ChallengeAvailability.Unavailable;
        return ChallengeAvailability.Unknown;
    }

    private static ChallengeAvailability ReadDayTile(PixelImage image, int x, int spacing, int top, int bottom)
    {
        Rgb center = image[x, (top + bottom) / 2];
        ChallengeAvailability state = ReadTile(center);
        if (state != ChallengeAvailability.Unknown || center.Red < 225 || center.Green < 225 || center.Blue < 225)
            return state;

        // A selected completed date has a white center with a green frame.
        int edge = Math.Max(2, (bottom - top) / 10);
        int inset = spacing / 7;
        if (x < inset || x + inset >= image.Width) return ChallengeAvailability.Unknown;
        return GreenEdge(top, top + edge) && GreenEdge(bottom - edge, bottom)
            ? ChallengeAvailability.Completed : ChallengeAvailability.Unknown;

        bool GreenEdge(int start, int end)
        {
            for (int y = start; y < end; y++)
            {
                if (ReadTile(image[x - inset, y]) == ChallengeAvailability.Completed
                    && ReadTile(image[x, y]) == ChallengeAvailability.Completed
                    && ReadTile(image[x + inset, y]) == ChallengeAvailability.Completed)
                    return true;
            }
            return false;
        }
    }

    private static bool HasMedal(PixelImage image, Point footerCenter, int headerY, int step)
    {
        int blue = 0, navy = 0, white = 0;
        int height = footerCenter.Y - headerY;
        for (int row = 0; row < 9; row++)
        {
            int y = headerY + height * (200 + row * 68) / 1000;
            for (int column = -4; column <= 4; column++)
            {
                int x = footerCenter.X + column * step * 55 / 1000;
                Rgb color = image[x, y];
                if (color.Red > 225 && color.Green > 225 && color.Blue > 225) white++;
                if (color.Red < 90 && color.Green > 95 && color.Blue > 130 && color.Blue > color.Green + 40) blue++;
                if (color.Red < 25 && color.Green < 60 && color.Blue is > 60 and < 145) navy++;
            }
        }
        return blue >= 24 && navy >= 7 && white >= 8;
    }
}
