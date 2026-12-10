namespace GreenHedges.PhotoImport;

internal sealed class SettingsException(string message) : Exception(message);

/// <summary>
/// The tool's settings, from a <c>KEY=value</c> file (<c>config.env.example</c> in the repository is the
/// template): <c>LIBRARY</c>, once per library folder, and optionally <c>INDEX</c>, where the index is kept.
/// </summary>
internal sealed record Settings(IReadOnlyList<string> LibraryRoots, string IndexPath)
{
    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary><c>PHOTO_IMPORT_CONFIG</c> if set, otherwise <c>~/.config/photo-import/config.env</c>.</summary>
    public static string DefaultConfigPath =>
        Environment.GetEnvironmentVariable("PHOTO_IMPORT_CONFIG") is { Length: > 0 } path
            ? path
            : Path.Combine(Home, ".config", "photo-import", "config.env");

    public static string DefaultIndexPath =>
        Path.Combine(Home, "Library", "Application Support", "photo-import", "index.db");

    public static Settings Load(string configPath)
    {
        if (!File.Exists(configPath))
        {
            throw new SettingsException(
                $"No settings file at {configPath}: copy config.env.example from the repository there and fill it in.");
        }

        var roots = new List<string>();
        string? indexPath = null;
        var lineNumber = 0;

        foreach (var raw in File.ReadLines(configPath))
        {
            lineNumber++;
            var line = raw.Trim();

            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var equals = line.IndexOf('=');

            if (equals <= 0)
            {
                throw new SettingsException($"{configPath}, line {lineNumber}: expected KEY=value.");
            }

            var key = line[..equals].Trim();
            var value = ExpandHome(Unquote(line[(equals + 1)..].Trim()));

            switch (key)
            {
                case "LIBRARY":
                    roots.Add(Path.TrimEndingDirectorySeparator(Path.GetFullPath(value)));
                    break;
                case "INDEX":
                    indexPath = Path.GetFullPath(value);
                    break;
                default:
                    throw new SettingsException($"{configPath}, line {lineNumber}: unknown setting {key}.");
            }
        }

        if (roots.Count == 0)
        {
            throw new SettingsException($"{configPath}: no LIBRARY folders.");
        }

        indexPath ??= DefaultIndexPath;

        // The library is read-only to this tool, so the index can't live in it.
        if (roots.Any(r => indexPath.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
        {
            throw new SettingsException($"{configPath}: INDEX must not be inside a LIBRARY folder.");
        }

        return new Settings(roots, indexPath);
    }

    private static string Unquote(string value) =>
        value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[^1] == value[0] ? value[1..^1] : value;

    private static string ExpandHome(string value) =>
        value == "~" ? Home
        : value.StartsWith("~/", StringComparison.Ordinal) ? Path.Combine(Home, value[2..])
        : value.Replace("$HOME", Home, StringComparison.Ordinal);
}
