using GreenHedges.PhotoImport.Matching;
using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Commands;

/// <summary>
/// <c>photo-import pull &lt;source&gt;</c>: copies the photos and videos the library doesn't have from a source
/// folder (a camera card, an export from a phone) into staging, sorted for a look: no camera make or model into
/// <c>NoCamera/</c>, probably in the library into <c>Probably/</c>, the rest into staging itself. Only reads the
/// source and the library; staging is the only place it writes.
/// </summary>
/// <remarks>
/// Files are copied flat (a card's DCIM subfolders aren't kept), keeping their names and last-write times. A copy
/// goes to a temporary name first and is checked for size, so a stopped pull leaves no half file behind. Running
/// it again copies nothing twice: anything whose fingerprint is already in staging is skipped, and so is a second
/// copy of the same picture in the source.
/// </remarks>
internal sealed class CopyFailedException(string message) : Exception(message);

internal static class PullCommand
{
    public const string NoCameraFolder = "NoCamera";
    public const string ProbablyFolder = "Probably";
    private const string PartialSuffix = ".partial";

    /// <param name="copiedFiles">If given, where each copy went is added to it.</param>
    public static int Run(Settings settings, string source, ExifTool exifTool, TextWriter output, TextWriter error,
        ICollection<string>? copiedFiles = null)
    {
        if (!Directory.Exists(source))
        {
            error.WriteLine(File.Exists(source) ? $"{source} isn't a folder." : $"{source} isn't there.");
            return 1;
        }

        if (Settings.IsWithin(source, settings.StagingPath) || Settings.IsWithin(settings.StagingPath, source))
        {
            error.WriteLine($"{source} and staging ({settings.StagingPath}) must not be inside each other.");
            return 1;
        }

        var matcher = SourceScanner.LoadMatcher(settings);
        Directory.CreateDirectory(settings.StagingPath);

        // Half copies left by a pull that was stopped.
        foreach (var partial in MediaFiles.EnumerateAll(settings.StagingPath).Where(f => f.Name.EndsWith(PartialSuffix)))
        {
            partial.Delete();
        }

        var staged = MediaFiles.EnumerateAll(settings.StagingPath)
            .Where(f => MediaFiles.IsMedia(f.Name))
            .Select(f => Fingerprint.Compute(f.FullName))
            .ToHashSet(StringComparer.Ordinal);

        var scan = SourceScanner.Scan(source, matcher, exifTool);
        var copiedNow = new HashSet<string>(StringComparer.Ordinal);
        var inLibrary = 0;
        var alreadyStaged = 0;
        var duplicates = 0;
        var copied = new Dictionary<string, int>(StringComparer.Ordinal);
        string? failure = null;
        var renamed = new List<string>();

        foreach (var file in scan.Media)
        {
            if (file.InLibrary)
            {
                inLibrary++;
                continue;
            }

            if (staged.Contains(file.Fingerprint))
            {
                alreadyStaged++;
                continue;
            }

            // The same picture twice in the source (a phone keeps every save of an image, under new names).
            if (!copiedNow.Add(file.Fingerprint))
            {
                duplicates++;
                continue;
            }

            var folder = file.Match.Kind == MatchKind.Probable ? ProbablyFolder
                : file.NoCamera ? NoCameraFolder
                : "";
            string destination;

            try
            {
                destination = Copy(file.Path, Path.Combine(settings.StagingPath, folder));
            }
            catch (CopyFailedException e)
            {
                failure = e.Message;
                break;
            }

            copied[folder] = copied.GetValueOrDefault(folder) + 1;
            copiedFiles?.Add(destination);

            if (Path.GetFileName(destination) != Path.GetFileName(file.Path))
            {
                renamed.Add($"{Path.GetRelativePath(source, file.Path)} -> {Path.GetRelativePath(settings.StagingPath, destination)}");
            }
        }

        output.WriteLine($"{scan.Media.Count:N0} photos and videos in {source}:");
        output.WriteLine($"  {inLibrary:N0} already in the library, left");
        output.WriteLine($"  {alreadyStaged:N0} already in staging, left");

        if (duplicates > 0)
        {
            output.WriteLine($"  {duplicates:N0} the same as another file in {source}, left");
        }

        output.WriteLine($"  {copied.Values.Sum():N0} copied to {settings.StagingPath}: " +
                         $"{copied.GetValueOrDefault(""):N0} new, " +
                         $"{copied.GetValueOrDefault(NoCameraFolder):N0} with no camera ({NoCameraFolder}/), " +
                         $"{copied.GetValueOrDefault(ProbablyFolder):N0} probably in the library ({ProbablyFolder}/)");

        if (renamed.Count > 0)
        {
            output.WriteLine($"  {renamed.Count:N0} renamed, as staging already had a file of that name:");
            renamed.ForEach(r => output.WriteLine($"    {r}"));
        }

        if (failure is not null)
        {
            error.WriteLine($"Stopped: {failure}");
            return 1;
        }

        return 0;
    }

    /// <summary>Copies a file into a folder under a name not yet used there, and returns where it went.</summary>
    /// <exception cref="CopyFailedException">The copy couldn't be made; no half copy is left behind.</exception>
    private static string Copy(string path, string folder)
    {
        var destination = Path.Combine(folder, Path.GetFileName(path));
        var partial = destination + PartialSuffix;

        try
        {
            Directory.CreateDirectory(folder);
            destination = FreeName(folder, Path.GetFileNameWithoutExtension(path), Path.GetExtension(path));
            partial = destination + PartialSuffix;

            File.Copy(path, partial, overwrite: true);

            var original = new FileInfo(path);
            if (new FileInfo(partial).Length != original.Length)
            {
                throw new IOException("the copy came out the wrong size.");
            }

            File.SetLastWriteTimeUtc(partial, original.LastWriteTimeUtc);
            File.Move(partial, destination);
            return destination;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            try
            {
                File.Delete(partial);
            }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
                // Couldn't write there in the first place, most likely: nothing to clear away.
            }

            throw new CopyFailedException(
                $"Couldn't copy {path} to {destination}: {e.Message} If writing there is blocked (an antivirus, or " +
                "macOS's Files and Folders privacy settings), allow it and pull again: what's copied already is kept.");
        }
    }

    private static string FreeName(string folder, string name, string extension)
    {
        var candidate = Path.Combine(folder, name + extension);

        for (var n = 2; File.Exists(candidate); n++)
        {
            candidate = Path.Combine(folder, $"{name}_{n}{extension}");
        }

        return candidate;
    }
}
