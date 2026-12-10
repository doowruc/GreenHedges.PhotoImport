namespace GreenHedges.PhotoImport;

internal sealed class SettingsException(string message) : Exception(message);

/// <summary>
/// The tool's settings, from a <c>KEY=value</c> file (<c>config.env.example</c> in the repository is the
/// template): <c>LIBRARY</c>, once per library folder; and optionally <c>INDEX</c>, where the index is kept, and
/// <c>STAGING</c>, where <c>pull</c> copies to.
/// </summary>
internal sealed record Settings(IReadOnlyList<string> LibraryRoots, string IndexPath, string StagingPath)
{
    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary><c>PHOTO_IMPORT_CONFIG</c> if set, otherwise <c>~/.config/photo-import/config.env</c>.</summary>
    public static string DefaultConfigPath =>
        Environment.GetEnvironmentVariable("PHOTO_IMPORT_CONFIG") is { Length: > 0 } path
            ? path
            : Path.Combine(Home, ".config", "photo-import", "config.env");

    public static string DefaultIndexPath =>
        Path.Combine(Home, "Library", "Application Support", "photo-import", "index.db");

    public static string DefaultStagingPath => Path.Combine(Home, "Pictures", "Process");

    public static Settings Load(string configPath)
    {
        if (!File.Exists(configPath))
        {
            throw new SettingsException(
                $"No settings file at {configPath}: copy config.env.example from the repository there and fill it in.");
        }

        var roots = new List<string>();
        string? indexPath = null;
        string? stagingPath = null;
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
                case "STAGING":
                    stagingPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(value));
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
        stagingPath ??= DefaultStagingPath;

        // The library is read-only to this tool, so neither the index nor staging can be in it.
        if (roots.Any(r => IsWithin(indexPath, r)))
        {
            throw new SettingsException($"{configPath}: INDEX must not be inside a LIBRARY folder.");
        }

        if (roots.Any(r => IsWithin(stagingPath, r) || IsWithin(r, stagingPath)))
        {
            throw new SettingsException($"{configPath}: STAGING and the LIBRARY folders must not be inside each other.");
        }

        return new Settings(roots, indexPath, stagingPath);
    }

    /// <summary>Whether <paramref name="path"/> is <paramref name="folder"/> or inside it.</summary>
    public static bool IsWithin(string path, string folder)
    {
        var a = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var b = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        return a == b || a.StartsWith(b + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    private static string Unquote(string value) =>
        value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[^1] == value[0] ? value[1..^1] : value;

    private static string ExpandHome(string value) =>
        value == "~" ? Home
        : value.StartsWith("~/", StringComparison.Ordinal) ? Path.Combine(Home, value[2..])
        : value.Replace("$HOME", Home, StringComparison.Ordinal);
}
