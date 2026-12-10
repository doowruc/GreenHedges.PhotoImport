namespace GreenHedges.PhotoImport.Tests;

public sealed class ImportTests : StagingTestBase
{
    private const string Model = "-Model=Test Cam";

    private string Card => Path.Combine(Folder.Path, "card");

    public ImportTests()
    {
        Folder.Jpeg("library/2024/20240529-154645-Test Cam-(P1000001).JPG", Model, "-DateTimeOriginal=2024:05:29 15:46:45");
    }

    [Fact]
    public void Runs_the_whole_sequence()
    {
        Folder.Jpeg("card/P1000001.JPG", Model, "-DateTimeOriginal=2024:05:29 15:46:45");      // In the library.
        Folder.Jpeg("card/IMG_0002.JPG", Model, "-DateTimeOriginal=2024:06:01 10:00:00");      // A Live Photo...
        Folder.Mp4("card/IMG_0002.MOV", Model, "-Keys:CreationDate=2024:06:01 10:00:00+01:00"); // ...and its video.
        Folder.Mp4("card/IMG_0003.MOV", Model, "-Keys:CreationDate=2024:06:02 11:00:00+01:00"); // A video of its own.
        Folder.Jpeg("card/Screenshot.jpg");                                                     // No camera.
        Folder.Jpeg("card/IMG_0004.JPG", Model);                                                // No date taken.

        var (exitCode, output, error) = Run("import", Card);

        Assert.Equal(0, exitCode);
        Assert.Equal("", error);
        Assert.Equal([
            "20240601-100000-Test Cam-(IMG_0002).JPG",
            "20240601-100000-Test Cam-(IMG_0002).MOV",
            "NoCamera/Screenshot.jpg",
            "NoDate/IMG_0004.JPG",
            "Videos/20240602-110000-Test Cam-(IMG_0003).MOV",
        ], Staged());
        Assert.Contains("== Index", output);
        Assert.Contains("== Pair", output);
        Assert.Contains("NoCamera/: 1", output);
        Assert.Contains("NoDate/: 1", output);
        Assert.Contains("Videos/: 1", output);
        Assert.Contains("2 photos and Live Photos to file", output);
        Assert.DoesNotContain("== Shift", output);
    }

    [Fact]
    public void Shifts_only_what_it_copied_and_not_NoCamera()
    {
        var earlier = Folder.Jpeg("staging/IMG_0001.JPG", "-Model=Other", "-DateTimeOriginal=2024:01:01 12:00:00");
        Folder.Jpeg("card/IMG_0002.JPG", Model, "-DateTimeOriginal=2024:06:01 10:00:00");
        Folder.Jpeg("card/Saved.jpg", "-DateTimeOriginal=2024:06:01 10:00:00");

        var (exitCode, output, _) = Run("import", Card, "--shift", "-1:30");

        Assert.Equal(0, exitCode);
        Assert.Contains("== Shift -1:30", output);
        Assert.Equal([
            "20240101-120000-Other-(IMG_0001).JPG",
            "20240601-083000-Test Cam-(IMG_0002).JPG",
            "NoCamera/Saved.jpg",
        ], Staged());
        Assert.Equal("2024:06:01 10:00:00", Tag(Path.Combine(Staging, "NoCamera/Saved.jpg"), "DateTimeOriginal"));
        Assert.False(File.Exists(earlier));
    }

    [Fact]
    public void Brings_the_index_up_to_date_first_so_newly_filed_photos_are_not_copied_again()
    {
        Assert.Equal(0, Run("index").ExitCode);
        Folder.Jpeg("library/2024/20240601-100000-Test Cam-(IMG_0002).JPG", Model, "-DateTimeOriginal=2024:06:01 10:00:00");
        Folder.Jpeg("card/IMG_0002.JPG", Model, "-DateTimeOriginal=2024:06:01 10:00:00");

        Run("import", Card);

        Assert.Empty(Staged());
    }

    [Theory]
    [InlineData("--shift", "1")]
    [InlineData("--shift", "+1h")]
    public void A_bad_shift_stops_it_before_anything_is_done(string option, string value)
    {
        Folder.Jpeg("card/IMG_0002.JPG", Model, "-DateTimeOriginal=2024:06:01 10:00:00");

        var (exitCode, _, error) = Run("import", Card, option, value);

        Assert.Equal(1, exitCode);
        Assert.Contains("isn't a shift", error);
        Assert.Empty(Staged());
        Assert.False(File.Exists(Path.Combine(Folder.Path, "index.db")));
    }

    [Fact]
    public void A_missing_folder_stops_it()
    {
        Assert.Contains("isn't there", Run("import", Card).Error);
    }

    private string Card2 => Path.Combine(Folder.Path, "card2");

    [Fact]
    public void Several_folders_are_pulled_in_turn_after_one_index()
    {
        Folder.Jpeg("card/IMG_0002.JPG", Model, "-DateTimeOriginal=2024:06:01 10:00:00");
        Folder.Jpeg("card2/DSCN0001.JPG", "-Model=Other", "-DateTimeOriginal=2024:07:04 14:11:51");
        Folder.Jpeg("card2/P1000001.JPG", Model, "-DateTimeOriginal=2024:05:29 15:46:45"); // In the library.

        var (exitCode, output, error) = Run("import", Card, Card2);

        Assert.Equal(0, exitCode);
        Assert.Equal("", error);
        Assert.Equal(2, output.Split("== Index").Length);                 // Indexed once.
        Assert.Contains($"== Pull card{Environment.NewLine}", output);
        Assert.Contains($"== Pull card2{Environment.NewLine}", output);
        Assert.Equal([
            "20240601-100000-Test Cam-(IMG_0002).JPG",
            "20240704-141151-Other-(DSCN0001).JPG",
        ], Staged());
    }

