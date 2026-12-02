namespace GreenHedges.PhotoImport.Tests;

public class CliTests
{
    private static (int ExitCode, string Output, string Error) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exitCode = Cli.Run(args, output, error);
        return (exitCode, output.ToString(), error.ToString());
    }

    [Fact]
    public void No_command_shows_usage_and_fails()
    {
        var (exitCode, _, error) = Run();

        Assert.Equal(1, exitCode);
        Assert.Contains("Usage: photo-import", error);
    }

    [Theory]
    [InlineData("help")]
    [InlineData("--help")]
    [InlineData("-h")]
    public void Help_shows_usage(string arg)
    {
        var (exitCode, output, _) = Run(arg);

        Assert.Equal(0, exitCode);
        Assert.Contains("Usage: photo-import", output);
    }

    [Fact]
    public void Unknown_command_fails()
    {
        var (exitCode, _, error) = Run("import-everything");

        Assert.Equal(1, exitCode);
        Assert.Contains("Unknown command: import-everything", error);
    }

    [Theory]
    [InlineData("index")]
    [InlineData("pull")]
    [InlineData("shift")]
    [InlineData("rename")]
    [InlineData("pair")]
    public void Planned_commands_say_they_are_not_built_yet(string command)
    {
        var (exitCode, _, error) = Run(command);

        Assert.Equal(2, exitCode);
        Assert.Contains("not built yet", error);
    }
}
