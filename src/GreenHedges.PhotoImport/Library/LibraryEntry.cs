namespace GreenHedges.PhotoImport.Library;

/// <summary>
/// One photo or video in the library, as the index knows it. <see cref="Taken"/>, <see cref="Model"/> and
/// <see cref="OriginalName"/> come from its name, when it follows the filed pattern; otherwise they're null.
/// </summary>
/// <param name="Modified">The file's last-write time (UTC ticks) when it was read, to tell whether it has changed.</param>
internal sealed record LibraryEntry(
    string Path,
    long Size,
    long Modified,
    string Fingerprint,
    string Extension,
    DateTime? Taken,
    string? Model,
    string? OriginalName);
