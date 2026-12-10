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
}
