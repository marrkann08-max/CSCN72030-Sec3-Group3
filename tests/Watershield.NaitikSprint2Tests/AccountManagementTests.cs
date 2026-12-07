using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.History;
using Watershield.Core.Security;

namespace Watershield.NaitikSprint2Tests;

[TestClass]
public sealed class AccountManagementTests
{
    private const string Password = "Isolated-account-test-123!";

    [TestMethod]
    public async Task RoleChangesDisableAndReenableAffectActiveSessionsAndAreAuditedWithoutCredentials()
    {
        await using var fixture = new Fixture();
        Assert.IsTrue(await fixture.Admin.LoginAsync("admin", Password));
        var worker = new AuthService(fixture.Repository, fixture.Logger);
        Assert.IsTrue(await worker.LoginAsync("worker", Password));
        Assert.IsTrue(worker.Can("worker", Permission.Control));
        await fixture.Admin.UpdateAccountAsync("WORKER", UserRole.FieldCrew, true);
        Assert.IsFalse(worker.Can("worker", Permission.Control));
        Assert.AreEqual(UserRole.FieldCrew, worker.Current!.Role);
        Assert.IsTrue(worker.Can("worker", Permission.Map));
        await fixture.Admin.UpdateAccountAsync("worker", UserRole.FieldCrew, false);
        Assert.IsFalse(worker.Can("worker", Permission.Map)); Assert.IsNull(worker.Current);
        Assert.IsFalse(await worker.LoginAsync("worker", Password));
        await fixture.Admin.UpdateAccountAsync("worker", UserRole.Dispatcher, true);
        Assert.IsTrue(await worker.LoginAsync("worker", Password));
        Assert.IsTrue(worker.Can("worker", Permission.ApproveRecommendation));
        Assert.AreEqual(UserRole.Dispatcher, fixture.Admin.FindAccount("worker")!.Value.Role);
        var audit = fixture.Repository.Query(new(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, Source: "Authentication", Type: "Audit"), 0, 100)
            .Where(r => r.Message == "Account permissions updated").ToArray();
        Assert.HasCount(3, audit);
        Assert.IsTrue(audit.All(r => r.User == "admin" && !r.Payload.Contains(Password) && !r.Payload.Contains("PasswordHash")));
        StringAssert.Contains(audit[0].Payload, "OldRole"); StringAssert.Contains(audit[0].Payload, "NewEnabled");
    }

