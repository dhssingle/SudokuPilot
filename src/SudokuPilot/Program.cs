using Microsoft.Extensions.Logging;
using SudokuPilot.Capture;
using SudokuPilot.Gameplay;
using SudokuPilot.Recognition;

namespace SudokuPilot;

internal static class Program
{
    public static int Main(string[] args)
    {
        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += cancel;
        try
        {
            using ILoggerFactory? logging = args is ["run" or "play" or "daily", ..]
                ? LoggerFactory.Create(builder => builder
                    .AddSimpleConsole(options => options.SingleLine = true)
                    .AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace))
                : null;
            return Run(args, Console.Out, Console.Error, cancellation.Token, logging?.CreateLogger("SudokuPilot.Run"));
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            Console.Error.WriteLine("Canceled.");
            return 130;
        }
        finally
        {
            Console.CancelKeyPress -= cancel;
        }
    }

    internal static int Run(
        string[] args, TextWriter output, TextWriter error, CancellationToken cancellationToken = default, ILogger? logger = null)
    {
        if (args.Length == 0 || args is ["help" or "--help" or "-h"])
        {
            output.WriteLine("SudokuPilot — Microsoft Sudoku command-line tool");
            output.WriteLine("Usage: SudokuPilot --help | capture [OPTIONS] | recognize [OPTIONS] | solve --input FILE | run [OPTIONS] | play [OPTIONS] | daily [OPTIONS]");
            return 0;
        }

        if (args[0] == "solve")
            return SolveCommand.Run(args[1..], output, error, cancellationToken);

        if (args[0] == "capture")
            return CaptureCommand.Run(args[1..], output, error, cancellationToken);

        if (args[0] == "recognize")
            return RecognizeCommand.Run(args[1..], output, error, cancellationToken);

        if (args[0] == "run")
            return RunCommand.Run(args[1..], output, error, cancellationToken, logger);

        if (args[0] == "play")
            return PlayCommand.Run(args[1..], output, error, cancellationToken, logger);

        if (args[0] == "daily")
            return DailyCommand.Run(args[1..], output, error, cancellationToken, logger);

        error.WriteLine($"Unknown command '{args[0]}'. Use --help for usage.");
        return 2;
    }
}
