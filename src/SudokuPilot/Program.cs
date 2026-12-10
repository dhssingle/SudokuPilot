namespace SudokuPilot;

internal static class Program
{
    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    internal static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length == 0 || args is ["help" or "--help" or "-h"])
        {
            output.WriteLine("SudokuPilot — Microsoft Sudoku command-line tool");
            output.WriteLine("Usage: SudokuPilot [--help]");
            return 0;
        }

        error.WriteLine($"Unknown command '{args[0]}'. Use --help for usage.");
        return 2;
    }
}
