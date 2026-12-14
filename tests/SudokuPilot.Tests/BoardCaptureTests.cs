using System.Drawing;
using SudokuPilot.Capture;
using Xunit;

namespace SudokuPilot.Tests;

public sealed class BoardCaptureTests
{
    [Theory]
    [InlineData(51, 53, 342)]
    [InlineData(137, 94, 504)]
    [InlineData(220, 140, 945)]
    public void LocatesGridAndPartitionsAllEightyOneCells(int left, int top, int side)
    {
        using var image = new Bitmap(left + side + 180, top + side + 110);
        using (var graphics = Graphics.FromImage(image))
        {
            graphics.Clear(Color.White);
            graphics.FillRectangle(Brushes.Blue, 0, 6, image.Width, 25);
            graphics.FillRectangle(Brushes.DarkBlue, left + side + 30, top + 60, 91, 100);
            using var fine = new Pen(Color.LightGray);
            using var thick = new Pen(Color.DarkBlue, side >= 900 ? 9 : 4);
            for (int line = 0; line <= 9; line++)
            {
                int offset = line * side / 9;
                Pen pen = line % 3 == 0 ? thick : fine;
                graphics.DrawLine(pen, left + offset, top, left + offset, top + side);
                graphics.DrawLine(pen, left, top + offset, left + side, top + offset);
            }
        }

        var pixels = new PixelImage(image);
        BoardGeometry result = Assert.IsType<BoardGeometry>(BoardLocator.Locate(pixels));
        Assert.True(BoardLocator.MatchesGrid(pixels, result.Bounds));
        var shifted = result.Bounds;
        shifted.Offset(side / 18, 0);
        Assert.False(BoardLocator.MatchesGrid(pixels, shifted));

        Assert.InRange(result.Bounds.Left, left - 5, left + 5);
        Assert.InRange(result.Bounds.Top, top - 5, top + 5);
        Assert.InRange(result.Bounds.Right, left + side - 5, left + side + 5);
        Assert.InRange(result.Bounds.Bottom, top + side - 5, top + side + 5);
        Assert.Equal(result.Bounds.Left, result.Cell(0, 0).Left);
        Assert.Equal(result.Bounds.Right, result.Cell(8, 8).Right);
        Assert.Equal(result.Cell(4, 4).Right, result.Cell(4, 5).Left);
        Assert.Equal(result.Cell(4, 4).Bottom, result.Cell(5, 4).Top);
    }

    [Fact]
    public void RejectsMissingGridAndOutOfImageManualRegion()
    {
        using var image = new Bitmap(450, 360);
        using (var graphics = Graphics.FromImage(image)) graphics.Clear(Color.White);

        Assert.Null(CaptureCommand.Locate(image, null, default));
        Assert.Throws<ArgumentException>(() => CaptureCommand.Locate(image, new Rectangle(80, 90, 300, 300), default));
        Assert.Equal(new Rectangle(30, 20, 300, 300), CaptureCommand.Locate(image, new Rectangle(30, 20, 300, 300), default)!.Bounds);
    }

    [Fact]
    public void ReadsPhysicalPixelsRegardlessOfImageDpiMetadata()
    {
        using var image = new Bitmap(200, 200);
        image.SetResolution(120, 120);
        image.SetPixel(185, 180, Color.Blue);

        var pixels = new PixelImage(image);

        Assert.Equal(new Rgb(0, 0, 255), pixels[185, 180]);
    }
}
