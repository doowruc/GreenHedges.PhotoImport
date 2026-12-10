using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Commands;

/// <summary>
/// <c>photo-import import &lt;folder&gt;... [--shift ±h[:mm]]</c>: the usual sequence in one go. Brings the index up
/// to date once (so anything filed since the last import counts), pulls from each folder in turn, shifts what was
/// just copied (if asked, for one folder only; not <c>NoCamera/</c>), then renames and pairs all of staging but
/// <c>NoCamera/</c>. Stops at the first step that fails. Leaves the judgement to a person: what's in <c>NoCamera/</c>, <c>Probably/</c> and <c>NoDate/</c>,
/// and where everything is filed.
/// </summary>
internal static class ImportCommand
{
    public static int Run(Settings settings, IReadOnlyList<string> sources, string? shift, ExifTool exifTool,
        TextWriter output, TextWriter error)
    {
        if (shift is not null && ShiftCommand.ParseOffset(shift) is null)
        {
            error.WriteLine($"{shift} isn't a shift: give +h, -h, +h:mm or -h:mm (e.g. +1, -5:30), up to 48 hours.");
            return 1;
        }

        var missing = sources.Where(s => !Directory.Exists(s) && !File.Exists(s)).ToList();

        if (missing.Count > 0)
        {
            missing.ForEach(m => error.WriteLine($"{m} isn't there."));
            return 1;
        }

        // A glob such as ~/Pictures/Import/* picks up files beside the folders (old scripts, notes): leave them.
        foreach (var file in sources.Where(File.Exists))
        {
            output.WriteLine($"{file} isn't a folder: left out.");
        }

        sources = sources.Where(Directory.Exists).ToList();

        if (sources.Count == 0)
        {
            error.WriteLine("No folders to import from.");
            return 1;
        }

        if (shift is not null && sources.Count > 1)
        {
            error.WriteLine("--shift is for one folder at a time: each camera's clock is wrong in its own way.");
            return 1;
        }

        Heading(output, "Index");

        if (IndexCommand.Run(settings, output, error) != 0)
        {
            error.WriteLine("Carrying on: those files are left out of the index until they can be read.");
        }

        var copied = new List<string>();

        foreach (var source in sources)
        {
            Heading(output, sources.Count == 1 ? "Pull" : $"Pull {Path.GetFileName(Path.TrimEndingDirectorySeparator(source))}");

            if (PullCommand.Run(settings, source, exifTool, output, error, copied) != 0)
            {
                return 1;
            }
        }

        if (shift is not null)
        {
            Heading(output, $"Shift {shift}");
            var noCamera = Path.Combine(settings.StagingPath, PullCommand.NoCameraFolder);
            var toShift = copied.Where(c => !Settings.IsWithin(c, noCamera)).ToList();

            if (toShift.Count == 0)
            {
                output.WriteLine("Nothing copied to shift.");
            }
            else if (ShiftCommand.Run(settings, shift, toShift, exifTool, output, error) != 0)
            {
                error.WriteLine("Stopped before renaming: see above, then run rename and pair when it's sorted.");
                return 1;
            }
        }

        Heading(output, "Rename");

        if (RenameCommand.Run(settings, [], exifTool, output, error) != 0)
        {
            return 1;
        }

        Heading(output, "Pair");

        if (PairCommand.Run(settings, [], exifTool, output, error) != 0)
        {
            return 1;
        }

        Heading(output, "Next");
        output.WriteLine($"In {settings.StagingPath}:");

        foreach (var (folder, what) in (ReadOnlySpan<(string, string)>)
                 [
                     (PullCommand.NoCameraFolder, "no camera: a look, then mostly the bin"),
                     (PullCommand.ProbablyFolder, "probably in the library already: compare, then keep or bin"),
                     (RenameCommand.NoDateFolder, "no date taken: rename by hand, or bin"),
                     (PairCommand.VideosFolder, "videos of their own"),
                 ])
        {
            var path = Path.Combine(settings.StagingPath, folder);
            var count = Directory.Exists(path) ? MediaFiles.EnumerateAll(path).Count(f => MediaFiles.IsMedia(f.Name)) : 0;

            if (count > 0)
            {
                output.WriteLine($"  {folder}/: {count:N0} ({what})");
            }
        }

        var top = Directory.EnumerateFiles(settings.StagingPath).Count(f => MediaFiles.IsMedia(Path.GetFileName(f)));
        output.WriteLine($"  {top:N0} photos and Live Photos to file");
        return 0;
    }

    private static void Heading(TextWriter output, string step)
    {
        output.WriteLine();
        output.WriteLine($"== {step}");
    }
}
