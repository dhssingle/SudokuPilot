using System.Drawing;
using SudokuPilot.Capture;
using SudokuPilot.Recognition;
using Xunit;

namespace SudokuPilot.Tests;

public sealed class RecognitionTests
{
    [Theory]
    [InlineData("classic-windowed.png", "Classic",
        "030007005087450020500906000400021090009030106300649002003892004100365278826074030", 0)]
    [InlineData("classic-maximized.png", "Classic",
        "930007005087450020500906000400021090009030106300649002003892004100365278826074030", 1)]
    [InlineData("ice-initial.png", "IceBreaker",
        "3000820058?0000620?520070896802004?79170402605200?60012?8?50716006738540045621038", 0)]
    [InlineData("ice-after-one-move.png", "IceBreaker",
        "3600820058?0000620?520070896802004?79170402605200?6001208?50716006738540045621038", 1)]
    [InlineData("ice-medium.png", "IceBreaker",
        "8500409603?480710?7920008?0410?867299050710?8608000000000608590009054300?40?39080", 0)]
    [InlineData("irregular-daily.png", "Irregular",
        "608074052700400603006700428820037960500000036040600890070000200097000500063008000", 0)]
    [InlineData("irregular-after-two-rows.png", "Irregular",
        "618974352700400603936700428824537961500000036040600890070000200097000500063008000", 8)]
    [InlineData("irregular-ordinary.png", "Irregular",
        "028530470750318000039602504600000059270004830403057600580460300160009000390040006", 0)]
    public void RecognizesEntireBoardFromTrueGameFrames(string file, string mode, string digits, int entered)
    {
        using var image = new Bitmap(Path.Combine(AppContext.BaseDirectory, "fixtures", file));
        ObservedBoard observed = BoardReader.Read(new PixelImage(image), new BoardGeometry(new Rectangle(Point.Empty, image.Size)),
            GameMode.Unknown, default);

        Assert.Equal(mode, observed.Mode.ToString());
        Assert.NotNull(observed.Regions);
        Assert.Equal(entered, observed.Cells.Count(cell => cell.Reading.State == DigitState.Entered));
        Assert.Equal(digits.Count(character => character == '?'), observed.Cells.Count(cell => cell.HasIce));
        if (mode == "Irregular")
        {
            string regions = file == "irregular-ordinary.png"
                ? "001122222001112233001112233000414333556444337566644447556677777556668778558888888"
                : "001122222001122223401133333400113335400155555466665557446677777466687778448888888";
            Assert.Equal(regions.Select(value => value - '0'), Enumerable.Range(0, 81).Select(index => observed.Regions[index]));
        }
        for (int index = 0; index < observed.Cells.Length; index++)
        {
            int? expected = digits[index] == '?' ? null : digits[index] - '0';
            Assert.Equal(expected, observed.Cells[index].Reading.SolverValue);
        }
    }

    [Fact]
    public void APlainWhiteGridForcedAsClassicDoesNotProduceARegionMap()
    {
        using var image = new Bitmap(360, 360);
        using (var graphics = Graphics.FromImage(image)) graphics.Clear(Color.White);

        var board = new BoardGeometry(new Rectangle(Point.Empty, image.Size));
        ObservedBoard auto = BoardReader.Read(new PixelImage(image), board, GameMode.Unknown, default);
        ObservedBoard manual = BoardReader.Read(new PixelImage(image), board, GameMode.Classic, default);

        Assert.Equal(GameMode.Unknown, auto.Mode);
        Assert.Null(manual.ToPuzzle());
    }

    [Theory]
    [InlineData(4)]
    [InlineData(44)]
    public void MinimumWindowGridLineAloneIsBlankButDoesNotHideNotes(int y)
    {
        using var image = new Bitmap(48, 49);
        var cell = new Rectangle(Point.Empty, image.Size);
        using (var graphics = Graphics.FromImage(image))
        {
            graphics.Clear(Color.White);
            graphics.DrawLine(Pens.DarkBlue, 0, y, 47, y);
        }
        Assert.Equal(DigitState.Blank, DigitReader.Read(new PixelImage(image), cell).State);
        using (var graphics = Graphics.FromImage(image))
            graphics.FillRectangle(Brushes.DarkBlue, 10, 10, 3, 8);
        Assert.Equal(DigitState.Notes, DigitReader.Read(new PixelImage(image), cell).State);
    }

    [Fact]
    public void SmallCandidateGlyphIsRecognizedAsNotes()
    {
        using var image = new Bitmap(72, 72);
        using (var graphics = Graphics.FromImage(image))
        using (var font = new Font("Segoe UI", 14, GraphicsUnit.Pixel))
        {
            graphics.Clear(Color.White);
            graphics.DrawString("3", font, Brushes.Black, 16, 15);
        }

        DigitReading reading = DigitReader.Read(new PixelImage(image), new Rectangle(Point.Empty, image.Size));

        Assert.Equal(DigitState.Notes, reading.State);
        Assert.Null(reading.Digit);
    }

    [Theory]
    [InlineData("irregular-blue-four.png", 4)]
    [InlineData("irregular-blue-nine.png", 9)]
    public void ReadsEnteredBlueDigitBesideAnIrregularRegionBorder(string file, int digit)
    {
        using var image = new Bitmap(Path.Combine(AppContext.BaseDirectory, "fixtures", file));

        DigitReading reading = DigitReader.Read(new PixelImage(image), new Rectangle(Point.Empty, image.Size), coloredBorders: true);

        Assert.Equal(DigitState.Entered, reading.State);
        Assert.Equal(digit, reading.Digit);
    }

    [Theory]
    [InlineData("irregular-grandmaster-blank.png")]
    [InlineData("irregular-corner-shadow.png")]
    public void ReadsBlankCellBesideAnIrregularRegionShadow(string file)
    {
        using var image = new Bitmap(Path.Combine(AppContext.BaseDirectory, "fixtures", file));

        DigitReading reading = DigitReader.Read(new PixelImage(image), new Rectangle(Point.Empty, image.Size), coloredBorders: true);

        Assert.Equal(DigitState.Blank, reading.State);
        Assert.Null(reading.Digit);
    }

    [Theory]
    [InlineData("irregular-grandmaster-blank.png")]
    [InlineData("irregular-corner-shadow.png")]
    public void PreservesCandidateNotesBesideAnIrregularRegionShadow(string file)
    {
        using var image = new Bitmap(Path.Combine(AppContext.BaseDirectory, "fixtures", file));
        using (var graphics = Graphics.FromImage(image))
        using (var font = new Font("Segoe UI", 16, GraphicsUnit.Pixel))
        {
            graphics.DrawString("3", font, Brushes.Black, 25, 23);
        }

        DigitReading reading = DigitReader.Read(new PixelImage(image), new Rectangle(Point.Empty, image.Size), coloredBorders: true);

        Assert.Equal(DigitState.Notes, reading.State);
        Assert.Null(reading.Digit);
    }
}
