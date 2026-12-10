namespace GreenHedges.PhotoImport.Media;

/// <summary>Which files are photos or videos, and finding them in a folder.</summary>
internal static class MediaFiles
{
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        // Photos
        ".jpg", ".jpeg", ".heic", ".heif", ".png", ".gif", ".tif", ".tiff", ".webp", ".bmp", ".psd",
        // RAW
        ".dng", ".nef", ".rw2", ".orf", ".cr2", ".cr3", ".arw", ".raf",
        // Videos
        ".mov", ".mp4", ".m4v", ".3gp", ".avi", ".mts", ".m2ts", ".mpg", ".mpeg", ".wmv", ".mkv",
    };

    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mov", ".mp4", ".m4v", ".3gp", ".avi", ".mts", ".m2ts", ".mpg", ".mpeg", ".wmv", ".mkv",
    };

    private static readonly EnumerationOptions Recursive = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        // Hidden covers names starting with a dot on the Mac (.DS_Store, ._ files, .picasa.ini, dot folders).
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        MatchType = MatchType.Simple,
    };

    /// <summary>A photo or video, by its extension; sidecars (.xmp, .aae), thumbnails and hidden files are not.</summary>
    public static bool IsMedia(string fileName) =>
        !fileName.StartsWith('.') && Extensions.Contains(Path.GetExtension(fileName));

    public static bool IsVideo(string fileName) => VideoExtensions.Contains(Path.GetExtension(fileName));

    /// <summary>One spelling per format, so that IMG_1.JPEG and IMG_1.jpg compare equal.</summary>
    public static string NormaliseExtension(string extension) => extension.ToLowerInvariant() switch
    {
        ".jpeg" => ".jpg",
        ".heif" => ".heic",
        ".tiff" => ".tif",
        var other => other,
    };

    /// <summary>Every file under a folder, at any depth, skipping hidden and system files and folders.</summary>
    public static IEnumerable<FileInfo> EnumerateAll(string folder) =>
        new DirectoryInfo(folder).EnumerateFiles("*", Recursive);
}
