using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace SudokuPilot.Capture;

internal static class CaptureCommand
{
    private const string Usage = "Usage: SudokuPilot capture [--input IMAGE] [--board X,Y,WIDTH,HEIGHT] [--output DIRECTORY]"
        + GameTimeouts.Usage;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static int Run(string[] args, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        if (args is ["--help" or "-h"])
        {
            output.WriteLine(Usage);
            output.WriteLine($"For live capture, switch to Microsoft Sudoku within {GameTimeouts.Default.Foreground.TotalSeconds:0} seconds by default.");
            return 0;
        }

        try
        {
            var options = new CliOptions(args, ["--input", "--board", "--output", GameTimeouts.Option], []);
            GameTimeouts timeouts = GameTimeouts.Parse(options);
            string? input = options.Value("--input");
            Rectangle? manualBounds = ParseBounds(options.Value("--board"));
            string folder = Path.GetFullPath(options.Value("--output") ??
                Path.Combine("artifacts", $"capture-{DateTime.UtcNow:yyyyMMddTHHmmssfffZ}"));
            if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
                throw new ArgumentException("Choose a new or empty output directory.");

            WindowPosition? position = null;
            WindowsDesktop? desktop = null;
            if (input is null)
            {
                desktop = new WindowsDesktop();
                position = desktop.WaitForGame(timeouts.Foreground, cancellationToken);
            }

            var timer = Stopwatch.StartNew();
            using Bitmap image = input is null ? desktop!.Capture(position!) : new Bitmap(input);
            var board = Locate(image, manualBounds, cancellationToken);
            Directory.CreateDirectory(folder);
            image.Save(Path.Combine(folder, "frame.png"), ImageFormat.Png);
            if (board is not null) SaveBoardArtifacts(image, board, folder, cancellationToken);

            string report = JsonSerializer.Serialize(new
            {
                Status = board is null ? "boardNotFound" : "captured",
                Source = input is null ? "game" : "image",
                OutputDirectory = folder,
                Image = new { image.Width, image.Height },
                Window = position is null ? null : new { Client = Box(position.Client), position.Dpi },
                Board = board is null ? null : Box(board.Bounds),
                Cells = board is null ? null : DescribeCells(board, position).ToArray(),
                ElapsedMilliseconds = timer.Elapsed.TotalMilliseconds
            }, Json);
            File.WriteAllText(Path.Combine(folder, "capture.json"), report + Environment.NewLine);
            output.WriteLine(report);
            if (board is not null) return 0;

            error.WriteLine("No complete 9×9 grid was identified. Review frame.png or use --board.");
            return 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
            or InvalidOperationException or Win32Exception or ExternalException)
        {
            error.WriteLine($"Capture failed: {ex.Message}");
            return 2;
        }
    }

    internal static Rectangle? ParseBounds(string? value)
    {
        if (value is null) return null;
        if (value.Split(',') is [var x, var y, var width, var height]
            && int.TryParse(x, NumberStyles.Integer, CultureInfo.InvariantCulture, out int left)
            && int.TryParse(y, NumberStyles.Integer, CultureInfo.InvariantCulture, out int top)
            && int.TryParse(width, NumberStyles.Integer, CultureInfo.InvariantCulture, out int w)
            && int.TryParse(height, NumberStyles.Integer, CultureInfo.InvariantCulture, out int h))
            return new Rectangle(left, top, w, h);

        throw new ArgumentException("Provide --board as X,Y,WIDTH,HEIGHT, in image pixels.");
    }

    internal static BoardGeometry? Locate(Bitmap image, Rectangle? manualBounds, CancellationToken cancellationToken)
    {
        if (manualBounds is null) return BoardLocator.Locate(new PixelImage(image), cancellationToken);
        if (!BoardGeometry.IsValid(manualBounds.Value, image.Size))
            throw new ArgumentException("The manual board must be nearly square and fully inside the image.");
        return new BoardGeometry(manualBounds.Value);
    }

    private static void SaveBoardArtifacts(Bitmap image, BoardGeometry board, string folder, CancellationToken cancellationToken)
    {
        using (Bitmap cropped = image.Clone(board.Bounds, PixelFormat.Format24bppRgb))
            cropped.Save(Path.Combine(folder, "board.png"), ImageFormat.Png);

        string cells = Directory.CreateDirectory(Path.Combine(folder, "cells")).FullName;
        using var overlay = new Bitmap(image);
        using (var graphics = Graphics.FromImage(overlay))
        using (var pen = new Pen(Color.OrangeRed, 1))
        {
            for (int row = 0; row < 9; row++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                for (int column = 0; column < 9; column++)
                {
                    Rectangle rect = board.Cell(row, column);
                    using Bitmap cropped = image.Clone(rect, PixelFormat.Format24bppRgb);
                    cropped.Save(Path.Combine(cells, $"r{row + 1}c{column + 1}.png"), ImageFormat.Png);
                    graphics.DrawRectangle(pen, rect);
                }
            }
        }
        overlay.Save(Path.Combine(folder, "overlay.png"), ImageFormat.Png);
    }

    private static IEnumerable<object> DescribeCells(BoardGeometry board, WindowPosition? position)
    {
        for (int row = 0; row < 9; row++)
        for (int column = 0; column < 9; column++)
        {
            Point center = board.Center(row, column);
            yield return new
            {
                Row = row + 1,
                Column = column + 1,
                Bounds = Box(board.Cell(row, column)),
                ScreenCenter = position is null ? null : new
                {
                    X = center.X + position.Client.X,
                    Y = center.Y + position.Client.Y
                }
            };
        }
    }

    internal static object Box(Rectangle bounds) => new { bounds.X, bounds.Y, bounds.Width, bounds.Height };
}
