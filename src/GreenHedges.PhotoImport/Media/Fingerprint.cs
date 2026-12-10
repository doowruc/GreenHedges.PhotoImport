using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace GreenHedges.PhotoImport.Media;

/// <summary>
/// A hash of a file's picture or video data that survives its metadata being rewritten (a time shift, tags), so a
/// copy that has had its times corrected still matches the original. Reads at most 64 KB of the file.
/// </summary>
/// <remarks>
/// <para>Photos (JPEG, HEIC, RAW): the last 64 KB. Their metadata is at the start, so the end is image data. Tested on
/// JPEG, HEIC and RW2 shifted with exiftool: sizes changed, the last 64 KB didn't.</para>
/// <para>MOV and MP4: the first 64 KB of the media data (the largest <c>mdat</c> box) and its length. iPhones put
/// the metadata (<c>moov</c>) after the media data, and exiftool moves it in front when it rewrites a date, so the
/// end of the file changes but the media data doesn't.</para>
/// </remarks>
internal static class Fingerprint
{
    public const int ChunkSize = 64 * 1024;

    private static readonly HashSet<string> IsoMediaVideos = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mov", ".mp4", ".m4v", ".3gp",
    };

    public static string Compute(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, bufferSize: 1,
            FileOptions.RandomAccess);
        return Compute(stream, Path.GetExtension(path));
    }

    public static string Compute(Stream stream, string extension)
    {
        if (IsoMediaVideos.Contains(extension) && FindMediaData(stream) is var (start, length))
        {
            return $"v:{length}:{Hash(stream, start, Math.Min(length, ChunkSize))}";
        }

        var size = Math.Min(stream.Length, ChunkSize);
        return $"t:{Hash(stream, stream.Length - size, size)}";
    }

    /// <summary>The start and length of the largest top-level <c>mdat</c> box's contents, if there is one.</summary>
    private static (long Start, long Length)? FindMediaData(Stream stream)
    {
        (long Start, long Length)? best = null;
        Span<byte> header = stackalloc byte[16];
        var end = stream.Length;
        long position = 0;

        while (position + 8 <= end)
        {
            stream.Position = position;
            stream.ReadExactly(header[..8]);
            long size = BinaryPrimitives.ReadUInt32BigEndian(header);
            var type = Encoding.ASCII.GetString(header[4..8]);
            var headerLength = 8;

            if (size == 1)
            {
                if (position + 16 > end)
                {
                    break;
                }

                stream.ReadExactly(header[8..16]);
                size = (long)BinaryPrimitives.ReadUInt64BigEndian(header[8..16]);
                headerLength = 16;
            }
            else if (size == 0)
            {
                size = end - position;
            }

            if (size < headerLength || size > end - position)
            {
                break; // Not a box structure we understand, or cut short: fall back to the end of the file.
            }

            if (type == "mdat" && (best is null || size - headerLength > best.Value.Length))
            {
                best = (position + headerLength, size - headerLength);
            }

            position += size;
        }

        return best is { Length: > 0 } ? best : null;
    }

    private static string Hash(Stream stream, long start, long length)
    {
        var buffer = new byte[length];
        stream.Position = start;
        stream.ReadExactly(buffer);
        return Convert.ToHexStringLower(SHA256.HashData(buffer));
    }
}
