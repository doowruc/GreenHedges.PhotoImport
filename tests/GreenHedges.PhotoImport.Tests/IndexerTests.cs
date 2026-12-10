using System.Security.Cryptography;
using GreenHedges.PhotoImport.Library;

namespace GreenHedges.PhotoImport.Tests;

public sealed class IndexerTests : IDisposable
{
    private readonly TestFolder _library = new();
    private readonly TestFolder _work = new();
    private readonly LibraryIndex _index;

    public IndexerTests() => _index = LibraryIndex.Open(Path.Combine(_work.Path, "index.db"));

    public void Dispose()
    {
        _index.Dispose();
        _library.Dispose();
        _work.Dispose();
    }

    private static byte[] Bytes(byte seed) => Enumerable.Range(0, 5_000).Select(i => (byte)(i + seed)).ToArray();

    private IndexSummary Update() => new Indexer(_index, TextWriter.Null).Update([_library.Path]);

    [Fact]
    public void Indexes_photos_and_videos_with_their_filed_names()
    {
        var filed = _library.File("2024/20240529-154645-iPhone 15 Pro-(IMG_0001).HEIC", Bytes(1));
        var other = _library.File("Extra/Cars/DSC00042.JPEG", Bytes(2));

        var summary = Update();

        Assert.Equal(new IndexSummary(2, 2, 0, 0, []), summary with { Failed = [] });
        Assert.Empty(summary.Failed);
        var entries = _index.All().ToDictionary(e => e.Path);
        Assert.Equal((new DateTime(2024, 5, 29, 15, 46, 45), "iPhone 15 Pro", "IMG_0001", ".heic"),
            (entries[filed].Taken, entries[filed].Model, entries[filed].OriginalName, entries[filed].Extension));
        Assert.Equal((null, null, null, ".jpg"),
            ((DateTime?)entries[other].Taken, entries[other].Model, entries[other].OriginalName, entries[other].Extension));
        Assert.StartsWith("t:", entries[other].Fingerprint);
    }

    [Fact]
    public void Leaves_out_sidecars_system_and_hidden_files()
    {
        _library.File("2024/IMG_0001.HEIC", Bytes(1));
        _library.File("2024/IMG_0001.AAE", Bytes(2));
        _library.File("2024/photo.xmp", Bytes(3));
        _library.File("2024/Thumbs.db", Bytes(4));
        _library.File("2024/.picasa.ini", Bytes(5));
        _library.File("2024/._IMG_0001.HEIC", Bytes(6));
        _library.File(".hidden/IMG_0002.JPG", Bytes(7));

        Update();

        Assert.Equal(["IMG_0001.HEIC"], _index.All().Select(e => Path.GetFileName(e.Path)));
    }

    [Fact]
    public void A_second_run_reads_only_new_and_changed_files_and_forgets_deleted_ones()
    {
        _library.File("a.jpg", Bytes(1));
        var changed = _library.File("b.jpg", Bytes(2));
        var deleted = _library.File("c.jpg", Bytes(3));
        Update();

        Assert.Equal(new IndexSummary(3, 0, 0, 0, []), Update() with { Failed = [] });

        File.WriteAllBytes(changed, [.. Bytes(9), 1]);
        File.Delete(deleted);
        _library.File("d.jpg", Bytes(4));

        Assert.Equal(new IndexSummary(3, 1, 1, 1, []), Update() with { Failed = [] });
        Assert.Equal(["a.jpg", "b.jpg", "d.jpg"], _index.All().Select(e => Path.GetFileName(e.Path)).Order());
    }

    [Fact]
    public void A_missing_library_folder_stops_it_and_keeps_the_index()
    {
        _library.File("a.jpg", Bytes(1));
        Update();

        var missing = Path.Combine(_work.Path, "not-mounted");

        Assert.Throws<IndexException>(() => new Indexer(_index, TextWriter.Null).Update([_library.Path, missing]));
        Assert.Single(_index.All());
    }

    [Fact]
    public void An_emptied_library_folder_is_taken_as_not_mounted_and_keeps_the_index()
    {
        var file = _library.File("a.jpg", Bytes(1));
        Update();
        File.Delete(file);

        Assert.Throws<IndexException>(Update);
        Assert.Single(_index.All());
    }

    [Fact]
    public void Never_changes_the_library()
    {
        _library.File("2024/20240529-154645-iPhone 15 Pro-(IMG_0001).HEIC", Bytes(1));
        _library.File("Extra/a.mov", Bytes(2));
        _library.File("Extra/notes.txt", Bytes(3));
        var before = Snapshot();

        Update();
        Update();

        Assert.Equal(before, Snapshot());
    }

    private List<string> Snapshot() =>
        Directory.EnumerateFileSystemEntries(_library.Path, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(p => File.Exists(p)
                ? $"{p} {File.GetLastWriteTimeUtc(p).Ticks} {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p)))}"
                : $"{p} {Directory.GetLastWriteTimeUtc(p).Ticks}")
            .ToList();
}
