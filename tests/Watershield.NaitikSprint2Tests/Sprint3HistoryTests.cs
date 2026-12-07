using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.App.History;
using Watershield.Core.Alarms;
using Watershield.Core.History;
using Watershield.Core.Security;

namespace Watershield.NaitikSprint2Tests;

[TestClass]
public sealed class Sprint3HistoryTests
{
    private static readonly DateTimeOffset From = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly HistoryFilter Filter = new(From, From.AddHours(1), "sign", "Info", "Command");
    private const string Password = "Temporary-fixture-123!";

    [TestMethod]
    public async Task PagingAndExportUseTheSameFilteredSetDuringLateWrites()
    {
        using var folder = new ScratchDatabase();
        var repo = folder.Open();
        await using var logger = new EventLogger(repo);
        var auth = await SignIn(repo, logger);
        var model = new HistoryViewModel(new HistoryService(repo, auth));
        for (int i = 0; i < 205; i++)
            repo.Append(new($"row-{i:D3}", From.AddSeconds(2 + i / 2), "sign", "Command",
                "Info", "admin", "A, \"B\"", "=formula"));
        repo.Append(new("outside-time", From.AddTicks(-1), "sign", "Command", "Info", "admin", "", ""));
        repo.Append(new("outside-source", From, "blade", "Command", "Info", "admin", "", ""));
        repo.Append(new("outside-type", From, "sign", "Telemetry", "Info", "admin", "", ""));
        repo.Append(new("outside-severity", From, "sign", "Command", "Warning", "admin", "", ""));

        await model.SearchAsync(Filter);
        var observed = model.Rows.Select(row => row.Id).ToList();
        Assert.HasCount(100, observed);
        Assert.IsTrue(model.HasNext);
        repo.Append(new("late-write", From.AddSeconds(1), "sign", "Command", "Info", "admin", "", ""));
        await model.MoveAsync(1);
        observed.AddRange(model.Rows.Select(row => row.Id));
        await model.MoveAsync(1);
        observed.AddRange(model.Rows.Select(row => row.Id));
        CollectionAssert.AreEqual(Enumerable.Range(0, 205).Select(i => $"row-{i:D3}").ToArray(), observed);
        Assert.IsFalse(model.HasNext);
        await model.MoveAsync(-1);
        Assert.AreEqual("row-100", model.Rows[0].Id);

        await model.ExportAsync(folder.CsvPath);
        string[] lines = await File.ReadAllLinesAsync(folder.CsvPath);
        Assert.AreEqual("Id,TimestampUtc,Source,Type,Severity,User,Message,Payload", lines[0]);
        CollectionAssert.AreEqual(observed, lines.Skip(1).Select(line => line.Split(',')[0].Trim('"')).ToArray());
        StringAssert.Contains(lines[^1], "\"A, \"\"B\"\"\"");
        StringAssert.Contains(lines[^1], "\"'=formula\"");

        await model.SearchAsync(Filter);
        Assert.AreEqual("late-write", model.Rows[0].Id);
        await model.SearchAsync(Filter with { Source = "missing" });
        Assert.AreEqual("No records found.", model.Message);
    }

    [TestMethod]
    [DataRow(UserRole.Operator)]
    [DataRow(UserRole.Dispatcher)]
    [DataRow(UserRole.FieldCrew)]
    public async Task HistoryServiceRejectsSearchAndExportForNonAdministrators(UserRole role)
    {
        using var folder = new ScratchDatabase();
        var repo = folder.Open();
        await using var logger = new EventLogger(repo);
        var auth = await SignIn(repo, logger);
        var service = new HistoryService(repo, auth);
        await auth.CreateUserAsync("viewer", Password, role);
        auth.Logout();
        Assert.IsTrue(await auth.LoginAsync("viewer", Password));
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(async () => await service.SearchAsync(Filter));
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(async () => await service.ExportAsync(folder.CsvPath, Filter));
        Assert.IsFalse(File.Exists(folder.CsvPath));
    }

    [TestMethod]
    public async Task FirstStartCreatesSchemaAndReopeningKeepsAlarmActorAndOccurrenceTime()
    {
        using var folder = new ScratchDatabase();
        Assert.IsFalse(File.Exists(folder.DbPath));
        var repo = folder.Open();
        var occurrence = new DateTimeOffset(2026, 12, 1, 9, 17, 13, TimeSpan.FromHours(-5));
        await using (var logger = new EventLogger(repo))
        {
            var auth = await SignIn(repo, logger);
            var alarm = new Alarm(Guid.NewGuid(), AlarmKind.RoadRisk, "road-1", AlarmSeverity.Critical,
                "Icy road", "91", AlarmState.Acknowledged, occurrence.AddSeconds(-1), occurrence,
                AcknowledgedBy: auth.Current!.Username, AcknowledgedUtc: occurrence);
            using var bindings = new EventLogBindings(logger);
            bindings.LogAlarm(new AlarmChange(alarm, "Acknowledged", auth.Current.Username, occurrence));
        }

        using (var connection = new SqliteConnection($"Data Source={folder.DbPath};Pooling=False"))
        {
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT name FROM sqlite_master WHERE name IN ('Events','Users','Telemetry','Alarms','Commands','AuditLog','Decisions')";
            using var rows = cmd.ExecuteReader();
            var names = new List<string>();
            while (rows.Read()) names.Add(rows.GetString(0));
            CollectionAssert.AreEquivalent(new[] { "Events", "Users", "Telemetry", "Alarms", "Commands", "AuditLog", "Decisions" }, names);
        }

        var events = folder.Open().Query(new(DateTimeOffset.MinValue, DateTimeOffset.MaxValue), 0, 100);
        var acknowledged = events.Single(row => row.Type == "Alarm");
        Assert.AreEqual("road-1", acknowledged.Source);
        Assert.AreEqual("admin", acknowledged.User);
        Assert.AreEqual("Acknowledged", acknowledged.Message);
        Assert.AreEqual(occurrence.UtcDateTime, acknowledged.TimestampUtc.UtcDateTime);
        Assert.AreEqual(TimeSpan.Zero, acknowledged.TimestampUtc.Offset);
        Assert.IsTrue(events.Any(row => row.Type == "Audit" && row.User == "admin"));
    }

    private static async Task<AuthService> SignIn(SqliteEventRepository repo, EventLogger logger)
    {
        var auth = new AuthService(repo, logger);
        await auth.BootstrapAsync("admin", Password);
        Assert.IsTrue(await auth.LoginAsync("admin", Password));
        return auth;
    }

    private sealed class ScratchDatabase : IDisposable
    {
        private readonly string folder = Directory.CreateTempSubdirectory("watershield-sprint3-").FullName;
        public string DbPath => Path.Combine(folder, "events.db");
        public string CsvPath => Path.Combine(folder, "history.csv");

        public SqliteEventRepository Open()
        {
            var repository = new SqliteEventRepository(DbPath);
            repository.Initialize();
            return repository;
        }

        public void Dispose() => Directory.Delete(folder, true);
    }
}
