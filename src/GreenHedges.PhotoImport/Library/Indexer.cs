using System.Collections.Concurrent;
using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Library;

internal sealed record IndexSummary(int Files, int Added, int Changed, int Removed, IReadOnlyList<string> Failed);

internal sealed class IndexException(string message) : Exception(message);

/// <summary>
/// Brings the index up to date with the library's folders: reads new and changed files (by size and last-write
/// time) and forgets ones that have gone. Only ever reads the library.
/// </summary>
internal sealed class Indexer(LibraryIndex index, TextWriter progress, int parallelism = 8)
{
    private const int BatchSize = 500;

    public IndexSummary Update(IReadOnlyList<string> roots)
    {
        var known = index.All().ToDictionary(e => e.Path, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var toRead = new List<FileInfo>();

        foreach (var root in roots)
        {
            if (!Directory.Exists(root))
            {
                throw new IndexException($"{root} isn't there: is the share mounted?");
            }

            progress.WriteLine($"Listing {root}");
            var found = 0;

            foreach (var file in MediaFiles.EnumerateAll(root).Where(f => MediaFiles.IsMedia(f.Name)))
            {
                found++;
                seen.Add(file.FullName);

                if (!known.TryGetValue(file.FullName, out var entry) || entry.Size != file.Length ||
                    entry.Modified != file.LastWriteTimeUtc.Ticks)
                {
                    toRead.Add(file);
                }
            }

            // An unmounted share can leave an empty folder behind: never take that as "everything was deleted".
            if (found == 0 && known.Keys.Any(p => IsUnder(p, root)))
            {
                throw new IndexException(
                    $"{root} has no photos or videos, but the index has some from it: is the share mounted?");
            }
        }

        var removed = known.Keys.Where(p => !seen.Contains(p)).ToList();
        index.Remove(removed);

        var failed = new ConcurrentBag<string>();
        var done = 0;
        var added = 0;
        var changed = 0;

        foreach (var batch in toRead.Chunk(BatchSize))
        {
            var entries = new ConcurrentBag<LibraryEntry>();

            Parallel.ForEach(batch, new ParallelOptions { MaxDegreeOfParallelism = parallelism }, file =>
            {
                try
                {
                    var name = LibraryName.TryParse(file.Name);
                    entries.Add(new LibraryEntry(
                        file.FullName,
                        file.Length,
                        file.LastWriteTimeUtc.Ticks,
                        Fingerprint.Compute(file.FullName),
                        MediaFiles.NormaliseExtension(file.Extension),
                        name?.Taken,
                        name?.Model,
                        name?.OriginalName));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    failed.Add($"{file.FullName}: {e.Message}");
                }
            });

            index.Save(entries);
            added += entries.Count(e => !known.ContainsKey(e.Path));
            changed += entries.Count(e => known.ContainsKey(e.Path));
            done += batch.Length;
            progress.WriteLine($"Read {done:N0} of {toRead.Count:N0}");
        }

        return new IndexSummary(seen.Count, added, changed, removed.Count, failed.Order(StringComparer.Ordinal).ToList());
    }

    private static bool IsUnder(string path, string root) =>
        path.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.Ordinal);
}
