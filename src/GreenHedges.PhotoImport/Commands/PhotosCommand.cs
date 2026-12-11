using GreenHedges.PhotoImport.Library;
using GreenHedges.PhotoImport.Matching;
using GreenHedges.PhotoImport.Media;
using GreenHedges.PhotoImport.Photos;

namespace GreenHedges.PhotoImport.Commands;

/// <summary>
/// <c>photo-import photos [--list] [--album &lt;name&gt;]</c>: what the Mac's Photos library (iCloud Photos, originals
/// downloaded or not) has that the library of folders doesn't, by original name and date taken, by month. With
/// <c>--album</c>, puts the missing items in a new album, to export with File → Export → Export Unmodified Original and
/// import. Reads the index and Photos; the only change it can make is that album.
/// </summary>
internal static class PhotosCommand
{
    public static int Run(Settings settings, bool list, string? album, IPhotosLibrary photos, TextWriter output,
        TextWriter error)
    {
        List<LibraryEntry> library;
        using (var index = LibraryIndex.Open(settings.IndexPath))
        {
            library = index.All();
        }

        if (library.Count == 0)
        {
            throw new IndexEmptyException();
        }

        if (album is not null && photos.AlbumExists(album))
        {
            error.WriteLine($"Photos already has an album called \"{album}\": give another name, or delete that one.");
            return 1;
        }

        var items = photos.Items();
        var compared = PhotosComparison.Compare(items, library);
        var counts = compared.CountBy(c => c.Match).ToDictionary();
        var missing = compared.Where(c => c.Match == PhotosMatch.Missing).Select(c => c.Item)
            .OrderBy(i => i.Taken ?? DateTime.MinValue).ThenBy(i => i.FileName, StringComparer.Ordinal).ToList();

        output.WriteLine($"{items.Count:N0} items in Photos:");
        output.WriteLine($"  {counts.GetValueOrDefault(PhotosMatch.InLibrary):N0} in the library (same original name and time)");
        output.WriteLine($"  {counts.GetValueOrDefault(PhotosMatch.InLibraryOtherTimeZone):N0} in the library, taken in " +
                         "another time zone (same original name, whole hours apart)");
        output.WriteLine($"  {counts.GetValueOrDefault(PhotosMatch.Unclear):N0} unclear (same original name within a day)");
        output.WriteLine($"  {missing.Count:N0} not found ({Gigabytes(missing.Sum(i => i.Size))}): by name, so some may be " +
                         "filed under other names; import checks by content");

        if (missing.Count > 0)
        {
            output.WriteLine();
            output.WriteLine("Not found, by month taken:");
            output.WriteLine("  Month    Items  Videos      Size");

            foreach (var month in missing.GroupBy(i => i.Taken?.ToString("yyyy-MM") ?? "no date"))
            {
                output.WriteLine($"  {month.Key,-7}  {month.Count(),5:N0}  {month.Count(i => MediaFiles.IsVideo(i.FileName)),6:N0}  " +
                                 $"{Gigabytes(month.Sum(i => i.Size)),8}");
            }
        }

        if (list)
        {
            output.WriteLine();
            foreach (var item in missing)
            {
                output.WriteLine($"  {item.Taken?.ToString("yyyy-MM-dd HH:mm:ss") ?? "no date            "}  {item.FileName}");
            }
        }

        var unclear = compared.Where(c => c.Match == PhotosMatch.Unclear).Select(c => c.Item).ToList();

        if (unclear.Count > 0)
        {
            output.WriteLine();
            output.WriteLine("Unclear (same original name, but not within 2 seconds or by the hour):");
            unclear.ForEach(i => output.WriteLine($"  {i.Taken:yyyy-MM-dd HH:mm:ss}  {i.FileName}"));
        }

        if (album is not null && missing.Count > 0)
        {
            var added = photos.MakeAlbum(album, missing.Select(i => i.Id).ToList());
            output.WriteLine();
            output.WriteLine($"Album \"{album}\" made in Photos with {added:N0} items. Export them with File → Export → " +
                             "Export Unmodified Original into a folder, then import that folder.");
        }

        return 0;
    }

    private static string Gigabytes(long bytes) => $"{bytes / 1e9:0.00} GB";
}
