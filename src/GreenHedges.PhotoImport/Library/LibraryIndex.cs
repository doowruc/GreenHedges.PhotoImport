using System.Globalization;
using Microsoft.Data.Sqlite;

namespace GreenHedges.PhotoImport.Library;

/// <summary>The index of what's in the library: a SQLite database on the Mac, never on the shares.</summary>
internal sealed class LibraryIndex : IDisposable
{
    private const string TakenFormat = "yyyy-MM-ddTHH:mm:ss";

    private readonly SqliteConnection _connection;

    private LibraryIndex(SqliteConnection connection) => _connection = connection;

    public static LibraryIndex Open(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);

        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Pooling = false, // So the file is closed on Dispose.
        }.ToString());

        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode = WAL;
            CREATE TABLE IF NOT EXISTS library_files (
                path          TEXT PRIMARY KEY,
                size          INTEGER NOT NULL,
                modified      INTEGER NOT NULL,
                fingerprint   TEXT NOT NULL,
                extension     TEXT NOT NULL,
                taken         TEXT NULL,
                model         TEXT NULL,
                original_name TEXT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_library_files_fingerprint ON library_files (fingerprint);
            """;
        command.ExecuteNonQuery();

        return new LibraryIndex(connection);
    }

    public List<LibraryEntry> All()
    {
        using var command = _connection.CreateCommand();
        command.CommandText =
            "SELECT path, size, modified, fingerprint, extension, taken, model, original_name FROM library_files";

        var entries = new List<LibraryEntry>();
        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            entries.Add(new LibraryEntry(
                reader.GetString(0),
                reader.GetInt64(1),
                reader.GetInt64(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.IsDBNull(5)
                    ? null
                    : DateTime.ParseExact(reader.GetString(5), TakenFormat, CultureInfo.InvariantCulture),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetString(7)));
        }

        return entries;
    }

    public void Save(IReadOnlyCollection<LibraryEntry> entries)
    {
        if (entries.Count == 0)
        {
            return;
        }

        using var transaction = _connection.BeginTransaction();
        using var command = _connection.CreateCommand();
        command.CommandText = """
            INSERT INTO library_files (path, size, modified, fingerprint, extension, taken, model, original_name)
            VALUES ($path, $size, $modified, $fingerprint, $extension, $taken, $model, $original)
            ON CONFLICT (path) DO UPDATE SET
                size = excluded.size, modified = excluded.modified, fingerprint = excluded.fingerprint,
                extension = excluded.extension, taken = excluded.taken, model = excluded.model,
                original_name = excluded.original_name
            """;

        var path = command.Parameters.Add("$path", SqliteType.Text);
        var size = command.Parameters.Add("$size", SqliteType.Integer);
        var modified = command.Parameters.Add("$modified", SqliteType.Integer);
        var fingerprint = command.Parameters.Add("$fingerprint", SqliteType.Text);
        var extension = command.Parameters.Add("$extension", SqliteType.Text);
        var taken = command.Parameters.Add("$taken", SqliteType.Text);
        var model = command.Parameters.Add("$model", SqliteType.Text);
        var original = command.Parameters.Add("$original", SqliteType.Text);

        foreach (var entry in entries)
        {
            path.Value = entry.Path;
            size.Value = entry.Size;
            modified.Value = entry.Modified;
            fingerprint.Value = entry.Fingerprint;
            extension.Value = entry.Extension;
            taken.Value = entry.Taken?.ToString(TakenFormat, CultureInfo.InvariantCulture) ?? (object)DBNull.Value;
            model.Value = entry.Model ?? (object)DBNull.Value;
            original.Value = entry.OriginalName ?? (object)DBNull.Value;
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public void Remove(IReadOnlyCollection<string> paths)
    {
        if (paths.Count == 0)
        {
            return;
        }

        using var transaction = _connection.BeginTransaction();
        using var command = _connection.CreateCommand();
        command.CommandText = "DELETE FROM library_files WHERE path = $path";
        var path = command.Parameters.Add("$path", SqliteType.Text);

        foreach (var value in paths)
        {
            path.Value = value;
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public void Dispose() => _connection.Dispose();
}
