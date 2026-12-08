using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Alarms;
using Watershield.Core.Contracts;
using Watershield.Core.Controls;
using Watershield.Core.History;
using Watershield.Core.Mapping;
using Watershield.Core.Public;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;
using Watershield.Devices.Muhammad;

namespace Watershield.DeviceTests.Keshav;

/// <summary>Real CSV/system/SQLite checks for T50; GUI rehearsal remains a separate manual check.</summary>
[TestClass]
public sealed class Sprint3ScenarioTests
{
    private const string Actor = "system-test-operator";
    private static string Scenario(string name) => Path.Combine(AppContext.BaseDirectory, "scenarios", name);
    private static RoadSegment[] Roads() => RoadNetwork.Load(Path.Combine(AppContext.BaseDirectory, "system-data", "roads.geojson"));
    private static RiskEngine Engine() => new(RiskOptions.Load(Path.Combine(AppContext.BaseDirectory, "system-data", "risk.json")));

    [TestMethod]
    [DataRow("light-snow")]
    [DataRow("heavy-snow")]
    [DataRow("freezing-rain")]
    public async Task PollingControlsAlarmsAndSqliteStayConnected(string scenario)
    {
        var roads = Roads();
        string monitored = roads[0].Id;
        var devices = DeviceFactory.Create(Scenario(scenario), monitored, roads.Select(r => r.Id));
        var controls = new OperatorControls((actor, _) => actor == Actor);
        var alarms = new AlarmManager(actor => actor == Actor);
        string database = Path.Combine(Path.GetTempPath(), "watershield-system-" + Guid.NewGuid().ToString("N"), "events.db");
        try
        {
            var repository = new SqliteEventRepository(database);
            repository.Initialize();
            var logger = new EventLogger(repository);
            try
            {
                using var bindings = new EventLogBindings(logger);
                await using var manager = new SystemManager(devices, roads.Select(r => r.Id), Engine(), TimeSpan.FromSeconds(2));
                bindings.Attach(manager); bindings.Attach(alarms); bindings.Attach(controls);
                var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                int cycles = 0;
                manager.PollingFailed += error => done.TrySetException(error);
                manager.CycleCompleted += snapshot =>
                {
                    try
                    {
                        Assert.HasCount(13, snapshot.Devices);
                        Assert.IsTrue(snapshot.Devices.All(d => d.Status == DeviceStatus.Online && d.Quality == TelemetryQuality.Ok));
                        var risk = snapshot.Risks[monitored];
                        Assert.IsTrue(risk.IsAvailable && risk.Score is >= 0 and <= 100);
                        Assert.IsTrue(snapshot.Risks.Where(pair => pair.Key != monitored).All(pair => !pair.Value.IsAvailable));
                        alarms.Update(snapshot);
                        var map = new MapViewModel(roads); map.Update(snapshot); map.Select(monitored);
                        Assert.AreEqual(risk.Score, map.Selected!.Score);
                        Assert.AreNotEqual("Conditions unavailable", PublicRoadStatusMapper.Map(roads, snapshot)[0].Condition);
                        if (risk.Score >= 60)
                            Assert.IsTrue(alarms.GetAll().Any(a => a.Source == monitored && a.State != AlarmState.Cleared));

                        IActuator Device(string id) => (IActuator)devices.Single(d => d.DeviceId == id);
                        ControlFeedback Send(string id, string action, string value, bool confirm = true, string actor = Actor) =>
                            controls.Submit(new(Device(id), action, value, "System acceptance check"), actor, _ => confirm);
                        if (cycles++ == 0)
                        {
                            Assert.AreEqual(CommandOutcome.Success, Send("blade", "SetBlade", "DOWN").Result!.Outcome);
                            Assert.IsTrue(Send("blade", "SetBlade", "UP", false).Cancelled);
                            Assert.AreEqual(CommandOutcome.Success, Send("salt", "SetSaltRate", "60").Result!.Outcome);
                            Assert.AreEqual(CommandOutcome.Rejected, Send("salt", "SetSaltRate", "130").Result!.Outcome);
                            Assert.AreEqual(CommandOutcome.Rejected, Send("blade", "SetBlade", "UP", actor: "unauthorized").Result!.Outcome);
                            var alarm = alarms.GetAll().FirstOrDefault(a => a.State == AlarmState.ActiveUnacknowledged);
                            if (alarm is not null) Assert.IsTrue(alarms.Acknowledge(alarm.Id, Actor));
                        }
                        else
                        {
                            Assert.AreEqual("DOWN", snapshot.Devices.Single(d => d.DeviceId == "blade").LatestPacket!.Values["blade_state"].Value);
                            Assert.AreEqual(60, snapshot.Devices.Single(d => d.DeviceId == "salt").LatestPacket!.Values["salt_rate"].Value);
                        }
                        if (cycles >= 3) done.TrySetResult();
                    }
                    catch (Exception error) { done.TrySetException(error); }
                };
                await manager.StartAsync();
                await done.Task.WaitAsync(TimeSpan.FromSeconds(20));
                await manager.StopAsync();
                Assert.IsTrue(devices.All(d => d.Status == DeviceStatus.Offline));
            }
            finally { await logger.DisposeAsync(); }

            // Reopen the file through a new repository after the asynchronous writer has drained.
            var reopened = new SqliteEventRepository(database);
            var rows = reopened.Query(new(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(1)), 0, 1000);
            Assert.IsGreaterThanOrEqualTo(39, rows.Count(row => row.Type == "Telemetry"));
            Assert.IsGreaterThanOrEqualTo(roads.Length * 3, rows.Count(row => row.Type == "Risk"));
            Assert.IsGreaterThanOrEqualTo(4, rows.Count(row => row.Type == "Command" && row.User == Actor));
            Assert.IsTrue(rows.Any(row => row.Type == "Command" && row.User == "unauthorized"));
            Assert.IsTrue(rows.Any(row => row.Type == "Alarm"));
            Console.WriteLine($"PASS {scenario}: 3 polling cycles, shared feedback, map/risk, alarms and {rows.Count} persisted records.");
        }
        finally
        {
            foreach (var device in devices) device.Shutdown();
            string directory = Path.GetFullPath(Path.GetDirectoryName(database)!);
            string tempRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!directory.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase)
                || !Path.GetFileName(directory).StartsWith("watershield-system-", StringComparison.Ordinal))
                throw new InvalidOperationException("Refusing to remove a directory outside this test's temporary data.");
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    [DataRow("light-snow")]
    [DataRow("heavy-snow")]
    [DataRow("freezing-rain")]
    public void AllScenarioRowsReplayAndOneOfflineDeviceDoesNotStopOthers(string scenario)
    {
        var roads = Roads();
        var devices = DeviceFactory.Create(Scenario(scenario), roads[0].Id, roads.Select(r => r.Id));
        try
        {
            foreach (var device in devices) device.Initialize();
            var telemetry = new TelemetryManager(devices, TimeSpan.FromSeconds(2));
            // Current files contain 50 or 60 data rows. Poll beyond the longest file to exercise wraparound.
            int rows = Directory.GetFiles(Scenario(scenario), "*.csv").Max(file => File.ReadLines(file).Count() - 1);
            double[] expectedSnow = File.ReadLines(Path.Combine(Scenario(scenario), "snow-depth.csv")).Skip(1)
                .Select(row => double.TryParse(row, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double n) ? n : double.NaN)
                .Where(n => double.IsFinite(n) && n >= 0).ToArray();
            Assert.IsNotEmpty(expectedSnow);
            for (int i = 0; i <= rows; i++)
            {
                var snapshot = telemetry.Poll();
                Assert.HasCount(13, snapshot);
                Assert.IsTrue(snapshot.All(d => d.Status == DeviceStatus.Online && d.Quality == TelemetryQuality.Ok));
                Assert.AreEqual(expectedSnow[i % expectedSnow.Length],
                    snapshot.Single(d => d.DeviceId == "snow-depth").LatestPacket!.Values["snow_depth"].Value);
                var risk = Engine().Evaluate(roads[0].Id, snapshot.Select(d => new DeviceReading(d.LatestPacket!, d.Status)), TimeSpan.FromSeconds(2));
                Assert.IsTrue(risk.IsAvailable && risk.Score is >= 0 and <= 100);
            }
            devices.Single(d => d.DeviceId == "humidity").Shutdown();
            var afterFault = telemetry.Poll();
            Assert.AreEqual(TelemetryQuality.Fault, afterFault.Single(d => d.DeviceId == "humidity").Quality);
            Assert.IsTrue(afterFault.Where(d => d.DeviceId != "humidity").All(d => d.Quality == TelemetryQuality.Ok));
            var unavailable = Engine().Evaluate(roads[0].Id, afterFault.Select(d => new DeviceReading(
                d.LatestPacket! with { Quality = d.Quality }, d.Status)), TimeSpan.FromSeconds(2));
            Assert.IsFalse(unavailable.IsAvailable);
            var alarms = new AlarmManager(_ => true);
            alarms.Update(new(afterFault, new Dictionary<string, RiskAssessment> { [roads[0].Id] = unavailable }, DateTimeOffset.UtcNow));
            Assert.IsTrue(alarms.GetAll().Any(a => a.Source == "humidity" && a.Kind == AlarmKind.DeviceHealth));
            Console.WriteLine($"PASS {scenario}: {rows + 1} accelerated CSV cycles and isolated offline humidity fault.");
        }
        finally { foreach (var device in devices) device.Shutdown(); }
    }
}
