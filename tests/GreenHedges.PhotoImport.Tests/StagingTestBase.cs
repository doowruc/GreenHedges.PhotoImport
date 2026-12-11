using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Tests;

/// <summary>A library, a staging folder and settings for them, for the commands that work in staging.</summary>
public abstract class StagingTestBase : IDisposable
{
    protected StagingTestBase()
    {
        Folder = new TestFolder();
        Library = Path.Combine(Folder.Path, "library");
        Staging = Path.Combine(Folder.Path, "staging");
        Directory.CreateDirectory(Library);
        Directory.CreateDirectory(Staging);
        Config = Folder.File("config.env", System.Text.Encoding.UTF8.GetBytes(
            $"LIBRARY={Library}\nINDEX={Path.Combine(Folder.Path, "index.db")}\nSTAGING={Staging}\n"));
    }

    internal TestFolder Folder { get; }

    protected string Library { get; }

    protected string Staging { get; }

    private string Config { get; }

    public void Dispose()
    {
        Folder.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Stands in for the Mac's Photos library in <c>photos</c>' tests.</summary>
    protected FakePhotos Photos { get; } = new();

    protected (int ExitCode, string Output, string Error) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exitCode = Cli.Run(args, output, error, Config, new ExifTool("exiftool"), Photos);
        return (exitCode, output.ToString(), error.ToString());
    }

    protected List<string> Staged() =>
        Directory.EnumerateFiles(Staging, "*", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(Staging, p))
            .Order(StringComparer.Ordinal)
            .ToList();

    protected static string Tag(string path, string tag)
    {
        var start = new System.Diagnostics.ProcessStartInfo("exiftool")
        {
            RedirectStandardOutput = true, ArgumentList = { "-s3", "-a", $"-{tag}", path },
        };
        using var process = System.Diagnostics.Process.Start(start)!;
        var value = process.StandardOutput.ReadToEnd().Trim();
        process.WaitForExit();
        return value;
    }
}
