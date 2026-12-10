using GreenHedges.PhotoImport.Library;
using GreenHedges.PhotoImport.Media;

namespace GreenHedges.PhotoImport.Matching;

/// <summary>How a source file matched the library, in the order the rules are tried.</summary>
internal enum MatchKind
{
    /// <summary>Its date taken and original name match a filed name.</summary>
    Name,

    /// <summary>Its picture or video data matches a library file's (<see cref="Media.Fingerprint"/>).</summary>
    Fingerprint,

    /// <summary>Probably in the library: same original name and camera model, taken within a day.</summary>
    Probable,

    /// <summary>Not in the library.</summary>
    New,
}

/// <param name="Fingerprint">Its <see cref="Media.Fingerprint"/>.</param>
/// <param name="Taken">Its date taken, from its metadata.</param>
/// <param name="Model">Its camera model, from its metadata.</param>
internal sealed record SourceFile(string Path, string Fingerprint, DateTime? Taken, string? Model);

internal sealed record MatchResult(MatchKind Kind, LibraryEntry? Match);

/// <summary>Decides whether a source file is already in the library (PLAN.md, "Knowing what's already there").</summary>
internal sealed class Matcher
{
    /// <summary>Filed names can be a second or so off the date taken (some were named from another date tag).</summary>
    public static readonly TimeSpan NameTolerance = TimeSpan.FromSeconds(2);

    /// <summary>Wide enough for a camera clock left on another time zone.</summary>
    public static readonly TimeSpan ProbableTolerance = TimeSpan.FromDays(1);

    private readonly ILookup<string, LibraryEntry> _byFingerprint;
    private readonly ILookup<(string Name, string Extension), LibraryEntry> _byOriginalName;

    public Matcher(IEnumerable<LibraryEntry> library)
    {
        var entries = library.ToList();
        _byFingerprint = entries.ToLookup(e => e.Fingerprint, StringComparer.Ordinal);
        _byOriginalName = entries
            .Where(e => e.OriginalName is not null && e.Taken is not null)
            .ToLookup(e => Key(e.OriginalName!, e.Extension));
    }

    public MatchResult Find(SourceFile source)
    {
        var fileName = Path.GetFileName(source.Path);

        // A source file that has already been renamed (a staging folder, say) keeps its original name in brackets.
        var originalName = LibraryName.TryParse(fileName)?.OriginalName ?? Path.GetFileNameWithoutExtension(fileName);
        var sameName = _byOriginalName[Key(originalName, Path.GetExtension(fileName))].ToList();

        if (source.Taken is { } taken &&
            sameName.FirstOrDefault(e => Within(e.Taken!.Value, taken, NameTolerance)) is { } byName)
        {
            return new MatchResult(MatchKind.Name, byName);
        }

        if (_byFingerprint[source.Fingerprint].FirstOrDefault() is { } byFingerprint)
        {
            return new MatchResult(MatchKind.Fingerprint, byFingerprint);
        }

        if (source is { Taken: { } when, Model: { } model } &&
            sameName.FirstOrDefault(e => string.Equals(e.Model, model, StringComparison.OrdinalIgnoreCase) &&
                                         Within(e.Taken!.Value, when, ProbableTolerance)) is { } probable)
        {
            return new MatchResult(MatchKind.Probable, probable);
        }

        return new MatchResult(MatchKind.New, null);
    }

    private static (string, string) Key(string originalName, string extension) =>
        (originalName.ToUpperInvariant(), MediaFiles.NormaliseExtension(extension));

    private static bool Within(DateTime a, DateTime b, TimeSpan tolerance) => (a - b).Duration() <= tolerance;
}
