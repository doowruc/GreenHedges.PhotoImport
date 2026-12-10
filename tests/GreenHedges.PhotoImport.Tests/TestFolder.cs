using System.Diagnostics;

namespace GreenHedges.PhotoImport.Tests;

/// <summary>A temporary folder for a test, deleted afterwards.</summary>
internal sealed class TestFolder : IDisposable
{
    public TestFolder() => Directory.CreateDirectory(Path);

    public string Path { get; } =
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), "photo-import-tests", Guid.NewGuid().ToString("N"));

    public string File(string relativePath, byte[] contents)
    {
        var path = System.IO.Path.Combine(Path, relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        System.IO.File.WriteAllBytes(path, contents);
        return path;
    }

    /// <summary>A copy of the blank 8x8 sample JPEG (617 bytes), with the tags given written by exiftool.</summary>
    public string Jpeg(string relativePath, params string[] tags) => Sample("blank.jpg", relativePath, tags);

    /// <summary>
    /// A copy of the noise sample JPEG (about 270 KB, so its last 64 KB are all image data), with the tags given
    /// written by exiftool.
    /// </summary>
    public string LargeJpeg(string relativePath, params string[] tags) => Sample("noise.jpg", relativePath, tags);

    /// <summary>
    /// A copy of the minimal MP4 sample (just its ftyp, mdat and moov boxes, with no dates set), with the tags given
    /// written by exiftool (e.g. "-Keys:CreationDate=2024:05:29 15:46:45+01:00"). Its video data (the mdat box's
    /// 1,024 bytes) is made from its path, so different videos have different fingerprints, as real ones do.
    /// </summary>
    public string Mp4(string relativePath, params string[] tags)
    {
        var bytes = System.IO.File.ReadAllBytes(System.IO.Path.Combine(AppContext.BaseDirectory, "Samples", "tiny.mp4"));
        const int mediaData = 28 + 8; // After the ftyp box and the mdat header.
        var seed = relativePath.Aggregate(17, (hash, c) => unchecked(hash * 31 + c));
        new Random(seed).NextBytes(bytes.AsSpan(mediaData, 1024));

        var path = File(relativePath, bytes);

        if (tags.Length > 0)
        {
            RunExifTool(["-overwrite_original", "-quiet", .. tags, path]);
        }

        return path;
    }

    private string Sample(string sample, string relativePath, string[] tags)
    {
        var path = File(relativePath, System.IO.File.ReadAllBytes(
            System.IO.Path.Combine(AppContext.BaseDirectory, "Samples", sample)));

        if (tags.Length > 0)
        {
            RunExifTool(["-overwrite_original", "-quiet", .. tags, path]);
        }

        return path;
    }

    public static void RunExifTool(string[] arguments)
    {
        var start = new ProcessStartInfo("exiftool") { RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEnd();
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, $"exiftool failed: {errors}");
    }

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
