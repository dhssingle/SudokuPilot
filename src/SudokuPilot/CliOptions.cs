namespace SudokuPilot;

internal sealed class CliOptions(string[] args, string[] allowedValues, string[] allowedFlags)
{
    private readonly Dictionary<string, string?> values = Parse(args, allowedValues, allowedFlags);

    public string? Value(string name) => values.GetValueOrDefault(name);
    public bool Has(string name) => values.ContainsKey(name);

    private static Dictionary<string, string?> Parse(string[] args, string[] allowedValues, string[] allowedFlags)
    {
        var result = new Dictionary<string, string?>(StringComparer.Ordinal);
        for (int index = 0; index < args.Length; index++)
        {
            string option = args[index];
            string? value = null;
            if (allowedValues.Contains(option))
            {
                if (++index == args.Length || args[index].StartsWith("--", StringComparison.Ordinal))
                    throw new ArgumentException($"Missing value for {option}.");
                value = args[index];
            }
            else if (!allowedFlags.Contains(option))
            {
                throw new ArgumentException($"Unknown option '{option}'.");
            }

            if (!result.TryAdd(option, value))
                throw new ArgumentException($"Duplicate option '{option}'.");
        }
        return result;
    }
}
