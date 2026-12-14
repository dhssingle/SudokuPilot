using SudokuPilot.Recognition;

namespace SudokuPilot.Gameplay;

internal sealed record PlaySpeed(int SelectMs, int SettleMs, int FirstReadMs, int PollMs, int StableMs)
{
    public const string Usage = " [--speed safe|balanced|fast]";
    public static readonly PlaySpeed Safe = new(135, 60, 300, 160, 650);
    public static readonly PlaySpeed Balanced = new(100, 45, 220, 100, 480);
    public static readonly PlaySpeed Fast = new(65, 35, 120, 65, 285);

    public static PlaySpeed Parse(string? name) => name?.ToLowerInvariant() switch
    {
        null or "safe" => Safe,
        "balanced" => Balanced,
        "fast" => Fast,
        _ => throw new ArgumentException("--speed must be safe, balanced or fast.")
    };

    public PlaySpeed ForBoard(GameHud hud) =>
        hud.Mode == GameMode.IceBreaker || hud.Challenge is not null || hud.Ice is not null ? Safe : this;

    public int InitialDelay(GameMode mode, int? interval)
    {
        int minimum = this == Safe ? 280 : 100;
        if (mode == GameMode.IceBreaker) minimum = 700;
        return Math.Max(interval ?? FirstReadMs, minimum);
    }

    public int NextReadDelay(long elapsedMs, int stableReads)
    {
        if (this == Safe || stableReads == 0) return PollMs;
        // Wait for the stability window on a match, poll sooner after an animation or mismatch.
        return Math.Max(PollMs, StableMs - (int)elapsedMs);
    }
}
