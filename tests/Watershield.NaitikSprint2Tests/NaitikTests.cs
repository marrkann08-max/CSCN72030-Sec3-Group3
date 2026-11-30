using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.App.History;
using Watershield.Core.Contracts;
using Watershield.Core.Alarms;
using Watershield.Core.History;
using Watershield.Core.Risk;
using Watershield.Core.Security;

[TestClass]
public sealed class NaitikTests
{
    private sealed class Store : IDisposable
    {
        private readonly SqliteConnection anchor;

        public SqliteEventRepository Repository { get; }

        public Store()
        {
            string connectionString =
                $"Data Source=test-{Guid.NewGuid():N};"
                + "Mode=Memory;Cache=Shared;"
                + "Pooling=False;Default Timeout=1";

            anchor = new SqliteConnection(connectionString);
            anchor.Open();

            Repository = new SqliteEventRepository(
                connectionString, true);

            Repository.Initialize();
        }

        public void Dispose() => anchor.Dispose();
    }

    private static readonly DateTimeOffset Time =
        DateTimeOffset.Parse("2026-11-01T08:00:00Z");

    private static HistoryFilter Filter =>
        new(Time.AddHours(-1), Time.AddHours(1));

    private static EventRecord Item(
        string id, string severity = "Critical",
        string source = "R-01") =>
        new(
            id, Time, source, "Alarm", severity,
            "Adil", "Raised, then acknowledged", "{}");

    private static async Task<AuthService> Administrator(
        Store store, EventLogger logger)
    {
        var auth = new AuthService(store.Repository, logger);

        await auth.BootstrapAsync(
            "admin", "Strong-demo-password!");

        Assert.IsTrue(await auth.LoginAsync(
            "admin", "Strong-demo-password!"));

        return auth;
    }

    [TestMethod]
    public void FirstStartCreatesPersistentDatabase()
    {
        string folder = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString("N"));

        string path = Path.Combine(folder, "events.db");

        try
        {
            var repository =
                new SqliteEventRepository(path);

            repository.Initialize();
            repository.Append(Item("a"));

            Assert.IsTrue(File.Exists(path));

            var reopened = new SqliteEventRepository(path);

            Assert.HasCount(
                1, reopened.Query(Filter, 0, 100));

            reopened.Append(Item("a"));

            Assert.HasCount(
                1, reopened.Query(Filter, 0, 100));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    public void FiltersAndPagingUseParametersAndUtc()
    {
        using var store = new Store();

        for (int i = 0; i < 1000; i++)
            store.Repository.Append(Item(
                i.ToString("D4"),
                i % 2 == 0 ? "Critical" : "Warning"));

        var filter = Filter with
        {
            Severity = "Critical",
            Type = "Alarm",
            Source = "R-01"
        };

        Assert.HasCount(
            100, store.Repository.Query(filter, 0, 100));

        Assert.HasCount(
            0, store.Repository.Query(filter, 500, 100));

        Assert.HasCount(
            0,
            store.Repository.Query(
                filter with { Source = "' OR 1=1 --" },
                0, 100));

        var offsetTime =
            Time.ToOffset(TimeSpan.FromHours(-5));

        Assert.HasCount(
            500,
            store.Repository.Query(
                filter with
                {
                    FromUtc = offsetTime,
                    ToUtc = offsetTime
                },
                0, 1000));
    }

    [TestMethod]
    public void PasswordsAreSaltedAndVerified()
    {
        string first =
            Passwords.Hash("Strong-demo-password!");

        string second =
            Passwords.Hash("Strong-demo-password!");

        Assert.AreNotEqual(first, second);

        Assert.IsTrue(Passwords.Verify(
            "Strong-demo-password!", first));

        Assert.IsFalse(Passwords.Verify(
            "Wrong-password!", first));

        Assert.IsFalse(Passwords.Verify(
            "Strong-demo-password!", "malformed"));
    }

    [TestMethod]
    public async Task LoginRolesLogoutAndFailedAttemptsAreAudited()
    {
        using var store = new Store();

        await using var logger =
            new EventLogger(store.Repository);

        var auth = await Administrator(store, logger);

        await auth.CreateUserAsync(
            "crew", "Another-demo-password!",
            UserRole.FieldCrew);

        Assert.IsTrue(await auth.LoginAsync(
            "crew", "Another-demo-password!"));

        Assert.IsFalse(auth.Can(
            "crew", Permission.Control));

        Assert.IsFalse(auth.Can(
            "crew", Permission.ManageUsers));

        Assert.IsTrue(auth.Can(
            "crew", Permission.Map));

        await Assert.ThrowsExactlyAsync<
            UnauthorizedAccessException>(() =>
                auth.CreateUserAsync(
                    "x", "Another-demo-password!",
                    UserRole.Administrator));

        auth.Logout();

        Assert.IsFalse(auth.Can(
            "crew", Permission.Map));

        Assert.IsFalse(await auth.LoginAsync(
            "crew", "Wrong-password!"));

        Assert.IsNull(auth.Current);

        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(10));

        await logger.FlushAsync(timeout.Token);

        var rows = store.Repository.Query(
            new HistoryFilter(
                DateTimeOffset.UtcNow.AddMinutes(-1),
                DateTimeOffset.UtcNow.AddMinutes(1),
                Type: "Audit"),
            0, 100);

        Assert.IsTrue(rows.Any(
            row => row.Message == "Login failed"));

        Assert.IsFalse(rows.Any(
            row => row.Payload.Contains(
                "Another-demo-password!")));
    }

