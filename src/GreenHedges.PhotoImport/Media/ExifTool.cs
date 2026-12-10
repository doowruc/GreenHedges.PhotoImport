using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GreenHedges.PhotoImport.Media;

/// <summary>What exiftool says about a source file. <see cref="Taken"/> is as the camera recorded it (local time).</summary>
/// <param name="ContentIdentifier">
/// Apple's identifier shared by a Live Photo's picture (in its maker notes) and its video (a Keys tag).
/// </param>
internal sealed record SourceMetadata(
    string Path,
    string? Make,
    string? Model,
    DateTime? Taken,
    string? ContentIdentifier = null)
{
    public bool HasCamera => !string.IsNullOrWhiteSpace(Make) || !string.IsNullOrWhiteSpace(Model);
}

/// <summary>How a <see cref="ExifTool.Shift"/> went: files changed, and exiftool's complaints about the rest.</summary>
internal sealed record ShiftResult(int Updated, IReadOnlyList<string> Problems);

internal sealed class ExifToolException(string message) : Exception(message);

/// <summary>Runs exiftool, given the files in a list so that it starts once per batch, not once per file.</summary>
internal sealed partial class ExifTool(string command)
{
    private const string DateFormat = "yyyy-MM-ddTHH:mm:ss";

    public static ExifTool FromEnvironment() =>
        new(Environment.GetEnvironmentVariable("EXIFTOOL") is { Length: > 0 } command ? command : "exiftool");

    /// <summary>
    /// The make, model, date taken and Live Photo content identifier of each file, keyed by path. Reads only.
    /// </summary>
    /// <remarks>
    /// <para>The date taken, for photos: <c>DateTimeOriginal</c>. For videos: <c>Keys:CreationDate</c> (iPhones,
    /// local time), then <c>QuickTime:CreateDate</c> (cameras write local time; phones without the Keys date write
    /// UTC), then <c>DateTimeOriginal</c>. Videos' QuickTime dates come first because they're what
    /// <see cref="Shift"/> can change: exiftool can't write the EXIF block some cameras (Panasonic) put in MP4s.</para>
    /// <para>Never with <c>-fast</c>: it stops before an iPhone video's metadata, which is at the end of the file.</para>
    /// </remarks>
    public IReadOnlyDictionary<string, SourceMetadata> Read(IReadOnlyCollection<string> paths)
    {
        var result = new Dictionary<string, SourceMetadata>(StringComparer.Ordinal);

        if (paths.Count == 0)
        {
            return result;
        }

        var (exitCode, output, errors) = Run(
            ["-json", "-quiet", "-quiet", "-dateFormat", "%Y-%m-%dT%H:%M:%S",
             "-Make", "-Model", "-DateTimeOriginal", "-Keys:CreationDate", "-QuickTime:CreateDate",
             "-ContentIdentifier"],
            paths);

        // exiftool exits 1 when some files couldn't be read but still reports the rest.
        if (string.IsNullOrWhiteSpace(output))
        {
            return exitCode == 0 ? result : throw new ExifToolException($"exiftool failed: {errors.Trim()}");
        }

        using var json = JsonDocument.Parse(output);

        foreach (var file in json.RootElement.EnumerateArray())
        {
            var path = Text(file, "SourceFile")!;
            var original = Date(file, "DateTimeOriginal");
            var keys = Date(file, "CreationDate");
            var quickTime = Date(file, "CreateDate");
            var taken = MediaFiles.IsVideo(path) ? keys ?? quickTime ?? original : original ?? keys ?? quickTime;
            result[path] = new SourceMetadata(path, Text(file, "Make"), Text(file, "Model"), taken,
                Text(file, "ContentIdentifier"));
        }

        return result;
    }

    /// <summary>
    /// Shifts the dates in files' metadata: for photos <c>AllDates</c> (EXIF <c>DateTimeOriginal</c>,
    /// <c>CreateDate</c>, <c>ModifyDate</c>), for videos every QuickTime date (including the iPhone's
    /// <c>Keys:CreationDate</c> and the track dates). GPS times (UTC) and time zone offsets are left alone. Rewrites the
    /// files in place: only for staging.
    /// </summary>
    public ShiftResult Shift(IReadOnlyCollection<string> paths, TimeSpan offset)
    {
        var direction = offset < TimeSpan.Zero ? "-=" : "+=";
        var size = offset.Duration();
        var amount = $"0:0:0 {(int)size.TotalHours}:{size.Minutes}:0";
        var updated = 0;
        var problems = new List<string>();

        foreach (var (tag, files) in (ReadOnlySpan<(string, string[])>)
                 [
                     ("AllDates", paths.Where(p => !MediaFiles.IsVideo(p)).ToArray()),
                     ("QuickTime:Time:All", paths.Where(MediaFiles.IsVideo).ToArray()),
                 ])
        {
            if (files.Length == 0)
            {
                continue;
            }

            var (_, output, errors) = Run(["-overwrite_original", $"-{tag}{direction}{amount}"], files);
            updated += UpdatedCount().Match(output) is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0;
            // Cameras write unset dates as 0000:00:00 00:00:00, which exiftool won't shift and says so: not a problem.
            problems.AddRange(errors.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(e => !e.Contains("Can't shift from year 0000", StringComparison.Ordinal)));
        }

        return new ShiftResult(updated, problems);
    }

    private (int ExitCode, string Output, string Errors) Run(string[] arguments, IEnumerable<string> paths)
    {
        var argumentFile = Path.GetTempFileName();

        try
        {
            File.WriteAllLines(argumentFile, paths);

            var start = new ProcessStartInfo(command)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };

            foreach (var argument in (string[])[.. arguments, "-@", argumentFile])
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start) ?? throw new ExifToolException($"Couldn't start {command}.");
            var errors = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return (process.ExitCode, output, errors.Result);
        }
        catch (Win32Exception)
        {
            throw new ExifToolException(
                $"Couldn't run {command}: install ExifTool (brew install exiftool), or set EXIFTOOL to its path.");
        }
        finally
        {
            File.Delete(argumentFile);
        }
    }

    private static string? Text(JsonElement file, string name) =>
        file.TryGetProperty(name, out var value) && value.ToString() is { Length: > 0 } text ? text.Trim() : null;

    // Dates exiftool couldn't format (0000:00:00 00:00:00, say) come through as they are, and don't parse.
    private static DateTime? Date(JsonElement file, string name) =>
        Text(file, name) is { } text &&
        DateTime.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;

    [GeneratedRegex(@"(\d+) (?:image )?files? updated")]
    private static partial Regex UpdatedCount();
}
