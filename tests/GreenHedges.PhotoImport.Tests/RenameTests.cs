using GreenHedges.PhotoImport.Commands;

namespace GreenHedges.PhotoImport.Tests;

public sealed class RenameTests : StagingTestBase
{
    private const string Taken = "-DateTimeOriginal=2024:08:31 10:53:02";

    [Fact]
    public void Renames_from_the_date_taken_and_model_and_sets_the_file_dates()
    {
        Folder.Jpeg("staging/P1040502.JPG", "-Model=DMC-FZ330", Taken);

        var (exitCode, output, _) = Run("rename");

        Assert.Equal(0, exitCode);
        Assert.Equal(["20240831-105302-DMC-FZ330-(P1040502).JPG"], Staged());
        var renamed = Path.Combine(Staging, "20240831-105302-DMC-FZ330-(P1040502).JPG");
        var expected = new DateTime(2024, 8, 31, 10, 53, 2, DateTimeKind.Local);
        Assert.Equal(expected, File.GetLastWriteTime(renamed));
        if (OperatingSystem.IsMacOS()) // Linux (CI) can't set a file's creation time; the tool is for the Mac.
        {
            Assert.Equal(expected, File.GetCreationTime(renamed));
        }

        Assert.Contains("1 renamed, 0 named already", output);
    }

    [Fact]
    public void A_video_is_named_from_its_iPhone_date_before_its_UTC_QuickTime_date()
    {
        Folder.Mp4("staging/IMG_0001.MOV", "-Make=Apple", "-Model=iPhone 15 Pro",
            "-QuickTime:CreateDate=2024:05:29 14:46:45", "-Keys:CreationDate=2024:05:29 15:46:45+01:00");

        Run("rename");

        Assert.Equal(["20240529-154645-iPhone 15 Pro-(IMG_0001).MOV"], Staged());
    }

    [Fact]
    public void A_camera_video_without_the_iPhone_date_is_named_from_its_QuickTime_date()
    {
        Folder.Mp4("staging/P1040597.MP4", "-Make=Panasonic", "-Model=DMC-FZ330",
            "-QuickTime:CreateDate=2024:08:31 13:30:52");

        Run("rename");

        Assert.Equal(["20240831-133052-DMC-FZ330-(P1040597).MP4"], Staged());
    }

    [Fact]
    public void Running_again_keeps_names_and_a_changed_date_renames_keeping_the_original_name()
    {
        Folder.Jpeg("staging/P1040502.JPG", "-Model=DMC-FZ330", Taken);
        Run("rename");

        Assert.Contains("0 renamed, 1 named already", Run("rename").Output);

        TestFolder.RunExifTool(["-overwrite_original", "-quiet", "-AllDates+=1",
            Path.Combine(Staging, "20240831-105302-DMC-FZ330-(P1040502).JPG")]);
        Run("rename");

        Assert.Equal(["20240831-115302-DMC-FZ330-(P1040502).JPG"], Staged());
    }

    [Fact]
    public void No_date_taken_goes_to_NoDate_unrenamed()
    {
        Folder.Jpeg("staging/IMG_0002.JPG", "-Model=iPhone 15 Pro");

        var (_, output, _) = Run("rename");

        Assert.Equal(["NoDate/IMG_0002.JPG"], Staged());
        Assert.Contains("1 with no date taken, in NoDate/", output);
        Assert.Equal(["NoDate/IMG_0002.JPG"], (Run("rename"), Staged()).Item2); // Stays put.
    }

    [Fact]
    public void Make_stands_in_for_a_missing_model_and_neither_leaves_it()
    {
        Folder.Jpeg("staging/a/IMG_0003.JPG", "-Make=Nikon", Taken);
        Folder.Jpeg("staging/a/IMG_0004.JPG", "-Software=App", Taken);

        var (_, output, _) = Run("rename");

        Assert.Equal(["a/20240831-105302-Nikon-(IMG_0003).JPG", "a/IMG_0004.JPG"], Staged());
        Assert.Contains("1 with no camera make or model (not renamed)", output);
    }

    [Fact]
    public void NoCamera_is_left_out_unless_asked_for()
    {
        Folder.Jpeg($"staging/{PullCommand.NoCameraFolder}/IMG_0005.JPG", "-Model=Test", Taken);

        Run("rename");
        Assert.Equal(["NoCamera/IMG_0005.JPG"], Staged());

        Run("rename", Path.Combine(Staging, PullCommand.NoCameraFolder));
        Assert.Equal(["NoCamera/20240831-105302-Test-(IMG_0005).JPG"], Staged());
    }

    [Fact]
    public void A_name_already_taken_leaves_the_second_file_as_it_was()
    {
        Folder.Jpeg("staging/20240831-105302-Test-(P1000001).JPG", "-Model=Test", Taken, "-Comment=one");
        Folder.Jpeg("staging/P1000001.JPG", "-Model=Test", Taken, "-Comment=two");

        var (_, output, _) = Run("rename");

        Assert.Equal(["20240831-105302-Test-(P1000001).JPG", "P1000001.JPG"], Staged());
        Assert.Contains("P1000001.JPG: 20240831-105302-Test-(P1000001).JPG is there already", output);
    }

    [Fact]
    public void Only_changes_staging()
    {
        Folder.Jpeg("library/P1000001.JPG", "-Model=Test", Taken);

        var (exitCode, _, error) = Run("rename", Library);

        Assert.Equal(1, exitCode);
        Assert.Contains("isn't in staging", error);
        Assert.True(File.Exists(Path.Combine(Library, "P1000001.JPG")));
    }

    [Theory]
    [InlineData("iPhone 15 Pro", "20240531-010203-iPhone 15 Pro-(IMG_1).HEIC")]
    [InlineData(" A/B:C ", "20240531-010203-A-B-C-(IMG_1).HEIC")]
    public void Names_are_safe_for_files(string model, string expected)
    {
        Assert.Equal(expected, RenameCommand.Name(new DateTime(2024, 5, 31, 1, 2, 3), model, "IMG_1", ".HEIC"));
    }
}
