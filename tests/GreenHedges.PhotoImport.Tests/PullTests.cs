using System.Security.Cryptography;
using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Tests;

public sealed class PullTests : IDisposable
{
    private const string Taken = "-DateTimeOriginal=2024:05:29 15:46:45";

    private readonly TestFolder _folder = new();
    private readonly string _library;
    private readonly string _card;
    private readonly string _staging;
    private readonly string _config;

    public PullTests()
    {
        _library = Path.Combine(_folder.Path, "library");
        _card = Path.Combine(_folder.Path, "card");
        _staging = Path.Combine(_folder.Path, "staging");
        _config = _folder.File("config.env", System.Text.Encoding.UTF8.GetBytes(
            $"LIBRARY={_library}\nINDEX={Path.Combine(_folder.Path, "index.db")}\nSTAGING={_staging}\n"));

        // In the library: one filed by name.
        _folder.Jpeg("library/2024/20240529-154645-Test Cam-(P1000001).JPG", "-Model=Test Cam", Taken);
    }

    public void Dispose() => _folder.Dispose();

    private (int ExitCode, string Output, string Error) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exitCode = Cli.Run(args, output, error, _config, new ExifTool("exiftool"));
        return (exitCode, output.ToString(), error.ToString());
    }

    private (int ExitCode, string Output, string Error) IndexAndPull()
    {
        Assert.Equal(0, Run("index").ExitCode);
        return Run("pull", _card);
    }

    private List<string> Staged() =>
        Directory.EnumerateFiles(_staging, "*", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(_staging, p))
            .Order(StringComparer.Ordinal)
            .ToList();

    [Fact]
    public void Copies_what_the_library_does_not_have_and_sorts_it()
    {
        _folder.Jpeg("card/DCIM/100TEST/P1000001.JPG", "-Model=Test Cam", Taken);                 // In the library.
        _folder.Jpeg("card/DCIM/100TEST/P1000002.JPG", "-Model=Test Cam", "-DateTimeOriginal=2024:05:29 15:47:00");
        _folder.Jpeg("card/Screenshot.jpg", "-Comment=Saved");                                     // No camera.
        // Same name and camera as the filed P1000001, an hour and a quarter later, different picture: probably.
        _folder.LargeJpeg("card/P1000001.JPG", "-Model=Test Cam", "-DateTimeOriginal=2024:05:29 17:00:00");
        _folder.File("card/IMG_0001.AAE", [1, 2, 3]);                                              // Not a photo.

        var (exitCode, output, _) = IndexAndPull();

        Assert.Equal(0, exitCode);
        Assert.Equal(["NoCamera/Screenshot.jpg", "P1000002.JPG", "Probably/P1000001.JPG"], Staged());
        Assert.Contains("1 already in the library, left", output);
        Assert.Contains("3 copied", output);
        Assert.Contains("1 new, 1 with no camera (NoCamera/), 1 probably in the library (Probably/)", output);
    }

    [Fact]
    public void Copies_keep_their_contents_and_last_write_time()
    {
        var original = _folder.Jpeg("card/P1000002.JPG", "-Model=Test Cam", "-DateTimeOriginal=2023:01:02 03:04:05");
        var written = new DateTime(2023, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(original, written);

        IndexAndPull();

        var copy = Path.Combine(_staging, "P1000002.JPG");
        Assert.Equal(SHA256.HashData(File.ReadAllBytes(original)), SHA256.HashData(File.ReadAllBytes(copy)));
        Assert.Equal(written, File.GetLastWriteTimeUtc(copy));
    }

    [Fact]
    public void Pulling_again_copies_nothing_twice()
    {
        _folder.Jpeg("card/P1000002.JPG", "-Model=Test Cam", "-DateTimeOriginal=2024:05:29 15:47:00");

        IndexAndPull();
        var (_, output, _) = Run("pull", _card);

        Assert.Equal(["P1000002.JPG"], Staged());
        Assert.Contains("1 already in staging, left", output);
        Assert.Contains("0 copied", output);
    }

    [Fact]
    public void The_same_picture_twice_in_the_source_is_copied_once()
    {
        var first = _folder.Jpeg("card/IMG_1504.JPG");
        File.Copy(first, Path.Combine(_card, "IMG_1509.JPG"));

        var (_, output, _) = IndexAndPull();

        Assert.Equal(["NoCamera/IMG_1504.JPG"], Staged());
        Assert.Contains("0 already in staging, left", output);
        Assert.Contains("1 the same as another file in", output);
    }

    [Fact]
    public void A_different_file_with_a_name_already_in_staging_gets_a_new_name()
    {
        _folder.Jpeg("card/DCIM/100TEST/P1000002.JPG", "-Model=Test Cam", "-DateTimeOriginal=2024:05:29 15:47:00");
        _folder.Jpeg("card/DCIM/101TEST/P1000002.JPG", "-Model=Test Cam", "-DateTimeOriginal=2025:01:01 10:00:00");

        var (_, output, _) = IndexAndPull();

        Assert.Equal(["P1000002.JPG", "P1000002_2.JPG"], Staged());
        Assert.Contains("DCIM/101TEST/P1000002.JPG -> P1000002_2.JPG", output);
    }

    [Fact]
    public void A_half_copy_left_by_a_stopped_pull_is_cleared_away()
    {
        _folder.Jpeg("card/P1000002.JPG", "-Model=Test Cam", "-DateTimeOriginal=2024:05:29 15:47:00");
        _folder.File("staging/P1000002.JPG.partial", [1, 2, 3]);

        IndexAndPull();

        Assert.Equal(["P1000002.JPG"], Staged());
    }

    [Fact]
    public void Never_changes_the_source_or_the_library()
    {
        _folder.Jpeg("card/P1000001.JPG", "-Model=Test Cam", Taken);
        _folder.Jpeg("card/P1000002.JPG", "-Model=Test Cam", "-DateTimeOriginal=2024:05:29 15:47:00");
        _folder.Jpeg("card/Screenshot.jpg");
        var before = (Snapshot(_card), Snapshot(_library));

        IndexAndPull();
        Run("pull", _card);

        Assert.Equal(before, (Snapshot(_card), Snapshot(_library)));
    }

    [Theory]
    [InlineData("staging")]
    [InlineData("staging/inside")]
    [InlineData("")]
    public void Refuses_a_source_that_overlaps_staging(string relative)
    {
        var source = Path.Combine(_folder.Path, relative);
        Directory.CreateDirectory(source);
        Assert.Equal(0, Run("index").ExitCode);

        var (exitCode, _, error) = Run("pull", source);

        Assert.Equal(1, exitCode);
        Assert.Contains("must not be inside each other", error);
    }

    [Fact]
    public void Before_indexing_it_says_to_index_first_and_copies_nothing()
    {
        _folder.Jpeg("card/P1000002.JPG", "-Model=Test Cam");

        var (exitCode, _, error) = Run("pull", _card);

        Assert.Equal(1, exitCode);
        Assert.Contains("run photo-import index first", error);
        Assert.False(Directory.Exists(_staging));
    }

    private static string Snapshot(string folder) => string.Join('\n',
        Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(p => $"{p} {File.GetLastWriteTimeUtc(p).Ticks} {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p)))}"));
}
