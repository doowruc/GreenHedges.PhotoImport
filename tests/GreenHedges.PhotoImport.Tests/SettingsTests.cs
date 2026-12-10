namespace GreenHedges.PhotoImport.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly TestFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private string Config(string text) => _folder.File("config.env", System.Text.Encoding.UTF8.GetBytes(text));

    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    [Fact]
    public void Reads_library_folders_and_the_index()
    {
        var settings = Settings.Load(Config("""
            # Comment
            LIBRARY=/Volumes/Pictures/
            LIBRARY="/Volumes/Pictures Extra"

            INDEX=~/photo-import/index.db
            """));

        Assert.Equal(["/Volumes/Pictures", "/Volumes/Pictures Extra"], settings.LibraryRoots);
        Assert.Equal(Path.Combine(Home, "photo-import", "index.db"), settings.IndexPath);
    }

    [Fact]
    public void The_index_and_staging_have_defaults()
    {
        var settings = Settings.Load(Config("LIBRARY=/Volumes/Pictures"));

        Assert.Equal(Settings.DefaultIndexPath, settings.IndexPath);
        Assert.Equal(Path.Combine(Home, "Pictures", "Process"), settings.StagingPath);
    }

    [Fact]
    public void Reads_staging()
    {
        Assert.Equal(Path.Combine(Home, "Staging"),
            Settings.Load(Config("LIBRARY=/Volumes/Pictures\nSTAGING=~/Staging/")).StagingPath);
    }

    [Theory]
    [InlineData("", "no LIBRARY")]
    [InlineData("LIBRARY", "expected KEY=value")]
    [InlineData("LIBRARY=/a\nFOLDER=/b", "unknown setting FOLDER")]
    [InlineData("LIBRARY=/Volumes/Pictures\nINDEX=/Volumes/Pictures/index.db", "must not be inside")]
    [InlineData("LIBRARY=/Volumes/Pictures\nSTAGING=/Volumes/Pictures/Staging", "must not be inside each other")]
    [InlineData("LIBRARY=/Volumes/Pictures\nSTAGING=/Volumes/Pictures", "must not be inside each other")]
    [InlineData("LIBRARY=/Volumes/Pictures\nSTAGING=/Volumes", "must not be inside each other")]
    public void Refuses_bad_settings(string text, string message)
    {
        var error = Assert.Throws<SettingsException>(() => Settings.Load(Config(text)));
        Assert.Contains(message, error.Message);
    }

    [Fact]
    public void Says_where_the_missing_file_should_be()
    {
        var path = Path.Combine(_folder.Path, "missing.env");

        Assert.Contains(path, Assert.Throws<SettingsException>(() => Settings.Load(path)).Message);
    }
}
