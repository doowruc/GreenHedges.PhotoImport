namespace GreenHedges.PhotoImport;

/// <summary>The command line: picks the command from the arguments and runs it.</summary>
internal static class Cli
{
    private const string Usage = """
        Usage: photo-import <command>

        Commands (see PLAN.md; none are built yet):
          index    List the library's shares and update the index of what's there
          pull     Copy what the library doesn't have from a source into staging
          shift    Shift a batch's dates by hours or minutes
          rename   Rename and re-date staged files from their date taken
          pair     Keep each Live Photo's video beside its picture
        """;

    private static readonly string[] Commands = ["index", "pull", "shift", "rename", "pair"];

    /// <returns>The exit code: 0 for help, 1 for a missing or unknown command, 2 for one not built yet.</returns>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args is [] or ["help" or "--help" or "-h"])
        {
            (args is [] ? error : output).WriteLine(Usage);
            return args is [] ? 1 : 0;
        }

        var command = args[0];

        if (!Commands.Contains(command))
        {
            error.WriteLine($"Unknown command: {command}");
            error.WriteLine(Usage);
            return 1;
        }

        error.WriteLine($"{command}: not built yet.");
        return 2;
    }
}
