using System.Drawing;
using SudokuPilot.Capture;

namespace SudokuPilot.Recognition;

internal sealed class GameScreen(PixelImage image, TextWord[][] lines, GameTextReader? reader = null,
    CancellationToken cancellationToken = default)
{
    private string[]? enhancedDateLabels;

    public static readonly IReadOnlyList<string> Difficulties = Array.AsReadOnly(
        new[] { "Easy", "Medium", "Hard", "Expert", "Master", "Grandmaster" });

    public PixelImage Image { get; } = image;
    public Rectangle Bounds => new(0, 0, Image.Width, Image.Height);
    internal IReadOnlyList<TextWord[]> TextLines => lines;

    public string? BlockingPrompt => new[] { "Save Conflict", "Leave Challenge", "Keep Playing", "Resume Game" }
        .FirstOrDefault(label => Locate(label, Area(0.15, 0.1, 0.85, 0.7)) is not null);

    public GameEnd End => GameHudReader.ParseEnd(string.Join(' ', lines
        .SelectMany(line => line).Where(word => ResultArea.Contains(Center(word.Bounds))).Select(word => word.Text)));

    private Rectangle ResultArea => Area(0.08, 0.12, 0.92, 0.86);

    public static GameScreen Read(GameTextReader reader, PixelImage image, CancellationToken token)
        => new(image, reader.ReadWords(image, new Rectangle(0, 0, image.Width, image.Height), token), reader, token);

    internal IReadOnlyList<string> ReadEnhancedDateLabels(Rectangle calendarTab)
    {
        // The date is on the amber tab to the left of Calendar. Exclude its medal icon.
        Rectangle area = Rectangle.FromLTRB(calendarTab.Left - calendarTab.Width * 13 / 4,
            calendarTab.Top - calendarTab.Height, calendarTab.Left - calendarTab.Width / 2,
            calendarTab.Bottom + 3);
        return enhancedDateLabels ??= reader is not null && Bounds.Contains(area) && area.Width >= 30 && area.Height >= 15
            ? reader.ReadDateLabels(Image, area, cancellationToken).ToArray()
            : [];
    }

    public Rectangle? MainMenuTarget(string label)
    {
        if (BlockingPrompt is not null || !HasGameHeader()) return null;

        Rectangle area = Area(0.02, 0.2, 0.98, 0.75);
        Rectangle? classic = Locate("Classic", area);
        Rectangle? irregular = Locate("Irregular", area);
        Rectangle? daily = Locate("Daily Challenges", area);
        if (classic is not { } left || irregular is not { } middle || daily is not { } right
            || left.X >= middle.X || middle.X >= right.X
            || Math.Abs(Center(left).Y - Center(middle).Y) > left.Height
            || Math.Abs(Center(middle).Y - Center(right).Y) > middle.Height)
            return null;

        return label switch { "Classic" => left, "Irregular" => middle, "Daily Challenges" => right, _ => null };
    }

    public Rectangle? DifficultyTarget(GameMode mode, string difficulty)
    {
        if (BlockingPrompt is not null || mode is not (GameMode.Classic or GameMode.Irregular)) return null;
        Rectangle area = Area(0.2, 0.18, 0.8, 0.98);
        Rectangle?[] options = Difficulties.Select(name => Locate(name, area)).ToArray();
        if (options.Any(option => option is null)) return null;

        Rectangle easy = options[0]!.Value;
        var titleArea = Rectangle.FromLTRB(area.Left, area.Top, area.Right, easy.Top);
        if (Locate(mode.ToString(), titleArea) is null) return null;

        for (int index = 1; index < options.Length; index++)
        {
            Rectangle previous = options[index - 1]!.Value;
            Rectangle current = options[index]!.Value;
            if (current.Y <= previous.Bottom || Math.Abs(current.X - easy.X) > easy.Height) return null;
        }

        for (int index = 0; index < Difficulties.Count; index++)
        {
            if (!difficulty.Equals(Difficulties[index], StringComparison.OrdinalIgnoreCase)) continue;
            Rectangle button = options[index]!.Value;
            Rgb background = Image[button.Right + button.Height / 2, Center(button).Y];
            bool enabled = mode == GameMode.Classic
                ? background.Blue > background.Green + 20 && background.Blue > background.Red + 45
                : background.Blue > background.Green + 45 && background.Blue > background.Red + 25;
            return enabled ? button : null;
        }

        return null;
    }

    public bool HasBoardTitle(GameMode mode, string difficulty, bool challenge)
    {
        if (BlockingPrompt is not null) return false;
        string label = mode == GameMode.IceBreaker ? "Ice Breaker" : mode.ToString();
        Rectangle area = Area(0.02, 0, 0.72, 0.13);
        Rectangle? exact = Locate($"{label} {difficulty}", area);
        bool overlappingTimer = exact is null && !challenge && mode == GameMode.Irregular
            && difficulty.Equals("Grandmaster", StringComparison.OrdinalIgnoreCase);
        if ((exact ?? (overlappingTimer ? OverlappingIrregularTitle(area) : null)) is not { } title) return false;
        // On narrow windows the timer text can start immediately after Grandmaster.
        int matches = 0;
        for (int i = 1; i <= 5; i++)
        {
            int x = title.Right + title.Height * i / 5;
            if (x >= Image.Width) return false;
            Rgb background = Image[x, Center(title).Y];
            bool orange = background.Red > 200 && background.Green < 120 && background.Blue < 60;
            bool ordinary = background.Blue > background.Green + 40;
            bool purple = ordinary && background.Red > background.Green + 30;
            if (challenge ? orange : overlappingTimer ? purple : ordinary) matches++;
        }
        return matches >= 3;
    }

    private Rectangle? OverlappingIrregularTitle(Rectangle area)
    {
        foreach (TextWord[] line in lines)
        {
            TextWord[] header = line.Where(word => area.Contains(Center(word.Bounds))).ToArray();
            if (header.Length > 0 && GameHudReader.HasOverlappingIrregularTitle(string.Join(' ', header.Select(word => word.Text))))
                return header.Select(word => word.Bounds).Aggregate(Rectangle.Union);
        }
        return null;
    }

    public Rectangle? VictoryAnimation()
    {
        if (BlockingPrompt is not null || Matches("Done", Bounds).Any()
            || Matches("Play Again", Bounds).Any() || Matches("Challenge Complete", Bounds).Any())
            return null;
        if (Locate("Congratulations", ResultArea) is not { } banner
            || (Locate("Puzzle Complete", ResultArea) is null && Locate("LEVEL", ResultArea) is null))
            return null;
        return banner;
    }

    public Rectangle? PlayAgain()
    {
        if (Done(GameEnd.Complete, false) is not { } done
            || Locate("Play Again", ResultArea) is not { } replay
            || replay.Left <= done.Right || Math.Abs(Center(replay).Y - Center(done).Y) > done.Height)
            return null;
        return replay;
    }

    public Rectangle? Done(GameEnd expected, bool challenge)
    {
        if (End != expected || BlockingPrompt is not null) return null;
        if (challenge && Locate("Challenge Complete", ResultArea) is null && expected == GameEnd.Complete) return null;
        if (!challenge && (Locate("Congratulations", ResultArea) is null || Locate("Play Again", ResultArea) is null))
            return null;
        return Locate("Done", ResultArea);
    }

    public bool HasGameHeader() => Matches("Microsoft Sudoku", Area(0, 0, 0.55, 0.12))
        .Any(box => box.Width >= Image.Width / 8);

    public Rectangle Area(double left, double top, double right, double bottom)
        => Rectangle.FromLTRB((int)(Image.Width * left), (int)(Image.Height * top),
            (int)(Image.Width * right), (int)(Image.Height * bottom));

    public Rectangle? Locate(string label, Rectangle area)
    {
        using var matches = Matches(label, area).GetEnumerator();
        if (!matches.MoveNext()) return null;
        Rectangle first = matches.Current;
        return matches.MoveNext() ? null : first;
    }

    public IEnumerable<Rectangle> Matches(string label, Rectangle area)
    {
        string[] wanted = label.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (TextWord[] line in lines)
        {
            for (int start = 0; start + wanted.Length <= line.Length; start++)
            {
                Rectangle box = line[start].Bounds;
                bool match = true;
                for (int offset = 0; offset < wanted.Length; offset++)
                {
                    TextWord word = line[start + offset];
                    if (!area.Contains(Center(word.Bounds))
                        || !word.Text.Trim('!', '?', ':', '.', ',').Equals(wanted[offset], StringComparison.OrdinalIgnoreCase))
                    {
                        match = false;
                        break;
                    }
                    box = Rectangle.Union(box, word.Bounds);
                }
                if (match) yield return box;
            }
        }
    }

    public static Point Center(Rectangle box) => new(box.X + box.Width / 2, box.Y + box.Height / 2);
}
