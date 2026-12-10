using GreenHedges.PhotoImport.Library;
using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Matching;

internal enum VideoKind
{
    /// <summary>A Live Photo's video, whose picture is in staging (<see cref="VideoPairing.Partner"/>).</summary>
    LivePhoto,

    /// <summary>A Live Photo's video whose picture is already in the library (<see cref="VideoPairing.Partner"/>).</summary>
    PictureInLibrary,

    /// <summary>A video of its own.</summary>
    Standalone,
}

internal sealed record VideoPairing(string Video, VideoKind Kind, string? Partner);

/// <summary>Tells Live Photos' videos from videos of their own.</summary>
internal static class LivePhotos
{
    /// <summary>
    /// For each video among the files: its picture, by Apple's content identifier (shared by a Live Photo's picture and
    /// video, whatever their names), else by the same original name in the same folder (so long as their content
    /// identifiers, if both have one, agree); else a picture in the library with the same original name, taken within
    /// <see cref="Matcher.NameTolerance"/> (the index has no content identifiers); else it stands alone.
    /// </summary>
    public static List<VideoPairing> Pair(IReadOnlyCollection<SourceMetadata> files, IEnumerable<LibraryEntry> library)
    {
        var pictures = files.Where(f => !MediaFiles.IsVideo(f.Path)).ToList();
        var byIdentifier = pictures
            .Where(p => p.ContentIdentifier is not null)
            .GroupBy(p => p.ContentIdentifier!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var byName = pictures.ToLookup(p => (Folder(p.Path), OriginalName(p.Path)));
        var libraryPictures = library
            .Where(e => e is { OriginalName: not null, Taken: not null } && !MediaFiles.IsVideo(e.Path))
            .ToLookup(e => e.OriginalName!.ToUpperInvariant());

        return files.Where(f => MediaFiles.IsVideo(f.Path)).Select(video =>
        {
            if (video.ContentIdentifier is { } id && byIdentifier.TryGetValue(id, out var byId))
            {
                return new VideoPairing(video.Path, VideoKind.LivePhoto, byId.Path);
            }

            if (byName[(Folder(video.Path), OriginalName(video.Path))].FirstOrDefault(p =>
                    p.ContentIdentifier is null || video.ContentIdentifier is null) is { } sameName)
            {
                return new VideoPairing(video.Path, VideoKind.LivePhoto, sameName.Path);
            }

            if (video.Taken is { } taken &&
                libraryPictures[OriginalName(video.Path)].FirstOrDefault(e =>
                    (e.Taken!.Value - taken).Duration() <= Matcher.NameTolerance) is { } inLibrary)
            {
                return new VideoPairing(video.Path, VideoKind.PictureInLibrary, inLibrary.Path);
            }

            return new VideoPairing(video.Path, VideoKind.Standalone, null);
        }).ToList();
    }

    private static string Folder(string path) => Path.GetDirectoryName(path)!;

    private static string OriginalName(string path)
    {
        var name = Path.GetFileName(path);
        return (LibraryName.TryParse(name)?.OriginalName ?? Path.GetFileNameWithoutExtension(name)).ToUpperInvariant();
    }
}