    [TestMethod]
    public async Task LockedDatabaseQueuesThenRecovers()
    {
        string folder = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(folder);

        string path = Path.Combine(folder, "events.db");

        try
        {
            var repository =
                new SqliteEventRepository(path);

            repository.Initialize();

            using var blocker = new SqliteConnection(
                $"Data Source={path};Pooling=False");

            blocker.Open();

            using var transaction =
                blocker.BeginTransaction();

            using var command = blocker.CreateCommand();

            command.Transaction = transaction;

            command.CommandText = """
                INSERT INTO Events VALUES(
                    'lock','x','x','Audit',
                    'Info','x','x','{}'
                );
                """;

            command.ExecuteNonQuery();

            await using var logger =
                new EventLogger(repository);

            var warning = new TaskCompletionSource(
                TaskCreationOptions
                    .RunContinuationsAsynchronously);

            logger.StatusChanged += message =>
            {
                if (message.Contains("unavailable"))
                    warning.TrySetResult();
            };

            Assert.IsTrue(logger.Log(
                "R-01", "Alarm", "Critical",
                "System", "Raised"));

            await warning.Task.WaitAsync(
                TimeSpan.FromSeconds(8));

            Assert.AreEqual(1, logger.Pending);

            transaction.Rollback();

            using var timeout = new CancellationTokenSource(
                TimeSpan.FromSeconds(10));

            await logger.FlushAsync(timeout.Token);

            Assert.HasCount(
                1,
                repository.Query(
                    new HistoryFilter(
                        DateTimeOffset.UtcNow.AddMinutes(-1),
                        DateTimeOffset.UtcNow.AddMinutes(1)),
                    0, 100));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    public async Task ExportIncludesEveryFilteredPageAndQuotesCells()
    {
        using var store = new Store();

        await using var logger =
            new EventLogger(store.Repository);

        var auth = await Administrator(store, logger);

        var service =
            new HistoryService(store.Repository, auth);

        for (int i = 0; i < 1003; i++)
            store.Repository.Append(
                Item(i.ToString("D4")));

        string path = Path.GetTempFileName();

        try
        {
            Assert.AreEqual(
                1003,
                await service.ExportAsync(path, Filter));

            Assert.AreEqual(
                1004,
                File.ReadAllLines(path).Length);

            StringAssert.Contains(
                File.ReadAllLines(path)[1],
                "\"Raised, then acknowledged\"");

            Assert.AreEqual(
                "\"'=1+1\"",
                HistoryService.Cell("=1+1"));

            Assert.AreEqual(
                "\"a\"\"b\"",
                HistoryService.Cell("a\"b"));

            auth.Logout();

            Assert.ThrowsExactly<
                UnauthorizedAccessException>(() =>
                    service.SearchAsync(Filter));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public async Task AlarmTransitionsPersistAsSeparateRecords()
    {
        using var store = new Store();

        await using var logger =
            new EventLogger(store.Repository);

        var manager = new AlarmManager(_ => true);

        manager.Changed += change => logger.Log(
            change.Alarm.Source,
            "Alarm",
            change.Alarm.Severity.ToString(),
            change.User,
            change.Transition,
            change);

        manager.Update(new(
            [],
            new Dictionary<string, RiskAssessment>
            {
                ["R-01"] = new(
                    "R-01", 90, RiskLevel.Critical,
                    new Dictionary<string, TelemetryValue>(),
                    DateTimeOffset.UtcNow)
            },
            DateTimeOffset.UtcNow));

        manager.Acknowledge(
            manager.GetAll().Single().Id, "Adil");

        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(10));

        await logger.FlushAsync(timeout.Token);

        var rows = store.Repository.Query(
            new HistoryFilter(
                DateTimeOffset.UtcNow.AddMinutes(-1),
                DateTimeOffset.UtcNow.AddMinutes(1),
                Type: "Alarm"),
            0, 100);

        Assert.HasCount(2, rows);

        Assert.IsTrue(rows.Any(row =>
            row.User == "Adil"
            && row.Message == "Acknowledged"));
    }


    [TestMethod]
    public async Task HistoryViewModelPagesAndReportsNoResults()
    {
        using var store = new Store();

        await using var logger =
            new EventLogger(store.Repository);

        var auth = await Administrator(store, logger);

        var model = new HistoryViewModel(
            new HistoryService(store.Repository, auth));

        await model.SearchAsync(Filter);

        Assert.AreEqual(
            "No records found.", model.Message);

        for (int i = 0; i < 101; i++)
            store.Repository.Append(
                Item(i.ToString("D4")));

        await model.SearchAsync(Filter);

        Assert.HasCount(100, model.Rows);
        Assert.IsTrue(model.HasNext);

        await model.MoveAsync(1);

        Assert.HasCount(1, model.Rows);
        Assert.IsTrue(model.HasPrevious);

        await model.MoveAsync(-1);

        Assert.HasCount(100, model.Rows);
    }
    [TestMethod]
    public async Task SharedDevicesPermissionsCommandsAndHistoryWorkTogether()
    {
        using var store = new Store();
        await using var logger = new EventLogger(store.Repository);
        var auth = await Administrator(store, logger);
        await auth.CreateUserAsync("crew", "Another-demo-password!", UserRole.FieldCrew);
        var devices = Watershield.Devices.Muhammad.DeviceFactory.Create(
            Path.Combine(AppContext.BaseDirectory, "data", "scenarios", "light-snow"), "R-01", ["R-01"]);
        await using var system = new Watershield.Core.Telemetry.SystemManager(
            devices, ["R-01"], new Watershield.Core.Risk.RiskEngine(), TimeSpan.FromSeconds(30));
        using var bindings = new EventLogBindings(logger);
        bindings.Attach(system);
        var firstCycle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        system.CycleCompleted += _ => firstCycle.TrySetResult();
        await system.StartAsync();
        await firstCycle.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var controls = new Watershield.Core.Controls.OperatorControls((actor, _) => auth.Can(actor, Permission.Control));
        bindings.Attach(controls);
        var request = new Watershield.Core.Controls.ControlRequest(
            (IActuator)devices.Single(device => device.DeviceId == "sign"), "SetMessage", "ICY ROAD AHEAD", "Warn road users");
        Assert.IsTrue(await auth.LoginAsync("crew", "Another-demo-password!"));
        Assert.AreEqual(CommandOutcome.Rejected, controls.Submit(request, "crew", _ => true).Result!.Outcome);
        Assert.IsTrue(await auth.LoginAsync("admin", "Strong-demo-password!"));
        Assert.IsTrue(controls.Submit(request, "admin", _ => false).Cancelled);
        Assert.AreEqual(CommandOutcome.Success, controls.Submit(request, "admin", _ => true).Result!.Outcome);
        await system.StopAsync();
        await logger.FlushAsync().WaitAsync(TimeSpan.FromSeconds(10));
        var recent = new HistoryFilter(DateTimeOffset.UtcNow.AddMinutes(-2), DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.HasCount(13, store.Repository.Query(recent with { Type = "Telemetry" }, 0, 100));
        Assert.HasCount(1, store.Repository.Query(recent with { Type = "Risk" }, 0, 100));
        var commands = store.Repository.Query(recent with { Type = "Command" }, 0, 100);
        Assert.HasCount(3, commands);
        Assert.AreEqual("crew", commands.Single(row => row.Severity == "Warning").User);
    }

    [TestMethod]
    public async Task BootstrapIsAtomicAcrossRepositoryConnections()
    {
        using var store = new Store();
        var results = await Task.WhenAll(
            Task.Run(() => store.Repository.TryBootstrap(new("admin-a", "hash-a", "Administrator"))),
            Task.Run(() => store.Repository.TryBootstrap(new("admin-b", "hash-b", "Administrator"))));
        Assert.AreEqual(1, results.Count(created => created));
        Assert.IsTrue(store.Repository.HasUsers());
    }

    [TestMethod]
    public void InvalidHistoryRangesAndPageSizesAreRejected()
    {
        using var store = new Store();
        Assert.ThrowsExactly<ArgumentException>(() => store.Repository.Query(Filter, -1, 100));
        Assert.ThrowsExactly<ArgumentException>(() => store.Repository.Query(Filter, 0, 0));
        Assert.ThrowsExactly<ArgumentException>(() => store.Repository.Query(Filter, 0, 1001));
        Assert.ThrowsExactly<ArgumentException>(() => store.Repository.Query(Filter with { FromUtc = Time.AddDays(2) }, 0, 100));
    }

}
