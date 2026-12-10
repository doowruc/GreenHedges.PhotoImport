using GreenHedges.PhotoImport.Commands;
using GreenHedges.PhotoImport.Library;
using GreenHedges.PhotoImport.Matching;
using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport;

/// <summary>The command line: picks the command from the arguments and runs it.</summary>
internal static class Cli
{
    private const string Usage = """
        Usage: photo-import <command>

        Commands:
          import <folder> [--shift ±h[:mm]]
                                  The usual sequence: index, pull, shift what was copied (if asked), rename,
                                  pair; then what's left to look at
          index                   Update the index of what's in the library (its folders are only read)
          check <folder> [--all]  Say what in a folder is already in the library; copies and changes nothing
                                  (--all lists every file, not just the new and the probable)
          pull <folder>           Copy what the library doesn't have from a folder into staging: no camera
                                  make or model to NoCamera/, probably in the library to Probably/
          shift <±h[:mm]> <path...>
                                  Shift the date taken of staged files (or folders of them) for a camera
                                  clock on the wrong time zone, e.g. shift -1 ~/Pictures/Process/P1000123.JPG
          rename [path...]        Rename staged files to yyyymmdd-hhmmss-model-(original).ext and set their
                                  file dates to the date taken (all of staging but NoCamera/ by default)
          pair [path...]          Keep each Live Photo's video beside its picture and move other videos to
                                  Videos/ (all of staging but NoCamera/ by default)

        Settings: ~/.config/photo-import/config.env, or the file PHOTO_IMPORT_CONFIG names
        (template: config.env.example in the repository).
        """;

    /// <returns>
    /// The exit code: 0 for success or help; 1 for a missing or unknown command, bad settings or a failure.
    /// </returns>
    public static int Run(string[] args, TextWriter output, TextWriter error, string? configPath = null,
        ExifTool? exifTool = null)
    {
        if (args is [] or ["help" or "--help" or "-h"])
        {
            (args is [] ? error : output).WriteLine(Usage);
            return args is [] ? 1 : 0;
        }

        try
        {
            switch (args)
            {
                case ["index"]:
                    return IndexCommand.Run(LoadSettings(), output, error);

                case ["check", var folder, .. var options] when options is [] or ["--all"]:
                    return CheckCommand.Run(LoadSettings(), Path.GetFullPath(folder), options is ["--all"],
                        exifTool ?? ExifTool.FromEnvironment(), output, error);

                case ["import", var importSource]:
                    return ImportCommand.Run(LoadSettings(), Path.GetFullPath(importSource), null,
                        exifTool ?? ExifTool.FromEnvironment(), output, error);

                case ["import", var importSource, "--shift", var importShift]:
                    return ImportCommand.Run(LoadSettings(), Path.GetFullPath(importSource), importShift,
                        exifTool ?? ExifTool.FromEnvironment(), output, error);

                case ["pull", var source]:
                    return PullCommand.Run(LoadSettings(), Path.GetFullPath(source), exifTool ?? ExifTool.FromEnvironment(),
                        output, error);

                case ["shift", var offset, _, ..]:
                    return ShiftCommand.Run(LoadSettings(), offset, args[2..], exifTool ?? ExifTool.FromEnvironment(),
                        output, error);

                case ["rename", .. var paths]:
                    return RenameCommand.Run(LoadSettings(), paths, exifTool ?? ExifTool.FromEnvironment(), output, error);

                case ["pair", .. var pairPaths]:
                    return PairCommand.Run(LoadSettings(), pairPaths, exifTool ?? ExifTool.FromEnvironment(), output,
                        error);

                case ["import" or "index" or "check" or "pull" or "shift", ..]:
                    error.WriteLine($"Wrong arguments for {args[0]}.");
                    error.WriteLine(Usage);
                    return 1;

                default:
                    error.WriteLine($"Unknown command: {args[0]}");
                    error.WriteLine(Usage);
                    return 1;
            }
        }
        catch (Exception e) when (e is SettingsException or IndexException or IndexEmptyException or ExifToolException)
        {
            error.WriteLine(e.Message);
            return 1;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A file that couldn't be read, moved or written (permissions, an antivirus, a share gone): say so plainly.
            error.WriteLine($"Stopped: {e.Message}");
            return 1;
        }

        Settings LoadSettings() => Settings.Load(configPath ?? Settings.DefaultConfigPath);
    }
}
