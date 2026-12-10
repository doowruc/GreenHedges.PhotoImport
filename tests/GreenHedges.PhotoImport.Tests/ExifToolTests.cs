using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Tests;

public sealed class ExifToolTests : IDisposable
{
    private readonly TestFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Reads_make_model_and_date_taken()
    {
        var path = _folder.Jpeg("with tags/P1000001.JPG", "-Make=Panasonic", "-Model=DMC-FZ330",
            "-DateTimeOriginal=2024:08:31 10:53:02");

        var metadata = new ExifTool("exiftool").Read([path]);

        Assert.Equal(new SourceMetadata(path, "Panasonic", "DMC-FZ330", new DateTime(2024, 8, 31, 10, 53, 2)),
            metadata[path]);
        Assert.True(metadata[path].HasCamera);
    }

    [Fact]
    public void A_video_takes_its_QuickTime_dates_before_DateTimeOriginal()
    {
        var both = _folder.Mp4("both.mp4", "-Keys:CreationDate=2024:05:29 15:46:45+01:00",
            "-QuickTime:CreateDate=2024:05:29 14:46:45", "-XMP:DateTimeOriginal=2020:01:01 00:00:00");
        var quickTime = _folder.Mp4("quicktime.mp4", "-QuickTime:CreateDate=2024:08:31 13:30:52",
            "-XMP:DateTimeOriginal=2020:01:01 00:00:00");

        var metadata = new ExifTool("exiftool").Read([both, quickTime]);

        Assert.Equal(new DateTime(2024, 5, 29, 15, 46, 45), metadata[both].Taken);
        Assert.Equal(new DateTime(2024, 8, 31, 13, 30, 52), metadata[quickTime].Taken);
    }

    [Fact]
    public void Reads_a_videos_Live_Photo_content_identifier()
    {
        var path = _folder.Mp4("IMG_0001.MOV", "-Keys:ContentIdentifier=4D4457C1-6F4E-4EAC-A48B-7C11774D057A");

        Assert.Equal("4D4457C1-6F4E-4EAC-A48B-7C11774D057A",
            new ExifTool("exiftool").Read([path])[path].ContentIdentifier);
    }

    [Fact]
    public void A_file_without_tags_has_no_camera_or_date()
    {
        var path = _folder.Jpeg("Screenshot.jpg");

        var metadata = new ExifTool("exiftool").Read([path]);

        Assert.Equal(new SourceMetadata(path, null, null, null), metadata[path]);
        Assert.False(metadata[path].HasCamera);
    }

    [Fact]
    public void An_unreadable_file_is_left_out_and_the_rest_are_read()
    {
        var good = _folder.Jpeg("good.jpg", "-Model=Test");
        var missing = Path.Combine(_folder.Path, "missing.jpg");

        var metadata = new ExifTool("exiftool").Read([good, missing]);

        Assert.Equal("Test", metadata[good].Model);
        Assert.False(metadata.ContainsKey(missing));
    }

    [Fact]
    public void Nothing_to_read_runs_nothing()
    {
        Assert.Empty(new ExifTool("no-such-exiftool").Read([]));
    }

    [Fact]
    public void A_missing_exiftool_says_how_to_install_it()
    {
        var path = _folder.Jpeg("a.jpg");

        var error = Assert.Throws<ExifToolException>(() => new ExifTool("no-such-exiftool").Read([path]));
        Assert.Contains("brew install exiftool", error.Message);
    }
}
