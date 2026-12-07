using System.Collections.Concurrent;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Alarms;
using Watershield.Core.Contracts;
using Watershield.Core.Controls;
using Watershield.Core.History;
using Watershield.Core.Risk;
using Watershield.Core.Security;
using Watershield.Core.Telemetry;
using Watershield.App.History;

namespace Watershield.NaitikSprint2Tests;

[TestClass]
public sealed class ServiceTests
{
    [TestMethod]
    [DataRow("2026-01-15T12:00:00Z", "2026-01-15 07:00:00 -05:00")]
    [DataRow("2026-07-15T12:00:00Z", "2026-07-15 08:00:00 -04:00")]
    public void HistoryDisplaysEasternTimeWithDaylightSaving(string utc, string expected) =>
        Assert.AreEqual(expected, HistoryDisplay.FormatTimestamp(DateTimeOffset.Parse(utc)));

    private sealed class Store : IEventRepository
    {
        public ConcurrentQueue<EventRecord> Events { get; } = new();
        private readonly Dictionary<string, StoredUser> users = new(StringComparer.OrdinalIgnoreCase);
        public int Failures;
        public void Initialize() { }
        public void Append(EventRecord item)
        {
            if (Interlocked.Decrement(ref Failures) >= 0) throw new IOException("Temporary database outage");
            Events.Enqueue(item);
        }
        public HistoryFilter CaptureHistorySnapshot(HistoryFilter filter) => filter;
        public IReadOnlyList<EventRecord> Query(HistoryFilter filter, int offset, int limit)
        {
            if (filter.FromUtc > filter.ToUtc || offset < 0 || limit is < 1 or > 1000) throw new ArgumentException("Invalid filter");
            return Events.Where(e => e.TimestampUtc >= filter.FromUtc && e.TimestampUtc <= filter.ToUtc
                && (filter.Source is null || e.Source == filter.Source)
                && (filter.Severity is null || e.Severity == filter.Severity)
                && (filter.Type is null || e.Type == filter.Type))
                .OrderBy(e => e.TimestampUtc).ThenBy(e => e.Id).Skip(offset).Take(limit).ToArray();
        }
        public void Visit(HistoryFilter filter, Action<EventRecord> read)
        {
            if (filter.FromUtc > filter.ToUtc) throw new ArgumentException("Invalid filter");
            foreach (var item in Query(filter, 0, 1000)) read(item);
        }
        public StoredUser? FindUser(string username) { lock (users) return users.GetValueOrDefault(username); }
        public bool HasUsers() { lock (users) return users.Count > 0; }
        public bool TryBootstrap(StoredUser administrator)
        {
            lock (users) { if (users.Count > 0) return false; users.Add(administrator.Username, administrator); return true; }
        }
        public void AddUser(StoredUser user) { lock (users) users.Add(user.Username, user); }
    }

