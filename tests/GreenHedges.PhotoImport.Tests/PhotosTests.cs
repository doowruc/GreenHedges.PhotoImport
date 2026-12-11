using GreenHedges.PhotoImport.Library;
using GreenHedges.PhotoImport.Photos;

namespace GreenHedges.PhotoImport.Tests;

public sealed class PhotosComparisonTests
{
    private static readonly LibraryEntry[] Library =
    [
        Entry("2026/20261010-102823-iPhone 15 Pro-(IMG_3253).HEIC", "2026-10-10T10:28:23", "IMG_3253"),
        Entry("2026/20260714-150000-iPhone 15 Pro-(IMG_2000).HEIC", "2026-07-14T15:00:00", "IMG_2000"),
        Entry("2019/20190801-120000-iPhone X-(IMG_0500).jpg", "2019-08-01T12:00:00", "IMG_0500"),
        Entry("2026/20260601-090000-iPhone 15 Pro-(IMG_1800).MOV", "2026-06-01T09:00:00", "IMG_1800"),
    ];

    private static LibraryEntry Entry(string path, string taken, string original) =>
        new(path, 1, 1, "t:x", Path.GetExtension(path).ToLowerInvariant(), DateTime.Parse(taken), "Cam", original);

    private static PhotosMatch Match(string fileName, string? taken) =>
        PhotosComparison.Compare([new PhotosItem("1", fileName, taken is null ? null : DateTime.Parse(taken), 1)], Library)
            .Single().Match;

    [Theory]
    [InlineData("IMG_3253.HEIC", "2026-10-10T10:28:23")]
    [InlineData("IMG_3253.HEIC", "2026-10-10T10:28:25")]
    [InlineData("img_3253.heic", "2026-10-10T10:28:21")]
    public void Same_original_name_within_two_seconds_is_in_the_library(string fileName, string taken) =>
        Assert.Equal(PhotosMatch.InLibrary, Match(fileName, taken));

    [Theory]
    [InlineData("2026-07-14T14:00:00")]
    [InlineData("2026-07-14T16:00:01")]
    [InlineData("2026-07-14T05:00:00")]
    public void Whole_hours_apart_is_in_the_library_taken_in_another_time_zone(string taken) =>
        Assert.Equal(PhotosMatch.InLibraryOtherTimeZone, Match("IMG_2000.HEIC", taken));

    [Theory]
    [InlineData("2026-07-14T14:30:00")]
    [InlineData("2026-07-14T15:00:05")]
    public void Within_a_day_but_not_by_the_hour_is_unclear(string taken) =>
        Assert.Equal(PhotosMatch.Unclear, Match("IMG_2000.HEIC", taken));

    [Theory]
    [InlineData("IMG_3254.HEIC", "2026-10-11T09:58:08")] // Not in the library at all.
    [InlineData("IMG_3253.HEIC", "2024-10-10T10:28:23")] // The same number, two years earlier: another photo.
    [InlineData("IMG_1800.HEIC", "2026-06-01T09:00:00")] // The library has a video of that name, not a picture.
    [InlineData("IMG_3253.HEIC", null)]                  // No date taken.
    public void Otherwise_it_is_missing(string fileName, string? taken) =>
        Assert.Equal(PhotosMatch.Missing, Match(fileName, taken));

    [Theory]
    [InlineData("IMG_0500.JPEG")]
    [InlineData("IMG_0500.HEIC")]
    public void A_picture_filed_as_a_JPEG_counts_whatever_Photos_calls_it(string fileName) =>
        Assert.Equal(PhotosMatch.InLibrary, Match(fileName, "2019-08-01T12:00:00"));

    [Fact]
    public void Photos_lines_are_read_with_or_without_a_date()
    {
        Assert.Equal(new PhotosItem("A/L0/001", "IMG_1.HEIC", new DateTime(2026, 10, 10, 10, 28, 23), 1093376),
            AppleScriptPhotos.ParseItem("A/L0/001\tIMG_1.HEIC\t2026-10-10T10:28:23\t1093376"));
        Assert.Equal(new PhotosItem("B/L0/001", "Saved.png", null, 0), AppleScriptPhotos.ParseItem("B/L0/001\tSaved.png\t\tmissing value"));
        Assert.Throws<PhotosException>(() => AppleScriptPhotos.ParseItem("nonsense"));
    }
}

