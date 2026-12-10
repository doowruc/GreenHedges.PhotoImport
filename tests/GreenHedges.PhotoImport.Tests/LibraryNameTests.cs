using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Tests;

public class LibraryNameTests
{
    [Fact]
    public void Parses_a_filed_name()
    {
        var name = LibraryName.TryParse("20240529-154645-iPhone 15 Pro-(IMG_0001).HEIC");

        Assert.Equal(new LibraryName(new DateTime(2024, 5, 29, 15, 46, 45), "iPhone 15 Pro", "IMG_0001"), name);
    }

    [Fact]
    public void Keeps_a_model_with_hyphens_whole()
    {
        var name = LibraryName.TryParse("20090123-000948-DMC-FZ28-(P1000018).rw2");

        Assert.Equal("DMC-FZ28", name?.Model);
        Assert.Equal("P1000018", name?.OriginalName);
    }

    [Theory]
    [InlineData("IMG_0001.HEIC")]
    [InlineData("20240529-154645-(IMG_0001).HEIC")]
    [InlineData("20241399-154645-iPhone-(IMG_0001).HEIC")]
    [InlineData("20240529-154645-iPhone-IMG_0001.HEIC")]
    public void Anything_else_is_not_a_filed_name(string fileName)
    {
        Assert.Null(LibraryName.TryParse(fileName));
    }
}