    private static HistoryFilter All => new(DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
    private static async Task<AuthService> Admin(Store store, EventLogger logger)
    {
        var auth = new AuthService(store, logger);
        await auth.BootstrapAsync("admin", "Test-password-123!");
        Assert.IsTrue(await auth.LoginAsync("ADMIN", "Test-password-123!"));
        return auth;
    }

    [TestMethod]
    [DataRow(UserRole.Operator, true, false, false)]
    [DataRow(UserRole.Dispatcher, true, false, true)]
    [DataRow(UserRole.FieldCrew, false, false, false)]
    [DataRow(UserRole.Administrator, true, true, true)]
    public void RolesRestrictActions(UserRole role, bool control, bool history, bool approve)
    {
        var session = new UserSession("user", role);
        Assert.IsTrue(session.Allows(Permission.Map));
        Assert.AreEqual(control, session.Allows(Permission.Control));
        Assert.AreEqual(control, session.Allows(Permission.Acknowledge));
        Assert.AreEqual(history, session.Allows(Permission.History));
        Assert.AreEqual(history, session.Allows(Permission.ManageUsers));
        Assert.AreEqual(approve, session.Allows(Permission.ApproveRecommendation));
        Assert.IsFalse(session.Allows((Permission)999));
    }

    [TestMethod]
    [DataRow("x")]
    [DataRow("            ")]
    public void RejectsWeakPasswords(string password) => Assert.ThrowsExactly<ArgumentException>(() => Passwords.Hash(password));

    [TestMethod]
    [DataRow("")]
    [DataRow("bad")]
    [DataRow("99999999.AA==.AA==")]
    [DataRow("600000.!.!")]
    public void CorruptHashesDenyLogin(string hash) => Assert.IsFalse(Passwords.Verify("Test-password-123!", hash));

    [TestMethod]
    public async Task BootstrapIsOneTimeAndDeniesSpoofedActors()
    {
        var store = new Store();
        await using var logger = new EventLogger(store);
        var auth = await Admin(store, logger);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => auth.BootstrapAsync("other", "Test-password-123!"));
        Assert.IsFalse(auth.Can("someone-else", Permission.Control));
        auth.Logout();
        Assert.ThrowsExactly<UnauthorizedAccessException>(() => auth.Require(Permission.Control));
        Assert.IsFalse(await auth.LoginAsync("admin", "bad-password"));
        await logger.FlushAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsTrue(store.Events.Any(e => e.Message == "Login failed" && e.User == "admin"));
        Assert.IsFalse(store.Events.Any(e => e.Payload.Contains("password", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public async Task LoggerRetriesWithoutBlockingTheCaller()
    {
        var store = new Store { Failures = 1 };
        await using var logger = new EventLogger(store);
        var warning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        logger.StatusChanged += message => { if (message.Contains("unavailable")) warning.TrySetResult(); };
        Assert.IsTrue(logger.Log("R-01", "Alarm", "Critical", "System", "Raised"));
        await warning.Task.WaitAsync(TimeSpan.FromSeconds(3));
        await logger.FlushAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual(0, logger.Pending);
        Assert.HasCount(1, store.Events);
    }

    [TestMethod]
    public async Task BrokenStatusObserverCannotStopPersistence()
    {
        var store = new Store { Failures = 1 };
        await using var logger = new EventLogger(store);
        logger.StatusChanged += _ => throw new InvalidOperationException("UI observer failed");
        Assert.IsTrue(logger.Log("R-01", "Alarm", "High", "System", "Raised"));
        await logger.FlushAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.HasCount(1, store.Events);
    }

    [TestMethod]
    public async Task CompletedLoggerRejectsNewEvents()
    {
        var store = new Store();
        var logger = new EventLogger(store);
        logger.Log("R-01", "Audit", "Info", "user", "Last event");
        await logger.DisposeAsync();
        Assert.IsFalse(logger.Log("R-01", "Audit", "Info", "user", "Too late"));
        Assert.AreEqual(0, logger.Pending);
        Assert.HasCount(1, store.Events);
    }

    [TestMethod]
    public async Task FutureOnlyExportProducesHeaderAndPreservesTheChosenRange()
    {
        var store = new Store();
        await using var logger = new EventLogger(store);
        var auth = await Admin(store, logger);
        var service = new HistoryService(store, auth);
        string path = Path.GetTempFileName();
        try
        {
            Assert.AreEqual(0, await service.ExportAsync(path, new(DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(2))));
            Assert.HasCount(1, File.ReadAllLines(path));
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public async Task FailedExportPreservesTheExistingFile()
    {
        var store = new Store();
        await using var logger = new EventLogger(store);
        var service = new HistoryService(store, await Admin(store, logger));
        string path = Path.GetTempFileName();
        await File.WriteAllTextAsync(path, "Existing report");
        try
        {
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.ExportAsync(path, new(DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow)));
            Assert.AreEqual("Existing report", await File.ReadAllTextAsync(path));
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    [DataRow("=1+1", "\"'=1+1\"")]
    [DataRow("\t=1+1", "\"'\t=1+1\"")]
    [DataRow("a\"b", "\"a\"\"b\"")]
    [DataRow("line1\nline2", "\"line1\nline2\"")]
    [DataRow("", "\"\"")]
    public void CsvEscapesFormulasQuotesAndNewlines(string value, string expected) => Assert.AreEqual(expected, HistoryService.Cell(value));

    [TestMethod]
    public async Task AlarmRaiseAcknowledgeAndClearAreStoredSeparately()
    {
        var store = new Store();
        await using var logger = new EventLogger(store);
        using var bindings = new EventLogBindings(logger);
        var alarms = new AlarmManager(user => user == "dispatcher");
        bindings.Attach(alarms);
        SystemSnapshot Snapshot(int score) => new([], new Dictionary<string, RiskAssessment>
        {
            ["R-01"] = new("R-01", score, score >= 80 ? RiskLevel.Critical : RiskLevel.Normal,
                new Dictionary<string, TelemetryValue>(), DateTimeOffset.UtcNow)
        }, DateTimeOffset.UtcNow);
        alarms.Update(Snapshot(90));
        alarms.Acknowledge(alarms.GetAll().Single().Id, "dispatcher");
        alarms.Update(Snapshot(20));
        await logger.FlushAsync().WaitAsync(TimeSpan.FromSeconds(5));
        CollectionAssert.AreEquivalent(new[] { "Raised", "Acknowledged", "Cleared" }, store.Events.Select(e => e.Message).ToArray());
        Assert.AreEqual("dispatcher", store.Events.Single(e => e.Message == "Acknowledged").User);
    }

    [TestMethod]
    public async Task EmptyHistoryAndPagingBoundaries()
    {
        var store = new Store();
        await using var logger = new EventLogger(store);
        var service = new HistoryService(store, await Admin(store, logger));
        var vm = new HistoryViewModel(service);
        await vm.SearchAsync(All with { Type = "Telemetry" });
        Assert.AreEqual("No records found.", vm.Message);
        for (int i = 0; i < 101; i++) store.Events.Enqueue(new(i.ToString("D4"), DateTimeOffset.UtcNow, "S", "Telemetry", "Info", "System", "Reading", "{}"));
        await vm.SearchAsync(All with { Type = "Telemetry" });
        Assert.HasCount(100, vm.Rows);
        Assert.IsTrue(vm.HasNext);
        await vm.MoveAsync(1);
        Assert.HasCount(1, vm.Rows);
        Assert.IsFalse(vm.HasNext);
        Assert.IsTrue(vm.HasPrevious);
        await vm.MoveAsync(-1);
        Assert.HasCount(100, vm.Rows);
    }
}
