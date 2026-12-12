using System.Drawing;
using System.Text.Json;
using Xunit;

namespace SudokuPilot.Tests;

public sealed class CommandLineTests
{
    [Fact]
    public void HelpDisplaysUsage()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Assert.Equal(0, Program.Run(["--help"], output, error));
        Assert.Contains("Usage: SudokuPilot", output.ToString());
        Assert.Empty(error.ToString());
    }

    [Fact]
    public void UnknownCommandReportsUsageError()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Assert.Equal(2, Program.Run(["invalid"], output, error));
        Assert.Contains("Unknown command 'invalid'", error.ToString());
        Assert.Empty(output.ToString());
    }

    [Theory]
    [InlineData("capture", "0")]
    [InlineData("recognize", "301")]
    [InlineData("run", "-1")]
    [InlineData("play", "1.5")]
    [InlineData("daily", "invalid")]
    public void LiveCommandsRejectInvalidTimeouts(string command, string value)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Assert.Equal(2, Program.Run([command, "--timeout-seconds", value], output, error));
        Assert.Contains("--timeout-seconds must be an integer between 1 and 300.", error.ToString());
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("60", 60)]
    [InlineData("300", 300)]
    public void TimeoutOverrideAppliesToEachStage(string value, int seconds)
    {
        var options = new CliOptions(["--timeout-seconds", value], ["--timeout-seconds"], []);
        var duration = TimeSpan.FromSeconds(seconds);

        Assert.Equal(new GameTimeouts(duration, duration, duration, duration, duration), GameTimeouts.Parse(options));
    }

    [Fact]
    public void RecognizeReadsCorrectionsAndReportsBlankWithoutJsonReflection()
    {
        Assert.False(JsonSerializer.IsReflectionEnabledByDefault);
        string fixture = Path.Combine(AppContext.BaseDirectory, "fixtures", "classic-windowed.png");
        string corrections = Path.GetTempFileName();
        try
        {
            File.WriteAllText(corrections, """{"Cells":[{"row":1,"column":1,"state":"blank","digit":null}]}""");
            using var image = new Bitmap(fixture);
            using var output = new StringWriter();
            using var error = new StringWriter();

            int exit = Program.Run(["recognize", "--mode", "classic", "--input", fixture, "--corrections", corrections,
                "--board", $"0,0,{image.Width},{image.Height}"], output, error);

            Assert.Equal(0, exit);
            Assert.Empty(error.ToString());
            using var document = JsonDocument.Parse(output.ToString());
            JsonElement result = document.RootElement;
            Assert.Equal("recognized", result.GetProperty("status").GetString());
            Assert.Equal("classic", result.GetProperty("mode").GetString());
            Assert.Equal(0, result.GetProperty("cells")[0][0].GetInt32());
            JsonElement observation = result.GetProperty("observations")[0];
            Assert.Equal("blank", observation.GetProperty("state").GetString());
            Assert.Equal(JsonValueKind.Null, observation.GetProperty("digit").ValueKind);
            Assert.True(observation.GetProperty("corrected").GetBoolean());
        }
        finally
        {
            File.Delete(corrections);
        }
    }
}
