using GreenHedges.PhotoImport.Library;
using GreenHedges.PhotoImport.Matching;
using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Commands;

/// <summary>
/// <c>photo-import check &lt;folder&gt; [--all]</c>: says which photos and videos in a folder are already in the
/// library, by the index, without copying or changing anything. The matching that <c>pull</c> will use.
/// </summary>
internal static class CheckCommand
{
    public static int Run(Settings settings, string folder, bool all, ExifTool exifTool, TextWriter output,
        TextWriter error)
    {
        if (!Directory.Exists(folder))
        {
            error.WriteLine($"{folder} isn't there.");
            return 1;
        }

        List<LibraryEntry> library;

        using (var index = LibraryIndex.Open(settings.IndexPath))
        {
            library = index.All();
        }

        if (library.Count == 0)
        {
            error.WriteLine("The index is empty: run photo-import index first.");
            return 1;
        }

        var files = MediaFiles.EnumerateAll(folder).ToList();
        var media = files.Where(f => MediaFiles.IsMedia(f.Name)).Select(f => f.FullName).Order(StringComparer.Ordinal)
            .ToList();
        var metadata = exifTool.Read(media);
        var fingerprints = media.AsParallel().ToDictionary(p => p, Fingerprint.Compute, StringComparer.Ordinal);
        var matcher = new Matcher(library);
        var counts = new Dictionary<MatchKind, int>();
        var newWithoutCamera = 0;

        foreach (var path in media)
        {
            var meta = metadata.GetValueOrDefault(path);
            var result = matcher.Find(new SourceFile(path, fingerprints[path], meta?.Taken, meta?.Model));
            counts[result.Kind] = counts.GetValueOrDefault(result.Kind) + 1;

            var noCamera = result.Kind == MatchKind.New && meta?.HasCamera != true;
            newWithoutCamera += noCamera ? 1 : 0;

            if (all || result.Kind is MatchKind.New or MatchKind.Probable)
            {
                var label = result.Kind switch
                {
                    MatchKind.New when noCamera => "new, no camera",
                    var kind => kind.ToString().ToLowerInvariant(),
                };
                var match = result.Match is null ? "" : $"  = {result.Match.Path}";
                output.WriteLine($"{label,-15} {Path.GetRelativePath(folder, path)}{match}");
            }
        }

        var already = counts.GetValueOrDefault(MatchKind.Name) + counts.GetValueOrDefault(MatchKind.Fingerprint);
        output.WriteLine();
        output.WriteLine($"{media.Count:N0} photos and videos in {folder}:");
        output.WriteLine($"  {already:N0} already in the library ({counts.GetValueOrDefault(MatchKind.Name):N0} " +
                         $"by name, {counts.GetValueOrDefault(MatchKind.Fingerprint):N0} by content)");
        output.WriteLine($"  {counts.GetValueOrDefault(MatchKind.Probable):N0} probably in the library");
        output.WriteLine($"  {counts.GetValueOrDefault(MatchKind.New):N0} new, {newWithoutCamera:N0} of them with " +
                         "no camera make or model");

        if (files.Count > media.Count)
        {
            output.WriteLine($"  {files.Count - media.Count:N0} other files left out (not photos or videos)");
        }

        return 0;
    }
}
