using System.Diagnostics;
using System.Globalization;

namespace GreenHedges.PhotoImport.Photos;

/// <summary>One item in the Mac's Photos library, as Photos describes it, whether or not its original is downloaded.</summary>
/// <param name="FileName">The original file name, e.g. IMG_1234.HEIC.</param>
/// <param name="Taken">The date taken, in the Mac's time zone (Photos converts it), or null if it has none.</param>
/// <param name="Size">The original's size in bytes (its picture only, for a Live Photo).</param>
internal sealed record PhotosItem(string Id, string FileName, DateTime? Taken, long Size);

/// <summary>The Mac's Photos library: read, and an album made. Never changes, moves or deletes a photo.</summary>
internal interface IPhotosLibrary
{
    IReadOnlyList<PhotosItem> Items();

    bool AlbumExists(string name);

    /// <summary>Makes a top-level album and adds the items to it.</summary>
    /// <returns>How many items the album then holds.</returns>
    int MakeAlbum(string name, IReadOnlyCollection<string> ids);
}

internal sealed class PhotosException(string message) : Exception(message);

/// <summary>Photos through AppleScript (<c>osascript</c>). macOS asks once to let the terminal control Photos.</summary>
internal sealed class AppleScriptPhotos : IPhotosLibrary
{
    private const string ItemsScript = """
        -- Each media item's id, original file name, date taken (local wall clock) and size, tab-separated.
        on pad(n)
        	return text -2 thru -1 of ("0" & (n as integer))
        end pad
        tell application "Photos"
        	set theIds to id of every media item
        	set theNames to filename of every media item
        	set theDates to date of every media item
        	set theSizes to size of every media item
        end tell
        set out to {}
        repeat with i from 1 to count of theIds
        	set d to item i of theDates
        	if d is missing value then
        		set w to ""
        	else
        		set w to ((year of d) as text) & "-" & my pad(month of d as integer) & "-" & my pad(day of d) & "T" & my pad(hours of d) & ":" & my pad(minutes of d) & ":" & my pad(seconds of d)
        	end if
        	set end of out to (item i of theIds) & tab & (item i of theNames) & tab & w & tab & ((item i of theSizes) as text)
        end repeat
        set AppleScript's text item delimiters to linefeed
        return out as text
        """;

    private const string AlbumExistsScript = """
        on run argv
        	tell application "Photos" to return (count of (every album whose name is (item 1 of argv))) as text
        end run
        """;

    private const string MakeAlbumScript = """
        -- Makes the album named and adds the media items whose ids are in the file given, 200 at a time.
        on run argv
        	set idList to paragraphs of (read POSIX file (item 2 of argv) as «class utf8»)
        	tell application "Photos"
        		set theAlbum to make new album named (item 1 of argv)
        		set batch to {}
        		repeat with i from 1 to count of idList
        			set theId to item i of idList
        			if theId is not "" then set end of batch to media item id theId
        			if (count of batch) is 200 or i is (count of idList) then
        				if batch is not {} then add batch to theAlbum
        				set batch to {}
        			end if
        		end repeat
        		return (count of media items of theAlbum) as text
        	end tell
        end run
        """;

    public IReadOnlyList<PhotosItem> Items() =>
        Run(ItemsScript, []).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(ParseItem).ToList();

    public bool AlbumExists(string name) => Run(AlbumExistsScript, [name]).Trim() != "0";

    public int MakeAlbum(string name, IReadOnlyCollection<string> ids)
    {
        var idFile = Path.GetTempFileName();

        try
        {
            File.WriteAllLines(idFile, ids);
            return int.Parse(Run(MakeAlbumScript, [name, idFile]).Trim(), CultureInfo.InvariantCulture);
        }
        finally
        {
            File.Delete(idFile);
        }
    }

    internal static PhotosItem ParseItem(string line)
    {
        var parts = line.TrimEnd('\r').Split('\t');

        if (parts.Length != 4)
        {
            throw new PhotosException($"Photos gave an item I can't read: {line}");
        }

        DateTime? taken = DateTime.TryParseExact(parts[2], "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var t) ? t : null;
        var size = long.TryParse(parts[3], CultureInfo.InvariantCulture, out var s) ? s : 0;
        return new PhotosItem(parts[0], parts[1], taken, size);
    }

    private static string Run(string script, IReadOnlyList<string> arguments)
    {
        var scriptFile = Path.GetTempFileName();

        try
        {
            File.WriteAllText(scriptFile, script);
            var start = new ProcessStartInfo("osascript")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            start.ArgumentList.Add(scriptFile);
            foreach (var argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }

            Process process;
            try
            {
                process = Process.Start(start) ?? throw new PhotosException("Couldn't start osascript.");
            }
            catch (System.ComponentModel.Win32Exception)
            {
                throw new PhotosException("osascript isn't here: reading Photos needs a Mac.");
            }

            using (process)
            {
                var errorText = process.StandardError.ReadToEndAsync();
                var output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();

                if (process.ExitCode != 0)
                {
                    var message = errorText.Result.Trim();
                    throw new PhotosException(message.Contains("-1743", StringComparison.Ordinal)
                        ? "Photos refused: allow the terminal to control Photos in System Settings → Privacy & " +
                          "Security → Automation, then try again."
                        : $"Photos (through osascript) failed: {message}");
                }

                return output;
            }
        }
        finally
        {
            File.Delete(scriptFile);
        }
    }
}