    [Fact]
    public void Folders_ending_in_a_slash_are_named_in_their_headings()
    {
        Folder.Jpeg("card/IMG_0002.JPG", Model, "-DateTimeOriginal=2024:06:01 10:00:00");
        Folder.Jpeg("card2/DSCN0001.JPG", "-Model=Other", "-DateTimeOriginal=2024:07:04 14:11:51");

        var (exitCode, output, _) = Run("import", Card + "/", Card2 + "/");

        Assert.Equal(0, exitCode);
        Assert.Contains($"== Pull card{Environment.NewLine}", output);
        Assert.Contains($"== Pull card2{Environment.NewLine}", output);
        Assert.Contains($"in {Card}:", output);
    }

    [Fact]
    public void The_same_photo_in_two_folders_is_copied_once()
    {
        Folder.Jpeg("card/IMG_0002.JPG", Model, "-DateTimeOriginal=2024:06:01 10:00:00");
        File.Copy(Path.Combine(Card, "IMG_0002.JPG"), Path.Combine(Directory.CreateDirectory(Card2).FullName, "IMG_0002.JPG"));

        var (exitCode, output, _) = Run("import", Card, Card2);

        Assert.Equal(0, exitCode);
        Assert.Contains("1 already in staging", output);
        Assert.Equal(["20240601-100000-Test Cam-(IMG_0002).JPG"], Staged());
    }

    [Fact]
    public void A_shift_is_for_one_folder_only()
    {
        Folder.Jpeg("card/IMG_0002.JPG", Model, "-DateTimeOriginal=2024:06:01 10:00:00");
        Folder.Jpeg("card2/IMG_0003.JPG", Model, "-DateTimeOriginal=2024:06:01 11:00:00");

        var (exitCode, _, error) = Run("import", Card, "--shift", "+1", Card2);

        Assert.Equal(1, exitCode);
        Assert.Contains("one folder at a time", error);
        Assert.Empty(Staged());
    }

    [Fact]
    public void A_missing_folder_among_several_stops_it_before_anything_is_done()
    {
        Folder.Jpeg("card/IMG_0002.JPG", Model, "-DateTimeOriginal=2024:06:01 10:00:00");

        var (exitCode, _, error) = Run("import", Card, Card2);

        Assert.Equal(1, exitCode);
        Assert.Contains($"{Card2} isn't there", error);
        Assert.Empty(Staged());
        Assert.False(File.Exists(Path.Combine(Folder.Path, "index.db")));
    }

    [Fact]
    public void Files_among_the_folders_are_left_out_as_a_glob_would_give_them()
    {
        Folder.Jpeg("card/IMG_0002.JPG", Model, "-DateTimeOriginal=2024:06:01 10:00:00");
        var script = Folder.File("old-import.sh", "exiftool ..."u8.ToArray());

        var (exitCode, output, error) = Run("import", Card, script);

        Assert.Equal(0, exitCode);
        Assert.Equal("", error);
        Assert.Contains($"{script} isn't a folder: left out.", output);
        Assert.Equal(["20240601-100000-Test Cam-(IMG_0002).JPG"], Staged());
    }

    [Fact]
    public void Only_files_is_nothing_to_import()
    {
        var script = Folder.File("old-import.sh", "exiftool ..."u8.ToArray());

        var (exitCode, _, error) = Run("import", script);

        Assert.Equal(1, exitCode);
        Assert.Contains("No folders to import from", error);
        Assert.False(File.Exists(Path.Combine(Folder.Path, "index.db")));
    }

    [Fact]
    public void A_shift_with_one_folder_and_a_file_is_fine()
    {
        Folder.Jpeg("card/IMG_0002.JPG", Model, "-DateTimeOriginal=2024:06:01 10:00:00");
        var script = Folder.File("old-import.sh", "exiftool ..."u8.ToArray());

        Assert.Equal(0, Run("import", Card, script, "--shift", "+1").ExitCode);
        Assert.Equal(["20240601-110000-Test Cam-(IMG_0002).JPG"], Staged());
    }

    [Fact]
    public void Pull_from_a_file_says_it_is_not_a_folder()
    {
        var script = Folder.File("old-import.sh", "exiftool ..."u8.ToArray());

        Assert.Contains($"{script} isn't a folder.", Run("pull", script).Error);
    }

    [Fact]
    public void The_shift_can_come_before_the_folder()
    {
        Folder.Jpeg("card/IMG_0002.JPG", Model, "-DateTimeOriginal=2024:06:01 10:00:00");

        Assert.Equal(0, Run("import", "--shift", "+1", Card).ExitCode);
        Assert.Equal(["20240601-110000-Test Cam-(IMG_0002).JPG"], Staged());
    }

    [Fact]
    public void Wrong_arguments_show_usage()
    {
        Assert.Equal(1, Run("import").ExitCode);
        Assert.Equal(1, Run("import", Card, "--shift").ExitCode);
        Assert.Equal(1, Run("import", Card, "--everything", "+1").ExitCode);
        Assert.Equal(1, Run("import", "--shift", "+1").ExitCode);
        Assert.Equal(1, Run("import", Card, "--shift", "+1", "--shift", "+2").ExitCode);
    }
}
