using GreenHedges.PhotoImport.Library;
using GreenHedges.PhotoImport.Matching;

namespace GreenHedges.PhotoImport.Commands;

/// <summary>
/// <c>photo-import pair [path...]</c>: keeps each Live Photo's video beside its picture (moving it to the picture's
/// folder if they've been parted), and moves videos of their own to <c>Videos/</c>. A Live Photo video whose
/// picture is already in the library is left where it is and reported, with the picture's place, for filing beside
/// it. All of staging but <c>NoCamera/</c> by default. Names are left alone; running it again changes nothing.
/// </summary>
internal static class PairCommand
{
    public const string VideosFolder = "Videos";

    public static int Run(Settings settings, IReadOnlyList<string> paths, Media.ExifTool exifTool, TextWriter output,
        TextWriter error)
    {
        if (!Directory.Exists(settings.StagingPath))
        {
            error.WriteLine($"Staging ({settings.StagingPath}) isn't there: pull something first.");
            return 1;
        }

        var files = Staging.Files(settings, paths.Count == 0 ? [settings.StagingPath] : paths, error);

        if (files is null)
        {
            return 1;
        }

        List<LibraryEntry> library;

        using (var index = LibraryIndex.Open(settings.IndexPath))
        {
            library = index.All();
        }

        if (library.Count == 0)
        {
            error.WriteLine("The index is empty: run photo-import index first.");
            return 1;
        }

        var metadata = exifTool.Read(files);
        var pairings = LivePhotos.Pair(
            files.Select(f => metadata.GetValueOrDefault(f) ?? new Media.SourceMetadata(f, null, null, null)).ToList(),
            library);

        var videos = Path.Combine(settings.StagingPath, VideosFolder);
        var together = 0;
        var movedToPicture = 0;
        var toVideos = 0;
        var inLibrary = new List<string>();
        var leftAlone = new List<string>();

        foreach (var pairing in pairings)
        {
            var relative = Path.GetRelativePath(settings.StagingPath, pairing.Video);

            switch (pairing.Kind)
            {
                case VideoKind.LivePhoto:
                    var pictureFolder = Path.GetDirectoryName(pairing.Partner)!;

                    if (Path.GetDirectoryName(pairing.Video) == pictureFolder)
                    {
                        together++;
                    }
                    else if (Move(pairing.Video, pictureFolder, leftAlone, settings))
                    {
                        movedToPicture++;
                    }

                    break;

                case VideoKind.PictureInLibrary:
                    inLibrary.Add($"{relative}: its picture is {pairing.Partner}");
                    break;

                case VideoKind.Standalone when !Settings.IsWithin(pairing.Video, videos):
                    if (Move(pairing.Video, videos, leftAlone, settings))
                    {
                        toVideos++;
                    }

                    break;
            }
        }

        output.WriteLine($"{pairings.Count:N0} videos: {together:N0} Live Photos beside their picture, " +
                         $"{movedToPicture:N0} moved to their picture, {toVideos:N0} of their own moved to {VideosFolder}/");

        if (inLibrary.Count > 0)
        {
            output.WriteLine($"{inLibrary.Count:N0} Live Photo videos whose picture is already in the library " +
                             "(left where they are; file each beside its picture):");
            inLibrary.ForEach(l => output.WriteLine($"  {l}"));
        }

        if (leftAlone.Count > 0)
        {
            output.WriteLine($"{leftAlone.Count:N0} left where they are, as the name was taken:");
            leftAlone.ForEach(l => output.WriteLine($"  {l}"));
        }

        return 0;
    }

    private static bool Move(string path, string folder, List<string> leftAlone, Settings settings)
    {
        var destination = Path.Combine(folder, Path.GetFileName(path));

        if (File.Exists(destination))
        {
            leftAlone.Add($"{Path.GetRelativePath(settings.StagingPath, path)} -> " +
                          Path.GetRelativePath(settings.StagingPath, destination));
            return false;
        }

        Directory.CreateDirectory(folder);
        File.Move(path, destination);
        return true;
    }
}
