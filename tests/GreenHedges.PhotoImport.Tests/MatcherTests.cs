using GreenHedges.PhotoImport.Library;
using GreenHedges.PhotoImport.Matching;

namespace GreenHedges.PhotoImport.Tests;

public class MatcherTests
{
    private static readonly DateTime Taken = new(2024, 5, 29, 15, 46, 45);

    private static readonly LibraryEntry Filed = new("/library/2024/20240529-154645-iPhone 15 Pro-(IMG_0001).HEIC",
        1, 1, "t:filed", ".heic", Taken, "iPhone 15 Pro", "IMG_0001");

    private static readonly LibraryEntry Unpatterned = new("/library/Extra/Old/DSC00042.JPG", 1, 1, "t:old", ".jpg",
        null, null, null);

    private static MatchResult Find(SourceFile source) => new Matcher([Filed, Unpatterned]).Find(source);

    [Theory]
    [InlineData("IMG_0001.HEIC", 0)]
    [InlineData("img_0001.heic", 0)]
    [InlineData("IMG_0001.HEIC", 2)]
    [InlineData("IMG_0001.HEIC", -2)]
    public void Matches_by_name_when_the_date_taken_is_within_two_seconds(string fileName, int seconds)
    {
        var result = Find(new SourceFile($"/card/{fileName}", "t:other", Taken.AddSeconds(seconds), "iPhone 15 Pro"));

        Assert.Equal(new MatchResult(MatchKind.Name, Filed), result);
    }

    [Fact]
    public void A_source_file_already_renamed_matches_by_its_original_name()
    {
        var result = Find(new SourceFile("/staging/20240529-154645-iPhone 15 Pro-(IMG_0001).HEIC", "t:other", Taken,
            null));

        Assert.Equal(MatchKind.Name, result.Kind);
    }

    [Fact]
    public void Matches_by_fingerprint_whatever_the_name()
    {
        var result = Find(new SourceFile("/card/P1000001.JPG", "t:old", null, null));

        Assert.Equal(new MatchResult(MatchKind.Fingerprint, Unpatterned), result);
    }

    [Fact]
    public void Name_comes_before_fingerprint()
    {
        var result = Find(new SourceFile("/card/IMG_0001.HEIC", "t:old", Taken, null));

        Assert.Equal(MatchKind.Name, result.Kind);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(-3600)]
    [InlineData(86_400)]
    public void Same_name_and_model_within_a_day_is_probable(int seconds)
    {
        var result = Find(new SourceFile("/card/IMG_0001.HEIC", "t:other", Taken.AddSeconds(seconds),
            "IPHONE 15 PRO"));

        Assert.Equal(new MatchResult(MatchKind.Probable, Filed), result);
    }

    [Fact]
    public void A_different_model_is_new()
    {
        var result = Find(new SourceFile("/card/IMG_0001.HEIC", "t:other", Taken.AddHours(1), "iPhone 12"));

        Assert.Equal(MatchKind.New, result.Kind);
    }

    [Fact]
    public void More_than_a_day_apart_is_new()
    {
        var result = Find(new SourceFile("/card/IMG_0001.HEIC", "t:other", Taken.AddDays(1).AddSeconds(1),
            "iPhone 15 Pro"));

        Assert.Equal(MatchKind.New, result.Kind);
    }

    [Fact]
    public void A_different_format_is_new()
    {
        var result = Find(new SourceFile("/card/IMG_0001.JPG", "t:other", Taken, "iPhone 15 Pro"));

        Assert.Equal(MatchKind.New, result.Kind);
    }

    [Fact]
    public void No_date_and_no_matching_content_is_new()
    {
        Assert.Equal(MatchKind.New, Find(new SourceFile("/card/IMG_0001.HEIC", "t:other", null, null)).Kind);
    }
}
