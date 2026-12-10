namespace GreenHedges.PhotoImport.Tests;

public sealed class PairTests : StagingTestBase
{
    private const string Taken = "-DateTimeOriginal=2024:05:29 15:46:45";
    private const string VideoTaken = "-Keys:CreationDate=2024:05:29 15:46:45+01:00";

    public PairTests()
    {
        // In the library: a Live Photo's picture, filed.
        Folder.Jpeg("library/2024/20240529-154645-iPhone 15 Pro-(IMG_0009).JPG", "-Model=iPhone 15 Pro", Taken);
        Assert.Equal(0, Run("index").ExitCode);
    }

    [Fact]
    public void Live_Photo_videos_stay_with_their_picture_and_other_videos_go_to_Videos()
    {
        Folder.Jpeg("staging/IMG_0002.JPG", "-Model=iPhone 15 Pro", Taken);
        Folder.Mp4("staging/IMG_0002.MOV", "-Model=iPhone 15 Pro", VideoTaken, "-Keys:ContentIdentifier=ID-2");
        Folder.Mp4("staging/IMG_0003.MOV", "-Model=iPhone 15 Pro", VideoTaken);
        Folder.Mp4("staging/IMG_0009.MOV", "-Model=iPhone 15 Pro", VideoTaken); // Its picture is in the library.

        var (exitCode, output, _) = Run("pair");

        Assert.Equal(0, exitCode);
        Assert.Equal(["IMG_0002.JPG", "IMG_0002.MOV", "IMG_0009.MOV", "Videos/IMG_0003.MOV"], Staged());
        Assert.Contains("3 videos: 1 Live Photos beside their picture, 0 moved to their picture, 1 of their own moved to Videos/", output);
        Assert.Contains($"IMG_0009.MOV: its picture is {Path.Combine(Library, "2024", "20240529-154645-iPhone 15 Pro-(IMG_0009).JPG")}", output);
    }

    [Fact]
    public void A_video_parted_from_its_picture_is_moved_to_it()
    {
        Folder.Jpeg("staging/Probably/IMG_0004.JPG", "-Model=iPhone 15 Pro", Taken);
        Folder.Mp4("staging/Videos/IMG_0004.MOV", "-Model=iPhone 15 Pro", VideoTaken);

        // Same name, different folders: not a pair by name. Brought together by hand, they pair.
        Run("pair");
        Assert.Equal(["Probably/IMG_0004.JPG", "Videos/IMG_0004.MOV"], Staged());

        File.Move(Path.Combine(Staging, "Videos/IMG_0004.MOV"), Path.Combine(Staging, "IMG_0004.MOV"));
        File.Move(Path.Combine(Staging, "Probably/IMG_0004.JPG"), Path.Combine(Staging, "IMG_0004.JPG"));
        Assert.Contains("1 Live Photos beside their picture", Run("pair").Output);
    }

    [Fact]
    public void Running_again_changes_nothing()
    {
        Folder.Jpeg("staging/IMG_0002.JPG", "-Model=iPhone 15 Pro", Taken);
        Folder.Mp4("staging/IMG_0002.MOV", "-Model=iPhone 15 Pro", VideoTaken);
        Folder.Mp4("staging/IMG_0003.MOV", "-Model=iPhone 15 Pro", VideoTaken);

        Run("pair");
        var before = Staged();
        var (_, output, _) = Run("pair");

        Assert.Equal(before, Staged());
        Assert.Contains("0 of their own moved to Videos/", output);
    }

    [Fact]
    public void A_name_taken_in_Videos_leaves_the_video_where_it_is()
    {
        Folder.Mp4("staging/Videos/IMG_0005.MOV", "-Model=Test", "-Comment=one");
        Folder.Mp4("staging/a/IMG_0005.MOV", "-Model=Test", "-Comment=two");

        var (_, output, _) = Run("pair");

        Assert.Equal(["Videos/IMG_0005.MOV", "a/IMG_0005.MOV"], Staged());
        Assert.Contains("a/IMG_0005.MOV -> Videos/IMG_0005.MOV", output);
    }

    [Fact]
    public void Only_changes_staging()
    {
        Folder.Mp4("library/Videos/IMG_0006.MOV", "-Model=Test");

        Assert.Contains("isn't in staging", Run("pair", Library).Error);
        Assert.True(File.Exists(Path.Combine(Library, "Videos/IMG_0006.MOV")));
    }
}
