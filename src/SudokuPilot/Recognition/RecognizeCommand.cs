using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text.Json;
using SudokuPilot.Capture;
using SudokuPilot.Solver;

namespace SudokuPilot.Recognition;

internal static class RecognizeCommand
{
    private const string Usage = "Usage: SudokuPilot recognize [--mode auto|classic|irregular|ice-breaker] "
        + "[--input IMAGE] [--board X,Y,WIDTH,HEIGHT] [--corrections FILE] [--output DIRECTORY]" + GameTimeouts.Usage;

    public static int Run(string[] args, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        if (args is ["--help" or "-h"])
        {
            output.WriteLine(Usage);
            return 0;
        }

        try
        {
            var options = new CliOptions(args, ["--mode", "--input", "--board", "--corrections", "--output", GameTimeouts.Option], []);
            GameTimeouts timeouts = GameTimeouts.Parse(options);
            var mode = BoardReader.ParseMode(options.Value("--mode"));
            var manualBoard = CaptureCommand.ParseBounds(options.Value("--board"));
            string? input = options.Value("--input");
            string? folder = options.Value("--output");
            Corrections corrections = ReadCorrections(options.Value("--corrections"));
            using Bitmap image = input is null ? CaptureLive(timeouts.Foreground, cancellationToken) : new Bitmap(input);
            var timer = Stopwatch.StartNew();
            var pixels = new PixelImage(image);
            BoardGeometry? geometry = manualBoard is null ? BoardLocator.Locate(pixels, cancellationToken)
                : CaptureCommand.Locate(image, manualBoard, cancellationToken);
            var hudReader = mode == GameMode.IceBreaker || pixels.Height >= 500 ? GameHudReader.TryCreate() : null;
            if (geometry is null)
            {
                GameEnd end = hudReader?.ReadEnd(pixels, cancellationToken) ?? GameEnd.None;
                var ending = new RecognitionEndReport(end == GameEnd.Complete ? "complete" : "boardNotFound", end);
                output.WriteLine(JsonSerializer.Serialize(ending, CliJsonContext.Wire.RecognitionEndReport));
                return end == GameEnd.Complete ? 0 : 1;
            }

            GameHud? hud = hudReader?.Read(pixels, geometry, cancellationToken);
            GameMode requested = mode != GameMode.Unknown ? mode : hud is { HasTimer: true } ? hud.Mode : GameMode.Unknown;
            ObservedBoard observation = BoardReader.Read(pixels, geometry, requested, cancellationToken, corrections.Regions);
            foreach (var (index, reading) in corrections.Cells)
            {
                if (observation.Cells[index].HasIce)
                    throw new ArgumentException($"A correction cannot replace an occluded ice cell ({index / 9 + 1},{index % 9 + 1}).");
                observation.Cells[index] = new ObservedCell(reading, false);
            }

            bool partial = observation.Cells.Any(cell => cell.Reading.State == DigitState.Unknown && !cell.HasIce);
            string status = observation.Mode == GameMode.Unknown ? "unknownMode"
                : observation.Regions is null ? "invalidRegions" : partial ? "partial" : "recognized";
            string? reason = status switch
            {
                "unknownMode" => "Specify the mode or reread the board from a clear numeric-theme image.",
                "invalidRegions" => "The region boundaries did not produce a valid map for the selected mode.",
                "partial" => "Several cells could not be confirmed. Review or correct the observation before input.",
                _ => null
            };
            if (folder is not null || reason is not null)
            {
                folder = Path.GetFullPath(folder ?? Path.Combine("artifacts", $"recognize-{DateTime.UtcNow:yyyyMMddTHHmmssfffZ}"));
                SaveDiagnostics(image, observation, folder);
            }

            var cells = observation.Cells.Select((cell, index) => new CellObservation(
                index / 9 + 1, index % 9 + 1, cell.Reading.State, cell.Reading.Digit,
                Math.Round(cell.Reading.Confidence, 3), cell.HasIce, cell.IceHits, corrections.Cells.ContainsKey(index)))
                .ToArray();
            var report = new RecognitionReport(status, reason, observation.Mode, hud,
                corrections.Regions is null ? "visual" : "correction", CaptureCommand.Box(geometry.Bounds),
                observation.Cells.Select(cell => cell.Reading.SolverValue).Chunk(9).ToArray(),
                observation.Regions is null ? null
                    : Enumerable.Range(0, 81).Select(index => observation.Regions[index]).Chunk(9).ToArray(),
                cells, folder, timer.Elapsed.TotalMilliseconds);
            output.WriteLine(JsonSerializer.Serialize(report, CliJsonContext.Wire.RecognitionReport));
            return reason is null ? 0 : 1;
        }
        catch (Exception ex) when (ex is ArgumentException or ExternalException or JsonException
            or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            error.WriteLine($"Recognition failed: {ex.Message}");
            return 2;
        }
    }

