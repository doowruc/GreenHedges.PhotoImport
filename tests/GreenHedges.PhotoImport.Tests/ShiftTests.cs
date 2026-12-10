using GreenHedges.PhotoImport.Commands;

namespace GreenHedges.PhotoImport.Tests;

public sealed class ShiftTests : StagingTestBase
{
    [Theory]
    [InlineData("+1", 60)]
    [InlineData("-1", -60)]
    [InlineData("+5:30", 330)]
    [InlineData("-0:15", -15)]
    [InlineData("+48", 2880)]
    public void Reads_shifts(string text, int minutes)
    {
        Assert.Equal(TimeSpan.FromMinutes(minutes), ShiftCommand.ParseOffset(text));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("+0")]
    [InlineData("+1:60")]
    [InlineData("+49")]
    [InlineData("+1h")]
    [InlineData("+1:5")]
    public void Refuses_anything_else(string text)
    {
        Assert.Null(ShiftCommand.ParseOffset(text));
    }

    [Fact]
    public void Shifts_photos_and_videos_but_not_GPS_times_then_rename_follows()
    {
        var photo = Folder.Jpeg("staging/card/P1000001.JPG", "-Model=Test", "-DateTimeOriginal=2024:08:31 10:53:02",
            "-GPSTimeStamp=09:53:02", "-GPSDateStamp=2024:08:31");
        var video = Folder.Mp4("staging/card/P1000002.MP4", "-Model=Test", "-QuickTime:CreateDate=2024:08:31 13:30:52",
            "-QuickTime:ModifyDate=0000:00:00 00:00:00");
        var iPhone = Folder.Mp4("staging/IMG_0001.MOV", "-Model=iPhone",
            "-Keys:CreationDate=2024:05:29 15:46:45+01:00");

        var (exitCode, output, error) = Run("shift", "-1:30", Path.Combine(Staging, "card"));

        Assert.Equal(0, exitCode);
        Assert.Equal("", error);
        Assert.Contains("2 of 2 photos and videos shifted -1:30", output);
        Assert.Equal("2024:08:31 09:23:02", Tag(photo, "DateTimeOriginal"));
        Assert.Equal("09:53:02", Tag(photo, "GPSTimeStamp"));
        Assert.Equal("2024:08:31 12:00:52", Tag(video, "QuickTime:CreateDate"));
        Assert.Equal("2024:05:29 15:46:45+01:00", Tag(iPhone, "Keys:CreationDate")); // Not given: not shifted.

        Run("rename");

        Assert.Equal(["20240529-154645-iPhone-(IMG_0001).MOV", "card/20240831-092302-Test-(P1000001).JPG",
            "card/20240831-120052-Test-(P1000002).MP4"], Staged());
    }

    [Fact]
    public void Shifts_an_iPhone_videos_own_date()
    {
        var video = Folder.Mp4("staging/IMG_0001.MOV", "-Keys:CreationDate=2024:05:29 15:46:45+01:00");

        Run("shift", "+2", video);

        Assert.Equal("2024:05:29 17:46:45+01:00", Tag(video, "Keys:CreationDate"));
    }

    [Fact]
    public void Needs_a_path_and_a_good_shift_and_only_changes_staging()
    {
        var photo = Folder.Jpeg("library/P1000001.JPG", "-DateTimeOriginal=2024:08:31 10:53:02");

        Assert.Equal(1, Run("shift", "+1").ExitCode);
        Assert.Contains("isn't a shift", Run("shift", "1", Staging).Error);
        Assert.Contains("isn't in staging", Run("shift", "+1", Library).Error);
        Assert.Equal("2024:08:31 10:53:02", Tag(photo, "DateTimeOriginal"));
    }
}
