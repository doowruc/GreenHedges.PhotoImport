using System.Runtime.Versioning;

namespace GreenHedges.PhotoImport.Tests;

/// <summary>
/// When staging can't be written (permissions, an antivirus): a plain message, not a crash. Read-only folders stand in
/// for the refusal (Unix file modes: the Mac, and Linux in CI).
/// </summary>
[UnsupportedOSPlatform("windows")]
public sealed class RefusedWriteTests : StagingTestBase
{
    private const string Taken = "-DateTimeOriginal=2024:06:01 10:00:00";
    private readonly List<string> _readOnly = [];

    private string Card => Path.Combine(Folder.Path, "card");

    public RefusedWriteTests()
    {
        Folder.Jpeg("library/2024/20240529-154645-Test-(P1000001).JPG", "-Model=Test",
            "-DateTimeOriginal=2024:05:29 15:46:45");
        Assert.Equal(0, Run("index").ExitCode);
    }

    private void MakeReadOnly(string folder)
    {
        Directory.CreateDirectory(folder);
        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        _readOnly.Add(folder);
    }

    private void Writable()
    {
        _readOnly.ForEach(f => File.SetUnixFileMode(f,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute));
    }

    [Fact]
    public void A_refused_copy_stops_the_pull_with_a_message()
    {
        Folder.Jpeg("card/IMG_0002.JPG", "-Model=Test", Taken);
        MakeReadOnly(Staging);

        var (exitCode, output, error) = Run("pull", Card);
        Writable();

        Assert.Equal(1, exitCode);
        Assert.StartsWith($"Stopped: Couldn't copy {Path.Combine(Card, "IMG_0002.JPG")}", error);
        Assert.Contains("allow it and pull again", error);
        Assert.Contains("0 copied", output);
        Assert.Empty(Staged());
    }

    [Fact]
    public void What_was_copied_before_a_refusal_is_kept_and_a_second_pull_finishes()
    {
        Folder.Jpeg("card/a.jpg", "-Model=Test", Taken);    // Copied to staging.
        Folder.Jpeg("card/b.jpg", "-Comment=Saved");        // Refused: NoCamera/ can't be written.
        MakeReadOnly(Path.Combine(Staging, "NoCamera"));

        var (exitCode, output, _) = Run("pull", Card);
        Writable();

        Assert.Equal(1, exitCode);
        Assert.Contains("1 copied", output);
        Assert.Equal(["a.jpg"], Staged());

        Assert.Equal(0, Run("pull", Card).ExitCode);
        Assert.Equal(["NoCamera/b.jpg", "a.jpg"], Staged());
    }

    [Fact]
    public void Import_stops_at_a_refused_copy()
    {
        Folder.Jpeg("card/IMG_0002.JPG", "-Model=Test", Taken);
        MakeReadOnly(Staging);

        var (exitCode, output, error) = Run("import", Card);
        Writable();

        Assert.Equal(1, exitCode);
        Assert.Contains("Stopped: Couldn't copy", error);
        Assert.DoesNotContain("== Rename", output);
    }

    [Fact]
    public void A_refused_rename_is_a_message_too()
    {
        Folder.Jpeg("staging/IMG_0002.JPG", "-Model=Test", Taken);
        MakeReadOnly(Staging);

        var (exitCode, _, error) = Run("rename");
        Writable();

        Assert.Equal(1, exitCode);
        Assert.StartsWith("Stopped: ", error);
        Assert.Equal(["IMG_0002.JPG"], Staged());
    }
}
