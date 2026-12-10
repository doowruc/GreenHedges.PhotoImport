using System.Buffers.Binary;
using System.Text;
using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Tests;

public class FingerprintTests
{
    private static byte[] Bytes(int length, byte seed) =>
        Enumerable.Range(0, length).Select(i => (byte)(i * 31 + seed)).ToArray();

    private static string Of(byte[] contents, string extension) =>
        Fingerprint.Compute(new MemoryStream(contents), extension);

    private static byte[] Box(string type, byte[] contents, bool largeSize = false)
    {
        var header = new byte[largeSize ? 16 : 8];
        Encoding.ASCII.GetBytes(type).CopyTo(header, 4);

        if (largeSize)
        {
            BinaryPrimitives.WriteUInt32BigEndian(header, 1);
            BinaryPrimitives.WriteUInt64BigEndian(header.AsSpan(8), (ulong)(16 + contents.Length));
        }
        else
        {
            BinaryPrimitives.WriteUInt32BigEndian(header, (uint)(8 + contents.Length));
        }

        return [.. header, .. contents];
    }

    [Fact]
    public void A_photo_whose_metadata_changed_size_keeps_its_fingerprint()
    {
        var imageData = Bytes(200_000, 7);
        byte[] original = [.. Bytes(3_000, 1), .. imageData];
        byte[] shifted = [.. Bytes(2_500, 2), .. imageData]; // Metadata rewritten, and shorter.

        Assert.Equal(Of(original, ".jpg"), Of(shifted, ".jpg"));
        Assert.StartsWith("t:", Of(original, ".jpg"));
    }

    [Fact]
    public void Photos_with_different_image_data_differ()
    {
        byte[] header = Bytes(3_000, 1);

        Assert.NotEqual(Of([.. header, .. Bytes(200_000, 7)], ".heic"), Of([.. header, .. Bytes(200_000, 8)], ".heic"));
    }

    [Fact]
    public void A_file_smaller_than_the_chunk_is_hashed_whole()
    {
        Assert.NotEqual(Of(Bytes(100, 1), ".png"), Of([0, .. Bytes(100, 1)], ".png"));
    }

    [Fact]
    public void A_video_whose_metadata_moved_in_front_of_its_media_data_keeps_its_fingerprint()
    {
        var media = Bytes(300_000, 3);
        byte[] fromTheCamera = [.. Box("ftyp", Bytes(12, 0)), .. Box("wide", []), .. Box("mdat", media),
            .. Box("moov", Bytes(6_000, 4))];
        byte[] afterExifTool = [.. Box("ftyp", Bytes(12, 0)), .. Box("moov", Bytes(6_700, 5)),
            .. Box("mdat", media)];

        Assert.Equal(Of(fromTheCamera, ".mov"), Of(afterExifTool, ".MOV"));
        Assert.StartsWith("v:300000:", Of(fromTheCamera, ".mov"));
    }

    [Fact]
    public void Videos_with_different_media_data_differ()
    {
        byte[] Video(byte seed) => [.. Box("ftyp", Bytes(12, 0)), .. Box("mdat", Bytes(300_000, seed)),
            .. Box("moov", Bytes(6_000, 4))];

        Assert.NotEqual(Of(Video(3), ".mp4"), Of(Video(9), ".mp4"));
    }

    [Fact]
    public void The_largest_media_data_box_is_used_including_one_with_a_64_bit_size()
    {
        var media = Bytes(150_000, 3);
        byte[] small = [.. Box("ftyp", Bytes(12, 0)), .. Box("mdat", Bytes(10, 1)), .. Box("mdat", media, largeSize: true)];
        byte[] other = [.. Box("ftyp", Bytes(12, 0)), .. Box("mdat", media), .. Box("moov", Bytes(100, 1))];

        Assert.Equal(Of(small, ".mp4"), Of(other, ".mp4"));
    }

    [Fact]
    public void A_video_without_a_box_structure_falls_back_to_the_end_of_the_file()
    {
        Assert.StartsWith("t:", Of(Bytes(100_000, 1), ".mov"));
    }

    [Fact]
    public void Reads_a_file_on_disk()
    {
        using var folder = new TestFolder();
        var path = folder.File("a.jpg", Bytes(1_000, 1));

        Assert.Equal(Of(Bytes(1_000, 1), ".jpg"), Fingerprint.Compute(path));
    }
}
