using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Commands;

/// <summary>
/// <c>photo-import rename [path...]</c>: renames staged photos and videos to
/// <c>yyyymmdd-hhmmss-model-(original name).ext</c> from their date taken, and sets their file dates (last
/// written, created) to it. All of staging by default, except <c>NoCamera/</c>. Running it again is harmless: a
/// file already named this way keeps its original name, and is renamed again only if its date taken changed (a
/// shift).
/// </summary>
internal static class RenameCommand
{
    public const string NoDateFolder = "NoDate";

    public static int Run(Settings settings, IReadOnlyList<string> paths, ExifTool exifTool, TextWriter output,
        TextWriter error)
    {
        if (!Directory.Exists(settings.StagingPath))
        {
            error.WriteLine($"Staging ({settings.StagingPath}) isn't there: pull something first.");
            return 1;
        }

        var files = Staging.Files(settings, paths.Count == 0 ? [settings.StagingPath] : paths, error);

        if (files is null)
        {
            return 1;
        }

        var metadata = exifTool.Read(files);
        var renamed = 0;
        var unchanged = 0;
        var noDate = new List<string>();
        var noCamera = new List<string>();
        var clashes = new List<string>();

        foreach (var path in files)
        {
            var name = Path.GetFileName(path);
            var relative = Path.GetRelativePath(settings.StagingPath, path);
            var meta = metadata.GetValueOrDefault(path);

            if (meta?.Taken is not { } taken)
            {
                var noDateFolder = Path.Combine(settings.StagingPath, NoDateFolder);

                if (!Settings.IsWithin(path, noDateFolder))
                {
                    Directory.CreateDirectory(noDateFolder);
                    var moved = Path.Combine(noDateFolder, name);

                    if (File.Exists(moved))
                    {
                        clashes.Add($"{relative}: no date taken, and {NoDateFolder}/ already has a {name}");
                        continue;
                    }

                    File.Move(path, moved);
                }

                noDate.Add(relative);
                continue;
            }

            if ((meta.Model ?? meta.Make) is not { } model)
            {
                noCamera.Add(relative);
                continue;
            }

            var newName = Name(taken, model, LibraryName.TryParse(name)?.OriginalName ??
                                             Path.GetFileNameWithoutExtension(name), Path.GetExtension(name));
            var destination = Path.Combine(Path.GetDirectoryName(path)!, newName);

            if (newName != name)
            {
                if (File.Exists(destination))
                {
                    clashes.Add($"{relative}: {newName} is there already");
                    continue;
                }

                File.Move(path, destination);
                renamed++;
            }
            else
            {
                unchanged++;
            }

            var local = DateTime.SpecifyKind(taken, DateTimeKind.Local);
            File.SetCreationTime(destination, local);
            File.SetLastWriteTime(destination, local);
        }

        output.WriteLine($"{files.Count:N0} photos and videos: {renamed:N0} renamed, {unchanged:N0} named " +
                         "already, all of them with their file dates set to the date taken");
        Report(output, noDate, $"with no date taken, in {NoDateFolder}/ (not renamed)");
        Report(output, noCamera, "with no camera make or model (not renamed)");
        Report(output, clashes, "left as they were");

        return 0;
    }

    /// <summary>The filed name: characters the Mac or SMB won't take in a name are made hyphens.</summary>
    public static string Name(DateTime taken, string model, string originalName, string extension)
    {
        var safeModel = string.Concat(model.Trim().Select(c => c is '/' or ':' or '\\' || char.IsControl(c) ? '-' : c));
        return $"{taken:yyyyMMdd-HHmmss}-{safeModel}-({originalName}){extension}";
    }

    private static void Report(TextWriter output, List<string> files, string what)
    {
        if (files.Count == 0)
        {
            return;
        }

        output.WriteLine($"{files.Count:N0} {what}:");
        files.ForEach(f => output.WriteLine($"  {f}"));
    }
}