    private static Bitmap CaptureLive(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var desktop = new WindowsDesktop();
        return desktop.Capture(desktop.WaitForGame(timeout, cancellationToken));
    }

    private static Corrections ReadCorrections(string? path)
    {
        var cells = new Dictionary<int, DigitReading>();
        if (path is null) return new(cells, null);

        using var stream = File.OpenRead(path);
        CorrectionFile file = JsonSerializer.Deserialize(stream, CliJsonContext.Wire.CorrectionFile)
            ?? throw new ArgumentException("The corrections file must contain a JSON object.");
        foreach (CellCorrection item in file.Cells ?? [])
        {
            if (item is null || item.Row is < 1 or > 9 || item.Column is < 1 or > 9
                || !Enum.IsDefined(item.State) || (item.State is DigitState.Given or DigitState.Entered
                    ? item.Digit is null or < 1 or > 9 : item.Digit is not null))
                throw new ArgumentException("Each correction needs row and column 1–9 and a valid state and digit.");

            int index = (item.Row - 1) * 9 + item.Column - 1;
            if (!cells.TryAdd(index, new(item.State, item.Digit, 1)))
                throw new ArgumentException("A cell can only be corrected once.");
        }

        if (file.Regions is null) return new(cells, null);
        if (file.Regions.Length != 9 || file.Regions.Any(row => row?.Length != 9))
            throw new ArgumentException("Corrected regions must have nine rows of nine IDs.");
        return new(cells, new RegionMap(file.Regions.SelectMany(row => row)));
    }

    private static void SaveDiagnostics(Bitmap image, ObservedBoard board, string folder)
    {
        if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
            throw new ArgumentException("Choose a new or empty output directory.");
        Directory.CreateDirectory(folder);
        using var overlay = new Bitmap(image);
        using var graphics = Graphics.FromImage(overlay);
        using var normal = new Pen(Color.MediumSeaGreen);
        using var unknown = new Pen(Color.DarkRed, 2);
        using var font = new Font("Segoe UI", Math.Max(7, board.Geometry.Bounds.Width / 50f), GraphicsUnit.Pixel);
        for (int index = 0; index < board.Cells.Length; index++)
        {
            int row = index / 9;
            int column = index % 9;
            Rectangle cell = board.Geometry.Cell(row, column);
            bool unreadable = board.Cells[index].Reading.State == DigitState.Unknown;
            graphics.DrawRectangle(unreadable ? unknown : normal, cell);
            if (board.Regions is not null)
                graphics.DrawString((board.Regions[index] + 1).ToString(), font, Brushes.Teal, cell.Location);
            if (unreadable)
            {
                using Bitmap crop = image.Clone(cell, PixelFormat.Format24bppRgb);
                crop.Save(Path.Combine(folder, $"unknown-r{row + 1}c{column + 1}.png"), ImageFormat.Png);
            }
        }
        overlay.Save(Path.Combine(folder, "recognition.png"), ImageFormat.Png);
    }

    internal sealed record CellCorrection(int Row, int Column, DigitState State, int? Digit);
    internal sealed record CorrectionFile(CellCorrection[]? Cells, int[][]? Regions);
    internal sealed record RecognitionEndReport(string Status, GameEnd End);
    internal sealed record CellObservation(int Row, int Column, DigitState State, int? Digit, double Confidence,
        bool HasIce, int? IceHits, bool Corrected);
    internal sealed record RecognitionReport(string Status, string? Reason, GameMode Mode, GameHud? Hud,
        string RegionMapSource, CaptureCommand.BoundsReport Board, int?[][] Cells, int[][]? Regions,
        CellObservation[] Observations, string? OutputDirectory, double ElapsedMilliseconds);

    private sealed record Corrections(Dictionary<int, DigitReading> Cells, RegionMap? Regions);
}