public sealed class PhotosTests : StagingTestBase
{
    public PhotosTests()
    {
        Folder.Jpeg("library/2026/20261010-102823-iPhone 15 Pro-(IMG_3253).JPG", "-Model=iPhone 15 Pro",
            "-DateTimeOriginal=2026:10:10 10:28:23");
        Assert.Equal(0, Run("index").ExitCode);

        Photos.Add("IMG_3253.JPG", "2026-10-10T10:28:23");               // In the library.
        Photos.Add("IMG_3254.HEIC", "2026-10-11T09:58:08", 2_000_000_000); // Missing.
        Photos.Add("IMG_3255.MOV", "2026-10-12T08:00:00", 500_000_000);   // Missing, a video.
        Photos.Add("IMG_0100.HEIC", "2025-12-25T10:00:00", 250_000_000);  // Missing.
    }

    [Fact]
    public void Reports_what_is_missing_by_month()
    {
        var (exitCode, output, error) = Run("photos");

        Assert.Equal(0, exitCode);
        Assert.Equal("", error);
        Assert.Contains("4 items in Photos:", output);
        Assert.Contains("1 in the library (same original name and time)", output);
        Assert.Contains("3 not found (2.75 GB)", output);
        Assert.Matches(@"2025-12\s+1\s+0\s+0\.25 GB", output);
        Assert.Matches(@"2026-10\s+2\s+1\s+2\.50 GB", output);
        Assert.DoesNotContain("IMG_3254", output);
        Assert.Empty(Photos.Albums);
    }

    [Fact]
    public void List_names_each_missing_item_in_date_order()
    {
        var output = Run("photos", "--list").Output;

        Assert.Contains("2025-12-25 10:00:00  IMG_0100.HEIC", output);
        Assert.True(output.IndexOf("IMG_0100.HEIC", StringComparison.Ordinal) <
                    output.IndexOf("IMG_3254.HEIC", StringComparison.Ordinal));
        Assert.DoesNotContain("IMG_3253", output);
    }

    [Fact]
    public void Album_puts_the_missing_items_in_a_new_album()
    {
        var (exitCode, output, _) = Run("photos", "--album", "Missing from library");

        Assert.Equal(0, exitCode);
        Assert.Contains("Album \"Missing from library\" made in Photos with 3 items", output);
        Assert.Equal(["IMG_0100.HEIC", "IMG_3254.HEIC", "IMG_3255.MOV"],
            Photos.Albums["Missing from library"].Select(Photos.NameOf));
    }

    [Fact]
    public void An_album_that_exists_already_is_left_alone()
    {
        Photos.Albums["Missing from library"] = ["something"];

        var (exitCode, _, error) = Run("photos", "--album", "Missing from library");

        Assert.Equal(1, exitCode);
        Assert.Contains("already has an album called \"Missing from library\"", error);
        Assert.Equal(["something"], Photos.Albums["Missing from library"]);
    }

    [Fact]
    public void Nothing_missing_makes_no_album()
    {
        Photos.Clear();
        Photos.Add("IMG_3253.JPG", "2026-10-10T10:28:23");

        var (exitCode, output, _) = Run("photos", "--album", "Missing from library");

        Assert.Equal(0, exitCode);
        Assert.Contains("0 not found", output);
        Assert.Empty(Photos.Albums);
    }

    [Theory]
    [InlineData("--album")]
    [InlineData("--album", " ")]
    [InlineData("--list", "--list")]
    [InlineData("--everything")]
    [InlineData("--album", "A", "--album", "B")]
    public void Wrong_arguments_show_usage(params string[] options)
    {
        Assert.Equal(1, Run(["photos", .. options]).ExitCode);
        Assert.Empty(Photos.Albums);
    }
}
