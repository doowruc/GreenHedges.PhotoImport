using GreenHedges.PhotoImport.Library;
using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Photos;

internal enum PhotosMatch
{
    /// <summary>A library file with the same original name, taken within 2 seconds.</summary>
    InLibrary,

    /// <summary>
    /// The same original name, taken a whole number of hours apart (up to 14): a photo taken abroad. The library has the
    /// camera's local time; Photos gives it in the Mac's time zone.
    /// </summary>
    InLibraryOtherTimeZone,

    /// <summary>The same original name within a day, but not by the hour: worth a look.</summary>
    Unclear,

    /// <summary>Nothing in the library by that name and time (it may still be there under another name).</summary>
    Missing,
}

/// <summary>
/// What in the Photos library isn't in the library of folders, by original name and date taken: the index's own name
/// rule, as Photos can't give the files' content without downloading them. Errs on the side of "missing": a photo filed
/// under another name counts as missing, and <c>import</c> then finds it by content.
/// </summary>
internal static class PhotosComparison
{
    private static readonly TimeSpan NameTolerance = TimeSpan.FromSeconds(2);
    private static readonly HashSet<string> StillPictures = new(StringComparer.Ordinal) { ".heic", ".jpg" };

    public static IReadOnlyList<(PhotosItem Item, PhotosMatch Match)> Compare(IEnumerable<PhotosItem> items,
        IEnumerable<LibraryEntry> library)
    {
        var byName = library
            .Where(e => e.OriginalName is not null && e.Taken is not null)
            .ToLookup(e => e.OriginalName!.ToUpperInvariant());

        return items.Select(item => (item, Match(item, byName))).ToList();
    }

    private static PhotosMatch Match(PhotosItem item, ILookup<string, LibraryEntry> byName)
    {
        if (item.Taken is not { } taken)
        {
            return PhotosMatch.Missing;
        }

        var extension = MediaFiles.NormaliseExtension(Path.GetExtension(item.FileName));
        var differences = byName[Path.GetFileNameWithoutExtension(item.FileName).ToUpperInvariant()]
            .Where(e => SameKind(extension, MediaFiles.NormaliseExtension(e.Extension)))
            .Select(e => (e.Taken!.Value - taken).Duration())
            .ToList();

        return differences.Any(d => d <= NameTolerance) ? PhotosMatch.InLibrary
            : differences.Any(ByTheHour) ? PhotosMatch.InLibraryOtherTimeZone
            : differences.Any(d => d <= TimeSpan.FromDays(1)) ? PhotosMatch.Unclear
            : PhotosMatch.Missing;
    }

    /// <summary>The same extension, or a HEIC filed as a JPEG (or the other way round), as some imports converted them.</summary>
    private static bool SameKind(string a, string b) => a == b || StillPictures.Contains(a) && StillPictures.Contains(b);

    private static bool ByTheHour(TimeSpan difference)
    {
        if (difference > TimeSpan.FromHours(14) + NameTolerance)
        {
            return false;
        }

        var offHour = TimeSpan.FromTicks(difference.Ticks % TimeSpan.TicksPerHour);
        return offHour <= NameTolerance || TimeSpan.FromHours(1) - offHour <= NameTolerance;
    }
}
