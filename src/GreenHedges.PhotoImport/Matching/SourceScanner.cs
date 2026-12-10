using GreenHedges.PhotoImport.Library;
using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Matching;

/// <summary>A photo or video in a source folder, and how it matched the library.</summary>
internal sealed record ScannedFile(string Path, SourceMetadata? Metadata, string Fingerprint, MatchResult Match)
{
    public bool InLibrary => Match.Kind is MatchKind.Name or MatchKind.Fingerprint;

    /// <summary>No camera make or model: a screenshot, a saved image, an app's export.</summary>
    public bool NoCamera => Metadata?.HasCamera != true;
}

internal sealed record SourceScan(IReadOnlyList<ScannedFile> Media, int OtherFiles);

internal sealed class IndexEmptyException()
    : Exception("The index is empty: run photo-import index first.");

/// <summary>Reads a source folder (only reads it) and matches each photo and video against the library.</summary>
internal static class SourceScanner
{
    /// <summary>A matcher over the whole index; throws <see cref="IndexEmptyException"/> if there's nothing in it.</summary>
    public static Matcher LoadMatcher(Settings settings)
    {
        using var index = LibraryIndex.Open(settings.IndexPath);
        var library = index.All();
        return library.Count == 0 ? throw new IndexEmptyException() : new Matcher(library);
    }

    public static SourceScan Scan(string folder, Matcher matcher, ExifTool exifTool)
    {
        var files = MediaFiles.EnumerateAll(folder).ToList();
        var media = files.Where(f => MediaFiles.IsMedia(f.Name)).Select(f => f.FullName).Order(StringComparer.Ordinal)
            .ToList();
        var metadata = exifTool.Read(media);
        var fingerprints = media.AsParallel().ToDictionary(p => p, Fingerprint.Compute, StringComparer.Ordinal);

        var scanned = media.Select(path =>
        {
            var meta = metadata.GetValueOrDefault(path);
            var match = matcher.Find(new SourceFile(path, fingerprints[path], meta?.Taken, meta?.Model));
            return new ScannedFile(path, meta, fingerprints[path], match);
        }).ToList();

        return new SourceScan(scanned, files.Count - media.Count);
    }
}
