using GreenHedges.PhotoImport.Library;
using GreenHedges.PhotoImport.Matching;
using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Tests;

public class LivePhotosTests
{
    private static readonly DateTime Taken = new(2024, 5, 29, 15, 46, 45);

    private static SourceMetadata File(string path, string? id = null, DateTime? taken = null) =>
        new(path, "Apple", "iPhone 15 Pro", taken ?? Taken, id);

    private static readonly LibraryEntry LibraryPicture = new(
        "/library/2024/20240529-154645-iPhone 15 Pro-(IMG_0001).HEIC", 1, 1, "t:x", ".heic", Taken, "iPhone 15 Pro",
        "IMG_0001");

    private static VideoPairing Single(IReadOnlyCollection<SourceMetadata> files, params LibraryEntry[] library) =>
        Assert.Single(LivePhotos.Pair(files, library));

    [Fact]
    public void Pairs_by_content_identifier_whatever_the_names_and_folders()
    {
        var pairing = Single([File("/s/a/IMG_0002.HEIC", "ID-1"), File("/s/b/IMG_0003.MOV", "ID-1")]);

        Assert.Equal(new VideoPairing("/s/b/IMG_0003.MOV", VideoKind.LivePhoto, "/s/a/IMG_0002.HEIC"), pairing);
    }

    [Fact]
    public void Without_identifiers_pairs_by_original_name_in_the_same_folder()
    {
        var pairing = Single([
            File("/s/20240529-154645-iPhone 15 Pro-(IMG_0002).HEIC"),
            File("/s/20240529-154646-iPhone 15 Pro-(IMG_0002).MOV"),
        ]);

        Assert.Equal(VideoKind.LivePhoto, pairing.Kind);
    }

    [Fact]
    public void A_video_with_an_identifier_pairs_by_name_with_a_picture_without_one()
    {
        Assert.Equal(VideoKind.LivePhoto, Single([File("/s/IMG_0002.JPG"), File("/s/IMG_0002.MOV", "ID-1")]).Kind);
    }

    [Fact]
    public void Same_name_but_different_identifiers_is_not_a_pair()
    {
        var pairing = Single([File("/s/IMG_0002.HEIC", "ID-1"), File("/s/IMG_0002.MOV", "ID-2")]);

        Assert.Equal(VideoKind.Standalone, pairing.Kind);
    }

    [Fact]
    public void Same_name_in_another_folder_is_not_a_pair()
    {
        Assert.Equal(VideoKind.Standalone, Single([File("/s/a/IMG_0002.HEIC"), File("/s/b/IMG_0002.MOV")]).Kind);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void A_picture_in_the_library_with_the_same_name_taken_within_two_seconds_is_its_picture(int seconds,
        bool inLibrary)
    {
        var kind = inLibrary ? VideoKind.PictureInLibrary : VideoKind.Standalone;
        var pairing = Single([File("/s/IMG_0001.MOV", "ID-1", Taken.AddSeconds(seconds))], LibraryPicture);

        Assert.Equal(kind, pairing.Kind);
        Assert.Equal(kind == VideoKind.PictureInLibrary ? LibraryPicture.Path : null, pairing.Partner);
    }

    [Fact]
    public void A_picture_in_staging_comes_before_one_in_the_library()
    {
        var pairing = Single([File("/s/IMG_0001.HEIC", "ID-1"), File("/s/IMG_0001.MOV", "ID-1")], LibraryPicture);

        Assert.Equal(VideoKind.LivePhoto, pairing.Kind);
    }

    [Fact]
    public void Videos_in_the_library_are_not_pictures()
    {
        var libraryVideo = LibraryPicture with { Path = "/library/x/20240529-154645-iPhone 15 Pro-(IMG_0001).MOV" };

        Assert.Equal(VideoKind.Standalone, Single([File("/s/IMG_0001.MOV")], libraryVideo).Kind);
    }

    [Fact]
    public void Pictures_are_not_reported()
    {
        Assert.Empty(LivePhotos.Pair([File("/s/IMG_0001.HEIC")], []));
    }
}
