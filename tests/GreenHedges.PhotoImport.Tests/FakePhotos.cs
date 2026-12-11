using GreenHedges.PhotoImport.Photos;

namespace GreenHedges.PhotoImport.Tests;

/// <summary>A Photos library in memory: the items it holds and the albums made.</summary>
public sealed class FakePhotos : IPhotosLibrary
{
    private readonly List<PhotosItem> _items = [];

    public Dictionary<string, List<string>> Albums { get; } = new(StringComparer.Ordinal);

    public void Add(string fileName, string? taken, long size = 1_000_000) =>
        _items.Add(new PhotosItem($"id-{_items.Count}", fileName, taken is null ? null : DateTime.Parse(taken), size));

    public void Clear() => _items.Clear();

    IReadOnlyList<PhotosItem> IPhotosLibrary.Items() => _items;

    bool IPhotosLibrary.AlbumExists(string name) => Albums.ContainsKey(name);

    int IPhotosLibrary.MakeAlbum(string name, IReadOnlyCollection<string> ids)
    {
        Albums[name] = [.. ids];
        return ids.Count;
    }

    public string NameOf(string id) => _items.Single(i => i.Id == id).FileName;
}