    [TestMethod]
    public async Task LastEnabledAdministratorCannotBeDisabledOrDemoted()
    {
        await using var fixture = new Fixture(); Assert.IsTrue(await fixture.Admin.LoginAsync("admin", Password));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => fixture.Admin.UpdateAccountAsync("admin", UserRole.Administrator, false));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => fixture.Admin.UpdateAccountAsync("admin", UserRole.Operator, true));
        Assert.IsTrue(fixture.Repository.FindUser("admin")!.Enabled);
        Assert.AreEqual("Administrator", fixture.Repository.FindUser("admin")!.Role);
    }

    [TestMethod]
    public async Task NonAdministratorCannotEditAtServiceOrRepositoryBoundary()
    {
        await using var fixture = new Fixture(); var worker = new AuthService(fixture.Repository, fixture.Logger);
        Assert.IsTrue(await worker.LoginAsync("worker", Password));
        await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() => worker.UpdateAccountAsync("worker", UserRole.Administrator, true));
        Assert.ThrowsExactly<UnauthorizedAccessException>(() => fixture.Repository.UpdateUser("worker", "worker", "Administrator", true));
        Assert.ThrowsExactly<ArgumentException>(() => fixture.Repository.UpdateUser("admin", "worker", "UnknownRole", true));
        Assert.IsTrue(await fixture.Admin.LoginAsync("admin", Password));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => fixture.Admin.UpdateAccountAsync("missing", UserRole.Operator, true));
        Assert.AreEqual("Operator", fixture.Repository.FindUser("worker")!.Role);
    }

    [TestMethod]
    public async Task AuditWriteFailureRollsBackPermissionChange()
    {
        await using var fixture = new Fixture(); Assert.IsTrue(await fixture.Admin.LoginAsync("admin", Password));
        using (var connection = new SqliteConnection("Data Source=" + fixture.Database + ";Pooling=False"))
        {
            connection.Open(); using var command = connection.CreateCommand();
            command.CommandText = "CREATE TRIGGER RejectAccountAudit BEFORE INSERT ON Events WHEN NEW.Message='Account permissions updated' BEGIN SELECT RAISE(ABORT,'audit unavailable'); END;";
            command.ExecuteNonQuery();
        }
        await Assert.ThrowsExactlyAsync<SqliteException>(() => fixture.Admin.UpdateAccountAsync("worker", UserRole.FieldCrew, false));
        var unchanged = fixture.Repository.FindUser("worker")!;
        Assert.AreEqual("Operator", unchanged.Role); Assert.IsTrue(unchanged.Enabled);
    }

    [TestMethod]
    public async Task CompetingAdministratorDemotionsPreserveOneEnabledAdministrator()
    {
        await using var fixture = new Fixture();
        fixture.Repository.AddUser(new("second", fixture.Repository.FindUser("admin")!.PasswordHash, "Administrator"));
        Task<bool> Demote(string actor) => Task.Run(() =>
        {
            try { fixture.Repository.UpdateUser(actor, actor, "Operator", true); return true; }
            catch (InvalidOperationException) { return false; }
        });
        bool[] results = await Task.WhenAll(Demote("admin"), Demote("second"));
        Assert.HasCount(1, results.Where(success => success));
        Assert.HasCount(1, new[] { "admin", "second" }.Select(name => fixture.Repository.FindUser(name)!).Where(u => u.Enabled && u.Role == "Administrator"));
    }

    [TestMethod]
    public void LegacyThreeColumnUserTableIsMigratedWithoutChangingHashesOrRoles()
    {
        string folder = Path.Combine(Path.GetTempPath(), "watershield-account-migration-" + Guid.NewGuid()); Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "legacy.db"); string hash = Passwords.Hash(Password);
            using (var connection = new SqliteConnection("Data Source=" + path + ";Pooling=False"))
            {
                connection.Open(); using var command = connection.CreateCommand();
                command.CommandText = "CREATE TABLE Users(Username TEXT PRIMARY KEY COLLATE NOCASE,PasswordHash TEXT NOT NULL,Role TEXT NOT NULL); INSERT INTO Users VALUES('legacy',$hash,'Administrator');";
                command.Parameters.AddWithValue("$hash", hash); command.ExecuteNonQuery();
            }
            var repository = new SqliteEventRepository(path); repository.Initialize(); repository.Initialize();
            var user = repository.FindUser("LEGACY")!;
            Assert.AreEqual(hash, user.PasswordHash); Assert.AreEqual("Administrator", user.Role); Assert.IsTrue(user.Enabled);
            Assert.IsTrue(Passwords.Verify(Password, user.PasswordHash));
            Assert.IsFalse(repository.TryBootstrap(new("other", hash, "Administrator")));
        }
        finally { Directory.Delete(folder, true); }
    }

    [TestMethod]
    public async Task PermissionLookupCannotRestoreASessionAfterConcurrentLogout()
    {
        await using var fixture = new Fixture();
        using var reached = new ManualResetEventSlim(); using var proceed = new ManualResetEventSlim();
        var paused = new PausedRepository(fixture.Repository, reached, proceed);
        var auth = new AuthService(paused, fixture.Logger);
        Assert.IsTrue(await auth.LoginAsync("worker", Password));
        paused.Pause = true;
        var lookup = Task.Run(() => auth.Can("worker", Permission.Control));
        try
        {
            Assert.IsTrue(await Task.Run(() => reached.Wait(TimeSpan.FromSeconds(5))));
            auth.Logout(); proceed.Set();
            Assert.IsFalse(await lookup); Assert.IsNull(auth.Current);
        }
        finally { proceed.Set(); await lookup; }
    }

    private sealed class PausedRepository(IEventRepository inner, ManualResetEventSlim reached, ManualResetEventSlim proceed) : IEventRepository
    {
        public volatile bool Pause;
        public void Initialize() => inner.Initialize();
        public void Append(EventRecord item) => inner.Append(item);
        public HistoryFilter CaptureHistorySnapshot(HistoryFilter filter) => inner.CaptureHistorySnapshot(filter);
        public IReadOnlyList<EventRecord> Query(HistoryFilter filter, int offset, int limit) => inner.Query(filter, offset, limit);
        public void Visit(HistoryFilter filter, Action<EventRecord> read) => inner.Visit(filter, read);
        public StoredUser? FindUser(string username)
        {
            var result = inner.FindUser(username);
            if (Pause) { reached.Set(); if (!proceed.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException(); }
            return result;
        }
        public bool HasUsers() => inner.HasUsers();
        public bool TryBootstrap(StoredUser administrator) => inner.TryBootstrap(administrator);
        public void AddUser(StoredUser user) => inner.AddUser(user);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly string folder = Path.Combine(Path.GetTempPath(), "watershield-account-tests-" + Guid.NewGuid());
        public string Database => Path.Combine(folder, "events.db");
        public SqliteEventRepository Repository { get; }
        public EventLogger Logger { get; }
        public AuthService Admin { get; }
        public Fixture()
        {
            Directory.CreateDirectory(folder); Repository = new(Database); Repository.Initialize();
            string hash = Passwords.Hash(Password); Repository.TryBootstrap(new("admin", hash, "Administrator"));
            Repository.AddUser(new("worker", hash, "Operator"));
            Logger = new(Repository); Admin = new(Repository, Logger);
        }
        public async ValueTask DisposeAsync() { await Logger.DisposeAsync(); Directory.Delete(folder, true); }
    }
}
