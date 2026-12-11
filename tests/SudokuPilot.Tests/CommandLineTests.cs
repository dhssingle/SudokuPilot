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
}
