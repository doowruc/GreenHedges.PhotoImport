using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Tests;

public sealed class CliTests : IDisposable
{
    private readonly TestFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private (int ExitCode, string Output, string Error) Run(string? configPath, params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exitCode = Cli.Run(args, output, error, configPath ?? Path.Combine(_folder.Path, "missing.env"),
            new ExifTool("exiftool"));
        return (exitCode, output.ToString(), error.ToString());
    }

    private string Config(string library) => _folder.File("config.env", System.Text.Encoding.UTF8.GetBytes(
        $"LIBRARY={library}\nINDEX={Path.Combine(_folder.Path, "index.db")}\n"));

    [Fact]
    public void No_command_shows_usage_and_fails()
    {
        var (exitCode, _, error) = Run(null);

        Assert.Equal(1, exitCode);
        Assert.Contains("Usage: photo-import", error);
    }

    [Theory]
    [InlineData("help")]
    [InlineData("--help")]
    [InlineData("-h")]
    public void Help_shows_usage(string arg)
    {
        var (exitCode, output, _) = Run(null, arg);

        Assert.Equal(0, exitCode);
        Assert.Contains("Usage: photo-import", output);
    }

    [Theory]
    [InlineData("import-everything")]
    [InlineData("index", "extra")]
    [InlineData("check")]
    [InlineData("check", "a", "--everything")]
    [InlineData("pull")]
    [InlineData("pull", "a", "b")]
    public void Unknown_commands_and_wrong_arguments_fail(params string[] args)
    {
        Assert.Equal(1, Run(null, args).ExitCode);
    }

    [Theory]
    [InlineData("shift")]
    [InlineData("rename")]
    [InlineData("pair")]
    public void Planned_commands_say_they_are_not_built_yet(string command)
    {
        var (exitCode, _, error) = Run(null, command);

        Assert.Equal(2, exitCode);
        Assert.Contains("not built yet", error);
    }

    [Fact]
    public void Missing_settings_are_reported()
    {
        var (exitCode, _, error) = Run(null, "index");

        Assert.Equal(1, exitCode);
        Assert.Contains("No settings file", error);
    }

    [Fact]
    public void Check_before_index_says_to_index_first()
    {
        var config = Config(Path.Combine(_folder.Path, "library"));
        Directory.CreateDirectory(Path.Combine(_folder.Path, "card"));

        var (exitCode, _, error) = Run(config, "check", Path.Combine(_folder.Path, "card"));

        Assert.Equal(1, exitCode);
        Assert.Contains("run photo-import index first", error);
    }

    [Fact]
    public void Index_then_check_finds_what_is_already_in_the_library()
    {
        var library = Path.Combine(_folder.Path, "library");
        var card = Path.Combine(_folder.Path, "card");
        var config = Config(library);
        const string taken = "-DateTimeOriginal=2024:05:29 15:46:45";

        // Filed by name; and one filed under another name, with its time shifted an hour by exiftool after copying.
        _folder.Jpeg("library/2024/20240529-154645-Test Cam-(P1000001).JPG", "-Model=Test Cam", taken);
        var shifted = _folder.LargeJpeg("library/Extra/holiday.JPG", "-Model=Test Cam", taken);
        TestFolder.RunExifTool(["-overwrite_original", "-quiet", "-AllDates+=1", shifted]);

        _folder.Jpeg("card/P1000001.JPG", "-Model=Test Cam", taken);      // Matches by name.
        _folder.LargeJpeg("card/P1000002.JPG", "-Model=Test Cam", taken); // Matches holiday.JPG by content.
        _folder.LargeJpeg("card/P1000003.JPG", "-Model=Other Cam");       // Same picture, but not shifted: see below.
        _folder.Jpeg("card/Screenshot.jpg");                              // No camera: new.
        _folder.File("card/notes.txt", [1, 2, 3]);

        var indexed = Run(config, "index");
        var (exitCode, output, _) = Run(config, "check", card);

        Assert.Equal(0, indexed.ExitCode);
        Assert.Contains("2 photos and videos in the library: 2 added", indexed.Output);
        Assert.Equal(0, exitCode);
        Assert.Contains("fingerprint", Run(config, "check", card, "--all").Output);
        Assert.Contains("new, no camera  Screenshot.jpg", output);
        // P1000003 has the same picture data as holiday.JPG too: content matching can't tell a copy with only its
        // tags changed from the original, which is the point.
        Assert.Contains("3 already in the library (1 by name, 2 by content)", output);
        Assert.Contains("1 new, 1 of them with no camera make or model", output);
        Assert.Contains("1 other files left out", output);
        Assert.DoesNotContain("P1000001", output);
    }
}
