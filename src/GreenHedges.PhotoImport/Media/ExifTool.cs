using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace GreenHedges.PhotoImport.Media;

/// <summary>What exiftool says about a source file. <see cref="Taken"/> is as the camera recorded it (local time).</summary>
internal sealed record SourceMetadata(string Path, string? Make, string? Model, DateTime? Taken)
{
    public bool HasCamera => !string.IsNullOrWhiteSpace(Make) || !string.IsNullOrWhiteSpace(Model);
}

internal sealed class ExifToolException(string message) : Exception(message);

/// <summary>Runs exiftool to read metadata. Reading only: nothing here writes to a file.</summary>
internal sealed class ExifTool(string command)
{
    private const string DateFormat = "yyyy-MM-ddTHH:mm:ss";

    public static ExifTool FromEnvironment() =>
        new(Environment.GetEnvironmentVariable("EXIFTOOL") is { Length: > 0 } command ? command : "exiftool");

    /// <summary>
    /// The make, model and date taken of each file, keyed by path. The date taken is the first there of
    /// <c>DateTimeOriginal</c> (photos, some cameras' videos), <c>Keys:CreationDate</c> (iPhone videos, local time)
    /// and <c>QuickTime:CreateDate</c> (other videos; UTC by the standard, though some cameras write local time).
    /// </summary>
    /// <remarks>Never with <c>-fast</c>: it stops before an iPhone video's metadata, which is at the end of the file.</remarks>
    public IReadOnlyDictionary<string, SourceMetadata> Read(IReadOnlyCollection<string> paths)
    {
        var result = new Dictionary<string, SourceMetadata>(StringComparer.Ordinal);

        if (paths.Count == 0)
        {
            return result;
        }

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

            foreach (var argument in (string[])
                     [
                         "-json", "-quiet", "-quiet", "-dateFormat", "%Y-%m-%dT%H:%M:%S",
                         "-Make", "-Model", "-DateTimeOriginal", "-Keys:CreationDate", "-QuickTime:CreateDate",
                         "-@", argumentFile,
                     ])
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start) ?? throw new ExifToolException($"Couldn't start {command}.");
            var errors = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();

            // exiftool exits 1 when some files couldn't be read but still reports the rest.
            if (string.IsNullOrWhiteSpace(output))
            {
                if (process.ExitCode != 0)
                {
                    throw new ExifToolException($"exiftool failed: {errors.Result.Trim()}");
                }

                return result;
            }

            using var json = JsonDocument.Parse(output);

            foreach (var file in json.RootElement.EnumerateArray())
            {
                var path = Text(file, "SourceFile")!;
                var taken = Date(file, "DateTimeOriginal") ?? Date(file, "CreationDate") ?? Date(file, "CreateDate");
                result[path] = new SourceMetadata(path, Text(file, "Make"), Text(file, "Model"), taken);
            }

            return result;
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
}
