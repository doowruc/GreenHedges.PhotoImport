using GreenHedges.PhotoImport.Matching;
using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Commands;

/// <summary>
/// <c>photo-import check &lt;folder&gt; [--all]</c>: says which photos and videos in a folder are already in the
/// library, by the index, without copying or changing anything. The same matching <c>pull</c> uses.
/// </summary>
internal static class CheckCommand
{
    public static int Run(Settings settings, string folder, bool all, ExifTool exifTool, TextWriter output,
        TextWriter error)
    {
        if (!Directory.Exists(folder))
        {
            error.WriteLine(File.Exists(folder) ? $"{folder} isn't a folder." : $"{folder} isn't there.");
            return 1;
        }

        var scan = SourceScanner.Scan(folder, SourceScanner.LoadMatcher(settings), exifTool);

        foreach (var file in scan.Media.Where(f => all || !f.InLibrary))
        {
            var label = file.Match.Kind switch
            {
                MatchKind.New when file.NoCamera => "new, no camera",
                var kind => kind.ToString().ToLowerInvariant(),
            };
            var match = file.Match.Match is null ? "" : $"  = {file.Match.Match.Path}";
            output.WriteLine($"{label,-15} {Path.GetRelativePath(folder, file.Path)}{match}");
        }

        int Count(MatchKind kind) => scan.Media.Count(f => f.Match.Kind == kind);

        output.WriteLine();
        output.WriteLine($"{scan.Media.Count:N0} photos and videos in {folder}:");
        output.WriteLine($"  {Count(MatchKind.Name) + Count(MatchKind.Fingerprint):N0} already in the library " +
                         $"({Count(MatchKind.Name):N0} by name, {Count(MatchKind.Fingerprint):N0} by content)");
        output.WriteLine($"  {Count(MatchKind.Probable):N0} probably in the library");
        output.WriteLine($"  {Count(MatchKind.New):N0} new, " +
                         $"{scan.Media.Count(f => f.Match.Kind == MatchKind.New && f.NoCamera):N0} of them with " +
                         "no camera make or model");

        if (scan.OtherFiles > 0)
        {
            output.WriteLine($"  {scan.OtherFiles:N0} other files left out (not photos or videos)");
        }

        return 0;
    }
}
