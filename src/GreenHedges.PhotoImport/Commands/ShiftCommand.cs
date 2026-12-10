using System.Globalization;
using System.Text.RegularExpressions;
using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Commands;

/// <summary>
/// <c>photo-import shift &lt;±h[:mm]&gt; &lt;path...&gt;</c>: moves the date taken of staged photos and videos by
/// hours and minutes, for a camera whose clock was on the wrong time zone. The paths (files or folders in staging)
/// are required, since staging can hold several cameras' files and only one may be wrong. Run <c>rename</c>
/// afterwards for the names and file dates.
/// </summary>
internal static partial class ShiftCommand
{
    public static int Run(Settings settings, string offsetText, IReadOnlyList<string> paths, ExifTool exifTool,
        TextWriter output, TextWriter error)
    {
        if (ParseOffset(offsetText) is not { } offset)
        {
            error.WriteLine($"{offsetText} isn't a shift: give +h, -h, +h:mm or -h:mm (e.g. +1, -5:30), up to 48 hours.");
            return 1;
        }

        var files = Staging.Files(settings, paths, error);

        if (files is null)
        {
            return 1;
        }

        if (files.Count == 0)
        {
            output.WriteLine("No photos or videos there.");
            return 0;
        }

        var before = exifTool.Read([files[0]]).GetValueOrDefault(files[0])?.Taken;
        var result = exifTool.Shift(files, offset);
        var after = exifTool.Read([files[0]]).GetValueOrDefault(files[0])?.Taken;

        output.WriteLine($"{result.Updated:N0} of {files.Count:N0} photos and videos shifted {offsetText}.");

        if (before is not null && after is not null)
        {
            output.WriteLine($"  e.g. {Path.GetFileName(files[0])}: {before:yyyy-MM-dd HH:mm:ss} -> {after:yyyy-MM-dd HH:mm:ss}");
        }

        foreach (var problem in result.Problems)
        {
            error.WriteLine($"  {problem}");
        }

        output.WriteLine("Now run photo-import rename, for the names and file dates.");
        return result.Updated == files.Count ? 0 : 1;
    }

    /// <summary>+h, -h, +h:mm or -h:mm, not zero, at most 48 hours.</summary>
    public static TimeSpan? ParseOffset(string text)
    {
        var match = OffsetPattern().Match(text);

        if (!match.Success)
        {
            return null;
        }

        var hours = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        var minutes = match.Groups[3].Success ? int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture) : 0;
        var offset = new TimeSpan(hours, minutes, 0);

        if (minutes > 59 || offset == TimeSpan.Zero || offset > TimeSpan.FromHours(48))
        {
            return null;
        }

        return match.Groups[1].Value == "-" ? -offset : offset;
    }

    [GeneratedRegex(@"^([+-])(\d{1,2})(?::(\d{2}))?$")]
    private static partial Regex OffsetPattern();
}
