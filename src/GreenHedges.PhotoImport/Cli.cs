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
          index                   Update the index of what's in the library (its folders are only read)
          check <folder> [--all]  Say what in a folder is already in the library; copies and changes nothing
                                  (--all lists every file, not just the new and the probable)
          pull <folder>           Copy what the library doesn't have from a folder into staging: no camera
                                  make or model to NoCamera/, probably in the library to Probably/

        Planned (see PLAN.md):
          shift    Shift a batch's dates by hours or minutes
          rename   Rename and re-date staged files from their date taken
          pair     Keep each Live Photo's video beside its picture

        Settings: ~/.config/photo-import/config.env, or the file PHOTO_IMPORT_CONFIG names
        (template: config.env.example in the repository).
        """;

    private static readonly string[] Planned = ["shift", "rename", "pair"];

    /// <returns>
    /// The exit code: 0 for success or help; 1 for a missing or unknown command, bad settings or a failure; 2 for a
    /// command not built yet.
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

                case ["pull", var source]:
                    return PullCommand.Run(LoadSettings(), Path.GetFullPath(source), exifTool ?? ExifTool.FromEnvironment(),
                        output, error);

                case [var command, ..] when Planned.Contains(command):
                    error.WriteLine($"{command}: not built yet.");
                    return 2;

                case ["index" or "check" or "pull", ..]:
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

        Settings LoadSettings() => Settings.Load(configPath ?? Settings.DefaultConfigPath);
    }
}
