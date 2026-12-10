using System.Diagnostics;
using GreenHedges.PhotoImport.Library;

namespace GreenHedges.PhotoImport.Commands;

/// <summary><c>photo-import index</c>: brings the index up to date with the library.</summary>
internal static class IndexCommand
{
    public static int Run(Settings settings, TextWriter output, TextWriter error)
    {
        var timer = Stopwatch.StartNew();
        using var index = LibraryIndex.Open(settings.IndexPath);
        var summary = new Indexer(index, output).Update(settings.LibraryRoots);

        output.WriteLine(
            $"{summary.Files:N0} photos and videos in the library: {summary.Added:N0} added, {summary.Changed:N0} " +
            $"changed, {summary.Removed:N0} gone, in {timer.Elapsed:h\\:mm\\:ss}.");

        if (summary.Failed.Count == 0)
        {
            return 0;
        }

        error.WriteLine($"{summary.Failed.Count:N0} couldn't be read (tried again next time):");

        foreach (var failure in summary.Failed)
        {
            error.WriteLine($"  {failure}");
        }

        return 1;
    }
}
