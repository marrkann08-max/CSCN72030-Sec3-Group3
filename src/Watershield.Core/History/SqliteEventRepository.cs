using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Watershield.Core.History;

/// <summary>Stores append-only events and local user records in SQLite.</summary>
/// <remarks>Each operation uses its own connection. Run <see cref="Initialize"/> before use.</remarks>
public sealed class SqliteEventRepository : IEventRepository
{
    private readonly string connectionString;

    /// <summary>Creates a repository for a disk database and ensures its parent directory exists.</summary>
    public SqliteEventRepository(string databasePath)
    {
        if (databasePath == ":memory:")
            throw new ArgumentException(
                "Use a shared-memory connection string "
                + "and keep an anchor connection open.");

        Directory.CreateDirectory(
            Path.GetDirectoryName(
                Path.GetFullPath(databasePath))!);

        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            DefaultTimeout = 1,
            Pooling = false
        }.ToString();
    }

    /// <summary>Uses a caller-supplied connection string, for example with an anchored shared-memory test database.</summary>
    public SqliteEventRepository(
        string connectionString, bool useConnectionString)
    {
        if (!useConnectionString)
            throw new ArgumentException(
                "Use the path constructor.");

        this.connectionString = connectionString;
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(connectionString);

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

    /// <summary>Creates the schema if needed and requests WAL mode for concurrent reads and writes.</summary>
    public void Initialize()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();

        command.CommandText = """
            PRAGMA journal_mode=WAL;

            CREATE TABLE IF NOT EXISTS Events (
                Id TEXT PRIMARY KEY,
                TimestampUtc TEXT NOT NULL,
                Source TEXT NOT NULL,
                Type TEXT NOT NULL,
                Severity TEXT NOT NULL,
                Username TEXT NOT NULL,
                Message TEXT NOT NULL,
                Payload TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_Events_Time
                ON Events(TimestampUtc, Id);

            CREATE INDEX IF NOT EXISTS IX_Events_Source
                ON Events(Source, Type, Severity);

            CREATE TABLE IF NOT EXISTS Users (
                Username TEXT PRIMARY KEY COLLATE NOCASE,
                PasswordHash TEXT NOT NULL,
                Role TEXT NOT NULL,
                Enabled INTEGER NOT NULL DEFAULT 1
            );

            CREATE VIEW IF NOT EXISTS Telemetry AS
                SELECT * FROM Events WHERE Type='Telemetry';

            CREATE VIEW IF NOT EXISTS Alarms AS
                SELECT * FROM Events WHERE Type='Alarm';

            CREATE VIEW IF NOT EXISTS Commands AS
                SELECT * FROM Events WHERE Type='Command';

            CREATE VIEW IF NOT EXISTS Decisions AS
                SELECT * FROM Events WHERE Type='Decision';

            CREATE VIEW IF NOT EXISTS AuditLog AS
                SELECT * FROM Events WHERE Type='Audit';
            """;

        command.ExecuteNonQuery();
        // Deferred: inspecting the schema must not take the write lock while the logger is appending.
        using var migration = connection.BeginTransaction(deferred: true);
        using var inspect = connection.CreateCommand(); inspect.Transaction = migration;
        inspect.CommandText = "PRAGMA table_info(Users);";
        bool hasEnabled = false;
        using (var reader = inspect.ExecuteReader())
            while (reader.Read()) hasEnabled |= reader.GetString(1) == "Enabled";
        if (!hasEnabled)
        {
            inspect.CommandText = "ALTER TABLE Users ADD COLUMN Enabled INTEGER NOT NULL DEFAULT 1;";
            inspect.ExecuteNonQuery();
        }
        migration.Commit();
    }

    /// <summary>Inserts one event with a normalized UTC timestamp. Repeated IDs are ignored.</summary>
    public void Append(EventRecord item)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();

        command.CommandText = """
            INSERT INTO Events VALUES(
                $id,$time,$source,$type,
                $severity,$user,$message,$payload
            )
            ON CONFLICT(Id) DO NOTHING;
            """;

        command.Parameters.AddWithValue("$id", item.Id);
        command.Parameters.AddWithValue(
            "$time", Utc(item.TimestampUtc));
        command.Parameters.AddWithValue("$source", item.Source);
        command.Parameters.AddWithValue("$type", item.Type);
        command.Parameters.AddWithValue(
            "$severity", item.Severity);
        command.Parameters.AddWithValue("$user", item.User);
        command.Parameters.AddWithValue(
            "$message", item.Message);
        command.Parameters.AddWithValue(
            "$payload", item.Payload);

        command.ExecuteNonQuery();
    }

    /// <summary>Inserts events in one transaction on one connection. Repeated IDs are ignored, so a retried batch is safe.</summary>
    public void AppendBatch(IReadOnlyList<EventRecord> items)
    {
        if (items.Count == 0) return;
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Events VALUES(
                $id,$time,$source,$type,
                $severity,$user,$message,$payload
            )
            ON CONFLICT(Id) DO NOTHING;
            """;
        var id = command.Parameters.Add("$id", SqliteType.Text);
        var time = command.Parameters.Add("$time", SqliteType.Text);
        var source = command.Parameters.Add("$source", SqliteType.Text);
        var type = command.Parameters.Add("$type", SqliteType.Text);
        var severity = command.Parameters.Add("$severity", SqliteType.Text);
        var user = command.Parameters.Add("$user", SqliteType.Text);
        var message = command.Parameters.Add("$message", SqliteType.Text);
        var payload = command.Parameters.Add("$payload", SqliteType.Text);
        foreach (EventRecord item in items)
        {
            id.Value = item.Id; time.Value = Utc(item.TimestampUtc); source.Value = item.Source;
            type.Value = item.Type; severity.Value = item.Severity; user.Value = item.User;
            message.Value = item.Message; payload.Value = item.Payload;
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    /// <inheritdoc />
    public HistoryFilter CaptureHistorySnapshot(HistoryFilter filter)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COALESCE(MAX(rowid), 0) FROM Events;";
        return filter with { InsertionWatermark = (long)command.ExecuteScalar()! };
    }

    /// <summary>Reads up to 1,000 rows ordered by UTC timestamp and ID from the requested offset.</summary>
    public IReadOnlyList<EventRecord> Query(
        HistoryFilter filter, int offset, int limit)
    {
        if (filter.FromUtc > filter.ToUtc
            || offset < 0 || limit is < 1 or > 1000)
            throw new ArgumentException(
                "Check the date range and page size.");

        using var connection = Open();
        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT * FROM Events
            WHERE TimestampUtc >= $from
              AND TimestampUtc <= $to
              AND ($source IS NULL OR Source=$source)
              AND ($severity IS NULL OR Severity=$severity)
              AND ($type IS NULL OR Type=$type)
              AND rowid <= $watermark
            ORDER BY TimestampUtc,Id
            LIMIT $limit OFFSET $offset;
            """;

        command.Parameters.AddWithValue(
            "$from", Utc(filter.FromUtc));
        command.Parameters.AddWithValue(
            "$to", Utc(filter.ToUtc));
        command.Parameters.AddWithValue(
            "$source", (object?)filter.Source ?? DBNull.Value);
        command.Parameters.AddWithValue(
            "$severity",
            (object?)filter.Severity ?? DBNull.Value);
        command.Parameters.AddWithValue(
            "$type", (object?)filter.Type ?? DBNull.Value);
        command.Parameters.AddWithValue("$limit", limit);
        command.Parameters.AddWithValue("$offset", offset);
        command.Parameters.AddWithValue("$watermark", filter.InsertionWatermark ?? long.MaxValue);

        using var reader = command.ExecuteReader();
        var rows = new List<EventRecord>();

        while (reader.Read())
        {
            rows.Add(new EventRecord(
                reader.GetString(0),
                DateTimeOffset.Parse(
                    reader.GetString(1),
                    CultureInfo.InvariantCulture),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                reader.GetString(7)));
        }

        return rows;
    }

    /// <summary>Visits every matching row in the same order as <see cref="Query"/> without buffering the full result.</summary>
    public void Visit(
        HistoryFilter filter, Action<EventRecord> read)
    {
        if (filter.FromUtc > filter.ToUtc)
            throw new ArgumentException(
                "Check the date range.");

        using var connection = Open();
        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT * FROM Events
            WHERE TimestampUtc >= $from
              AND TimestampUtc <= $to
              AND ($source IS NULL OR Source=$source)
              AND ($severity IS NULL OR Severity=$severity)
              AND ($type IS NULL OR Type=$type)
              AND rowid <= $watermark
            ORDER BY TimestampUtc,Id;
            """;

        command.Parameters.AddWithValue(
            "$from", Utc(filter.FromUtc));
        command.Parameters.AddWithValue(
            "$to", Utc(filter.ToUtc));
        command.Parameters.AddWithValue(
            "$source", (object?)filter.Source ?? DBNull.Value);
        command.Parameters.AddWithValue(
            "$severity",
            (object?)filter.Severity ?? DBNull.Value);
        command.Parameters.AddWithValue(
            "$type", (object?)filter.Type ?? DBNull.Value);
        command.Parameters.AddWithValue("$watermark", filter.InsertionWatermark ?? long.MaxValue);

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            read(new EventRecord(
                reader.GetString(0),
                DateTimeOffset.Parse(
                    reader.GetString(1),
                    CultureInfo.InvariantCulture),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                reader.GetString(7)));
        }
    }

    /// <summary>Finds an account by the case-insensitive username stored in SQLite.</summary>
    public StoredUser? FindUser(string username)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT Username,PasswordHash,Role,Enabled
            FROM Users WHERE Username=$name;
            """;

        command.Parameters.AddWithValue("$name", username);

        using var reader = command.ExecuteReader();

        return reader.Read()
            ? new StoredUser(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2), reader.GetInt64(3) != 0)
            : null;
    }

    /// <summary>Checks whether at least one account has been created.</summary>
    public bool HasUsers()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();

        command.CommandText =
            "SELECT EXISTS(SELECT 1 FROM Users);";

        return (long)command.ExecuteScalar()! != 0;
    }

    /// <summary>Atomically creates the initial administrator only if the Users table is empty.</summary>
    public bool TryBootstrap(StoredUser administrator)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();

        command.CommandText = """
            INSERT INTO Users (Username,PasswordHash,Role)
            SELECT $name,$hash,$role
            WHERE NOT EXISTS(SELECT 1 FROM Users);
            """;

        command.Parameters.AddWithValue(
            "$name", administrator.Username);
        command.Parameters.AddWithValue(
            "$hash", administrator.PasswordHash);
        command.Parameters.AddWithValue(
            "$role", administrator.Role);

        return command.ExecuteNonQuery() == 1;
    }

    /// <summary>Inserts a user record containing the precomputed password hash. Duplicate usernames fail.</summary>
    public void AddUser(StoredUser user)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();

        command.CommandText =
            "INSERT INTO Users (Username,PasswordHash,Role,Enabled) VALUES($name,$hash,$role,$enabled);";

        command.Parameters.AddWithValue(
            "$name", user.Username);
        command.Parameters.AddWithValue(
            "$hash", user.PasswordHash);
        command.Parameters.AddWithValue("$role", user.Role);
        command.Parameters.AddWithValue("$enabled", user.Enabled ? 1 : 0);

        command.ExecuteNonQuery();
    }

    /// <summary>Changes account permissions and writes the audit in the same transaction; the last enabled admin is protected.</summary>
    public void UpdateUser(string actor, string username, string role, bool enabled)
    {
        if (!Enum.TryParse<Watershield.Core.Security.UserRole>(role, out var parsed) || !Enum.IsDefined(parsed))
            throw new ArgumentException("Choose a valid role.");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand(); command.Transaction = transaction;
        command.CommandText = "SELECT COUNT(*) FROM Users WHERE Username=$actor AND Role='Administrator' AND Enabled=1;";
        command.Parameters.AddWithValue("$actor", actor);
        if ((long)command.ExecuteScalar()! != 1) throw new UnauthorizedAccessException("An enabled Administrator session is required.");
        command.Parameters.AddWithValue("$name", username);
        command.CommandText = "SELECT Username,Role,Enabled FROM Users WHERE Username=$name;";
        string canonicalName, oldRole; bool oldEnabled;
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read()) throw new ArgumentException("Account not found.");
            canonicalName = reader.GetString(0); oldRole = reader.GetString(1); oldEnabled = reader.GetInt64(2) != 0;
        }
        command.CommandText = "SELECT COUNT(*) FROM Users WHERE Role='Administrator' AND Enabled=1 AND Username<>$name;";
        if ((!enabled || role != "Administrator") && (long)command.ExecuteScalar()! == 0)
            throw new InvalidOperationException("Keep at least one enabled Administrator account.");
        command.CommandText = "UPDATE Users SET Role=$role,Enabled=$enabled WHERE Username=$name;";
        command.Parameters.AddWithValue("$role", role); command.Parameters.AddWithValue("$enabled", enabled ? 1 : 0);
        command.ExecuteNonQuery();
        command.CommandText = "INSERT INTO Events VALUES($id,$time,'Authentication','Audit','Info',$actor,'Account permissions updated',$payload);";
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N"));
        command.Parameters.AddWithValue("$time", Utc(DateTimeOffset.UtcNow));
        command.Parameters.AddWithValue("$payload", System.Text.Json.JsonSerializer.Serialize(new
            { Username = canonicalName, OldRole = oldRole, NewRole = role, OldEnabled = oldEnabled, NewEnabled = enabled }));
        command.ExecuteNonQuery(); transaction.Commit();
    }

    private static string Utc(DateTimeOffset time) =>
        time.UtcDateTime.ToString(
            "O", CultureInfo.InvariantCulture);
}
