using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Commands;

/// <summary>Finding the files in staging that <c>rename</c> and <c>shift</c> may change: nowhere else.</summary>
internal static class Staging
{
    /// <summary>
    /// The photos and videos at the paths given (files, or folders at any depth), all of which must be in staging.
    /// <c>NoCamera/</c> is left out of a folder unless the folder is in it: those files are for the bin.
    /// </summary>
    /// <returns>Null, with the reason written to <paramref name="error"/>, if a path isn't there or not in staging.</returns>
    public static List<string>? Files(Settings settings, IEnumerable<string> paths, TextWriter error)
    {
        var noCamera = Path.Combine(settings.StagingPath, PullCommand.NoCameraFolder);
        var files = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var path in paths.Select(Path.GetFullPath))
        {
            if (!Settings.IsWithin(path, settings.StagingPath))
            {
                error.WriteLine($"{path} isn't in staging ({settings.StagingPath}): only staging is changed.");
                return null;
            }

            if (File.Exists(path))
            {
                files.Add(path);
            }
            else if (Directory.Exists(path))
            {
                var skipNoCamera = !Settings.IsWithin(path, noCamera);
                files.UnionWith(MediaFiles.EnumerateAll(path)
                    .Where(f => MediaFiles.IsMedia(f.Name))
                    .Select(f => f.FullName)
                    .Where(f => !(skipNoCamera && Settings.IsWithin(f, noCamera))));
            }
            else
            {
                error.WriteLine($"{path} isn't there.");
                return null;
            }
        }

        return files.Where(f => MediaFiles.IsMedia(Path.GetFileName(f))).ToList();
    }
}
