using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SudokuPilot.Solver;

namespace SudokuPilot;

internal static class SolveCommand
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static int Run(string[] args, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        if (args is ["--help" or "-h"])
        {
            output.WriteLine("Usage: SudokuPilot solve --input FILE");
            output.WriteLine("FILE contains nine rows of cells (0 = blank, null = unknown) and optional regions.");
            return 0;
        }

        if (args is not ["--input", var path])
        {
            error.WriteLine("Usage: SudokuPilot solve --input FILE");
            return 2;
        }

        try
        {
            using var stream = File.OpenRead(path);
            var input = JsonSerializer.Deserialize<BoardFile>(stream, Json);
            if (input?.Cells is null)
                throw new ArgumentException("The JSON object must include a cells array.");

            RegionMap regions = input.Regions is null
                ? RegionMap.Classic
                : new RegionMap(Flatten(input.Regions, "regions"));
            var board = new SudokuBoard(Flatten(input.Cells, "cells"), regions);
            var timer = Stopwatch.StartNew();
            SolveResult result = SudokuSolver.Solve(board, cancellationToken);
            output.WriteLine(JsonSerializer.Serialize(new
            {
                result.Status,
                result.Reason,
                input.Cells,
                Regions = AsRows(Enumerable.Range(0, SudokuBoard.CellCount).Select(index => regions[index])),
                Solution = result.Solution is null ? null : AsRows(result.Solution),
                result.Suggestions,
                ElapsedMilliseconds = timer.Elapsed.TotalMilliseconds
            }, Json));
            return result.Status switch
            {
                SolveStatus.Invalid => 2,
                SolveStatus.Unsolvable => 1,
                _ => 0
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            error.WriteLine($"Invalid board input: {ex.Message}");
            return 2;
        }
    }

    private static IEnumerable<T> Flatten<T>(T[][] rows, string name)
    {
        if (rows.Length != SudokuBoard.Size || rows.Any(row => row?.Length != SudokuBoard.Size))
            throw new ArgumentException($"The {name} array must have nine rows of nine entries.");

        return rows.SelectMany(row => row);
    }

    private static int[][] AsRows(IEnumerable<int> values) => values.Chunk(SudokuBoard.Size).ToArray();

    private sealed record BoardFile(int?[][]? Cells, int[][]? Regions);
}
