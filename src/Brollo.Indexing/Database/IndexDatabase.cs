using Microsoft.Data.Sqlite;

namespace Brollo.Indexing.Database;

internal sealed class IndexDatabase
{
    // Each entry upgrades the schema by one version. Only ever add entries at the end.
    private static readonly string[] Migrations =
    [
        """
        DROP TABLE IF EXISTS photos;
        CREATE TABLE IF NOT EXISTS settings (
            name TEXT PRIMARY KEY,
            value TEXT NOT NULL
        );
        CREATE TABLE files (
            id INTEGER PRIMARY KEY,
            path TEXT NOT NULL UNIQUE,
            kind INTEGER NOT NULL,
            size INTEGER NOT NULL,
            modified_ticks INTEGER NOT NULL
        );
        CREATE TABLE frames (
            id INTEGER PRIMARY KEY,
            file_id INTEGER NOT NULL REFERENCES files (id) ON DELETE CASCADE,
            timestamp_ms INTEGER,
            embedding BLOB NOT NULL
        );
        CREATE INDEX frames_by_file ON frames (file_id);
        """,
        // AUTOINCREMENT never gives the id of a removed file to another file.
        """
        DROP TABLE frames;
        DROP TABLE files;
        CREATE TABLE files (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            path TEXT NOT NULL UNIQUE,
            kind INTEGER NOT NULL,
            size INTEGER NOT NULL,
            modified_ticks INTEGER NOT NULL
        );
        CREATE TABLE frames (
            id INTEGER PRIMARY KEY,
            file_id INTEGER NOT NULL REFERENCES files (id) ON DELETE CASCADE,
            timestamp_ms INTEGER,
            embedding BLOB NOT NULL
        );
        CREATE INDEX frames_by_file ON frames (file_id);
        """,
        // The triggers keep the word index equal to the speech table.
        """
        CREATE TABLE analyses (
            file_id INTEGER NOT NULL REFERENCES files (id) ON DELETE CASCADE,
            name TEXT NOT NULL,
            model TEXT NOT NULL,
            PRIMARY KEY (file_id, name)
        ) WITHOUT ROWID;
        CREATE TABLE speech (
            id INTEGER PRIMARY KEY,
            file_id INTEGER NOT NULL REFERENCES files (id) ON DELETE CASCADE,
            start_ms INTEGER NOT NULL,
            end_ms INTEGER NOT NULL,
            text TEXT NOT NULL
        );
        CREATE INDEX speech_by_file ON speech (file_id);
        CREATE VIRTUAL TABLE speech_words USING fts5 (
            text, content = 'speech', content_rowid = 'id', tokenize = 'unicode61 remove_diacritics 2'
        );
        CREATE TRIGGER speech_inserted AFTER INSERT ON speech BEGIN
            INSERT INTO speech_words (rowid, text) VALUES (new.id, new.text);
        END;
        CREATE TRIGGER speech_deleted AFTER DELETE ON speech BEGIN
            INSERT INTO speech_words (speech_words, rowid, text) VALUES ('delete', old.id, old.text);
        END;
        """,
        // A person is confirmed when the user gave a name or corrected the group.
        """
        CREATE TABLE people (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            name TEXT UNIQUE COLLATE NOCASE,
            is_confirmed INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE faces (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            file_id INTEGER NOT NULL REFERENCES files (id) ON DELETE CASCADE,
            person_id INTEGER REFERENCES people (id) ON DELETE SET NULL,
            timestamp_ms INTEGER,
            x REAL NOT NULL,
            y REAL NOT NULL,
            width REAL NOT NULL,
            height REAL NOT NULL,
            quality REAL NOT NULL,
            embedding BLOB NOT NULL
        );
        CREATE INDEX faces_by_file ON faces (file_id);
        CREATE INDEX faces_by_person ON faces (person_id);
        """,
        // "porter" also finds other forms of English words, such as "cooks" for "cooking".
        """
        CREATE TABLE descriptions (
            id INTEGER PRIMARY KEY,
            file_id INTEGER NOT NULL REFERENCES files (id) ON DELETE CASCADE,
            start_ms INTEGER NOT NULL,
            end_ms INTEGER NOT NULL,
            text TEXT NOT NULL
        );
        CREATE INDEX descriptions_by_file ON descriptions (file_id);
        CREATE VIRTUAL TABLE descriptions_words USING fts5 (
            text, content = 'descriptions', content_rowid = 'id', tokenize = 'porter unicode61 remove_diacritics 2'
        );
        CREATE TRIGGER descriptions_inserted AFTER INSERT ON descriptions BEGIN
            INSERT INTO descriptions_words (rowid, text) VALUES (new.id, new.text);
        END;
        CREATE TRIGGER descriptions_deleted AFTER DELETE ON descriptions BEGIN
            INSERT INTO descriptions_words (descriptions_words, rowid, text) VALUES ('delete', old.id, old.text);
        END;
        """,
        """
        CREATE TABLE details (
            file_id INTEGER PRIMARY KEY REFERENCES files (id) ON DELETE CASCADE,
            taken_ticks INTEGER NOT NULL,
            latitude REAL,
            longitude REAL
        );
        CREATE INDEX details_by_time ON details (taken_ticks);
        """,
        """
        ALTER TABLE details ADD COLUMN is_own_date INTEGER NOT NULL DEFAULT 0;
        CREATE TABLE places (
            id INTEGER PRIMARY KEY,
            city TEXT NOT NULL,
            region TEXT,
            country TEXT NOT NULL,
            other_names TEXT NOT NULL
        );
        CREATE TABLE file_places (
            file_id INTEGER PRIMARY KEY REFERENCES details (file_id) ON DELETE CASCADE,
            place_id INTEGER NOT NULL REFERENCES places (id),
            is_estimated INTEGER NOT NULL
        );
        CREATE INDEX file_places_by_place ON file_places (place_id);
        """,
    ];

    private readonly string _connectionString;

    public IndexDatabase(string path, string model)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            ForeignKeys = true,
            Pooling = false,
        }.ToString();

        using var connection = Open();
        using var journalMode = connection.CreateCommand("PRAGMA journal_mode = WAL");
        journalMode.ExecuteNonQuery();
        Migrate(connection, path);
        CheckModel(connection, model);
    }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static void Migrate(SqliteConnection connection, string path)
    {
        using var select = connection.CreateCommand("PRAGMA user_version");
        var version = Convert.ToInt32(select.ExecuteScalar());
        if (version > Migrations.Length)
        {
            throw new InvalidOperationException("This index was made with a newer version of Brollo.");
        }

        if (version > 0 && version < Migrations.Length)
        {
            IndexBackup.Create(connection, path, version);
        }

        for (; version < Migrations.Length; version++)
        {
            using var transaction = connection.BeginTransaction();
            using var migrate = connection.CreateCommand(
                $"{Migrations[version]} PRAGMA user_version = {version + 1};");
            migrate.ExecuteNonQuery();
            transaction.Commit();
        }
    }

    private static void CheckModel(SqliteConnection connection, string model)
    {
        using var insert = connection.CreateCommand(
            "INSERT OR IGNORE INTO settings (name, value) VALUES ('model', $model)", ("$model", model));
        insert.ExecuteNonQuery();

        using var select = connection.CreateCommand("SELECT value FROM settings WHERE name = 'model'");
        var indexModel = (string)select.ExecuteScalar()!;
        if (indexModel != model)
        {
            throw new InvalidOperationException(
                $"This index was made with model '{indexModel}' and cannot be used with '{model}'.");
        }
    }
}
