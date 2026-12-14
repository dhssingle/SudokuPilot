using System.Drawing;
using System.Text.RegularExpressions;
using SudokuPilot.Capture;

namespace SudokuPilot.Recognition;

internal enum GameEnd { None, Complete, Failed, Interrupted }

internal sealed record IceProgress(int Cleared, int Goal, int MovesRemaining);

internal enum ChallengeUnit { Rows, Columns, Regions, Cells }

internal sealed record ChallengeProgress(int Completed, int Goal, ChallengeUnit Unit, int? Mistakes);

internal sealed record GameHud(GameMode Mode, bool HasTimer, IceProgress? Ice, ChallengeProgress? Challenge = null,
    bool HasActiveTitle = false)
{
    internal string? Difficulty { get; init; }
}

internal sealed partial class GameHudReader(GameTextReader text)
{
    public static GameHudReader? TryCreate()
    {
        try { return new GameHudReader(new GameTextReader()); }
        catch (InvalidOperationException) { return null; }
    }

    public GameHud Read(PixelImage image, BoardGeometry board, CancellationToken cancellationToken)
    {
        if (board.Bounds.Top < 45) return new(GameMode.Unknown, false, null);

        var strip = new Rectangle(0, 0, image.Width, Math.Min(board.Bounds.Top, image.Height / 3));
        return Parse(text.Read(image, strip, cancellationToken));
    }

    public GameEnd ReadEnd(PixelImage image, CancellationToken cancellationToken)
    {
        var area = Rectangle.FromLTRB(image.Width / 10, image.Height / 9, image.Width * 9 / 10, image.Height * 3 / 4);
        return ParseEnd(text.Read(image, area, cancellationToken));
    }

    internal static GameHud Parse(string text)
    {
        GameMode mode = IceLabel().IsMatch(text) ? GameMode.IceBreaker
            : IrregularLabel().IsMatch(text) ? GameMode.Irregular
            : ClassicLabel().IsMatch(text) ? GameMode.Classic : GameMode.Unknown;
        IceProgress? ice = null;
        Match cleared = IceCount().Match(text);
        Match moves = IceMoves().Match(text);
        if (mode == GameMode.IceBreaker && cleared.Success && moves.Success
            && int.TryParse(cleared.Groups[1].Value, out int count)
            && int.TryParse(cleared.Groups[2].Value, out int goal)
            && int.TryParse(moves.Groups[1].Value, out int remaining)
            && goal is > 0 and <= 81 && count <= goal && remaining <= 81)
            ice = new(count, goal, remaining);

        ChallengeProgress? challenge = null;
        Match goalMatch = ChallengeCount().Match(text);
        if (mode is GameMode.Classic or GameMode.Irregular && goalMatch.Success
            && int.TryParse(goalMatch.Groups[1].Value, out int completed)
            && int.TryParse(goalMatch.Groups[2].Value, out int target)
            && target is > 0 and <= 81 && completed <= target)
        {
            var unit = goalMatch.Groups[3].Value.ToLowerInvariant() switch
            {
                "row" => ChallengeUnit.Rows,
                "column" => ChallengeUnit.Columns,
                "cell" => ChallengeUnit.Cells,
                _ => ChallengeUnit.Regions
            };
            Match mistakes = Mistakes().Match(text);
            challenge = new(completed, target, unit,
                mistakes.Success && int.TryParse(mistakes.Groups[1].Value, out int errors) ? errors : null);
        }

        Match title = ActiveTitle().Match(text);
        bool overlappingTimer = !title.Success && mode == GameMode.Irregular && challenge is null
            && HasOverlappingIrregularTitle(text);
        return new(mode, Timer().IsMatch(text) || overlappingTimer, ice, challenge, title.Success || overlappingTimer)
        {
            Difficulty = title.Success ? title.Groups[1].Value : overlappingTimer ? "Grandmaster" : null
        };
    }

    internal static bool HasOverlappingIrregularTitle(string text) => OverlappingIrregularTitle().IsMatch(text);

    internal static GameEnd ParseEnd(string text)
    {
        if (Complete().IsMatch(text) || (Congratulations().IsMatch(text) && OrdinaryResultStats().IsMatch(text)))
            return GameEnd.Complete;
        if (Failed().IsMatch(text)) return GameEnd.Failed;
        if (Interrupted().IsMatch(text)) return GameEnd.Interrupted;
        return GameEnd.None;
    }

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(@"\bIce\s*Breaker\b", Options)]
    private static partial Regex IceLabel();

    [GeneratedRegex(@"\bIrregular\b", Options)]
    private static partial Regex IrregularLabel();

    [GeneratedRegex(@"\bClassic\b", Options)]
    private static partial Regex ClassicLabel();

    [GeneratedRegex(@"\bTime\s*[:.]?\s*\d{1,3}\s*[:.]\s*\d{2}\b", Options)]
    private static partial Regex Timer();

    [GeneratedRegex(@"\b(?:Classic|Irregular|Ice\s*Breaker)\s+(Easy|Medium|Hard|Expert|Master|Grandmaster)\b", Options)]
    private static partial Regex ActiveTitle();

    // At some window sizes the Time label overlaps the end of Grandmaster in the ordinary HUD.
    [GeneratedRegex(@"\bIrregular\s+Grandmast(?:[eé]r?)?\s*T?ime\s*[:.]?\s*\d{1,3}\s*[:.]\s*[0-5]\d\b", Options)]
    private static partial Regex OverlappingIrregularTitle();

    [GeneratedRegex(@"\b(\d{1,2})\s*/\s*(\d{1,2})\s+Cleared\b", Options)]
    private static partial Regex IceCount();

    [GeneratedRegex(@"\b(\d{1,2})\s+Moves?\b", Options)]
    private static partial Regex IceMoves();

    [GeneratedRegex(@"\b(\d{1,2})\s*/\s*(\d{1,2})\s+(row|column|house|region|block|cell)s?\b", Options)]
    private static partial Regex ChallengeCount();

    [GeneratedRegex(@"\bMistakes?\s*[:.]?\s*(\d{1,2})\s*/\s*\d{1,2}\b", Options)]
    private static partial Regex Mistakes();

    [GeneratedRegex(@"\b(?:Challenge|Puzzle)\s+Complete\b", Options)]
    private static partial Regex Complete();

    [GeneratedRegex(@"\bCongratulations\b", Options)]
    private static partial Regex Congratulations();

    [GeneratedRegex(@"\b(?:Best\s+Time|Hints\s+Used)\b", Options)]
    private static partial Regex OrdinaryResultStats();

    [GeneratedRegex(@"\b(?:Challenge\s+Failed|Out\s+of\s+Moves|Too\s+Many\s+Mistakes)\b", Options)]
    private static partial Regex Failed();

    [GeneratedRegex(@"\b(?:Leave\s+Challenge|Paused|Keep\s+Playing|Resume\s+Game)\b", Options)]
    private static partial Regex Interrupted();
}
