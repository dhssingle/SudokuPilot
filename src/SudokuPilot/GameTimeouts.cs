using System.Globalization;

namespace SudokuPilot;

internal sealed record GameTimeouts(
    TimeSpan Foreground, TimeSpan BoardReady, TimeSpan Navigation, TimeSpan Readback, TimeSpan Result)
{
    public const string Option = "--timeout-seconds";
    public const string Usage = " [" + Option + " N]";

    public static GameTimeouts Default { get; } = new(
        Foreground: TimeSpan.FromSeconds(20),
        BoardReady: TimeSpan.FromSeconds(10),
        Navigation: TimeSpan.FromSeconds(45),
        Readback: TimeSpan.FromSeconds(12),
        Result: TimeSpan.FromSeconds(15));

    public static GameTimeouts Parse(CliOptions options)
    {
        if (options.Value(Option) is not { } value) return Default;
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds)
            || seconds is < 1 or > 300)
            throw new ArgumentException($"{Option} must be an integer between 1 and 300.");

        TimeSpan timeout = TimeSpan.FromSeconds(seconds);
        return new(timeout, timeout, timeout, timeout, timeout);
    }
}
