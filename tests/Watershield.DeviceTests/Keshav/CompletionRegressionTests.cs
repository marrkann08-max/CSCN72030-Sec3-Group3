using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Alarms;
using Watershield.Core.Contracts;
using Watershield.Core.Crew;
using Watershield.Core.History;
using Watershield.Core.Mapping;
using Watershield.Core.Risk;
using Watershield.Core.Security;
using Watershield.Core.Telemetry;
using Watershield.Devices.Keshav;

namespace Watershield.DeviceTests.Keshav;

[TestClass]
public sealed class CompletionRegressionTests
{
    [TestMethod]
    public void AlarmsFollowConfiguredLevelsInsteadOfHardCodedScoreThresholds()
    {
        var now = DateTimeOffset.UtcNow; var alarms = new AlarmManager(_ => true);
        SystemSnapshot Snapshot(int score, RiskLevel level) => new([], new Dictionary<string, RiskAssessment>
            { ["road"] = new("road", score, level, new Dictionary<string, TelemetryValue>(), now) }, now);
        alarms.Update(Snapshot(55, RiskLevel.High)); Assert.AreEqual(AlarmSeverity.High, alarms.GetAll().Single().Severity);
        alarms.Update(Snapshot(70, RiskLevel.Critical)); Assert.AreEqual(AlarmSeverity.Critical, alarms.GetAll().Single().Severity);
        alarms.Update(Snapshot(65, RiskLevel.Elevated)); Assert.AreEqual(AlarmState.Cleared, alarms.GetAll().Single().State);
    }

    [TestMethod]
    public void AuthorizedRouteChangeUpdatesOnlyCrewForThatVehicle()
    {
        string folder = Path.Combine(Path.GetTempPath(), "watershield-crew-sync-" + Guid.NewGuid());
        try
        {
            var store = new CrewAssignmentStore(Path.Combine(folder, "crew.json"));
            var admin = new UserSession("admin", UserRole.Administrator);
            store.Save(admin, new("crew1", "PLOW-04", "vehicle", "R-01", "route", "blade", "salt", ["a"]), ["a", "b"]);
            store.Save(admin, new("crew2", "PLOW-02", "vehicle2", "R-01", "route2", "blade2", "salt2", ["a"]), ["a", "b"]);
            Assert.ThrowsExactly<UnauthorizedAccessException>(() => store.UpdateVehicleRoute(new("operator", UserRole.Operator), "PLOW-04", "R-02", ["b"], ["a", "b"]));
            Assert.AreEqual(1, store.UpdateVehicleRoute(new("dispatcher", UserRole.Dispatcher), "PLOW-04", "R-02", ["b"], ["a", "b"]));
            Assert.AreEqual("R-02", store.Find("crew1")!.RouteId); CollectionAssert.AreEqual(new[] { "b" }, store.Find("crew1")!.SegmentIds);
            Assert.AreEqual("R-01", store.Find("crew2")!.RouteId);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [TestMethod]
    public async Task SkippedCsvRowsReachSQLiteBeforePollingAndDetachDoesNotRetainOldSession()
    {
        string folder = Path.Combine(Path.GetTempPath(), "watershield-device-events-" + Guid.NewGuid()); Directory.CreateDirectory(folder);
        try
        {
            string csv = Path.Combine(folder, "snow.csv"); File.WriteAllLines(csv, ["snow_depth_cm", "bad", "-2", "3"]);
            var repository = new SqliteEventRepository(Path.Combine(folder, "events.db")); repository.Initialize();
            await using var logger = new EventLogger(repository);
            using var binding = new EventLogBindings(logger);
            var snow = new SnowDepthSensor("snow", "road", csv);
            await using var system = new SystemManager([snow], ["road"], new RiskEngine(), TimeSpan.FromSeconds(2));
            binding.Attach(system); snow.Initialize();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)); await logger.FlushAsync(timeout.Token);
            var rows = repository.Query(new(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, Type: "Device"), 0, 20);
            Assert.HasCount(2, rows); Assert.IsTrue(rows.All(r => r.Source == "snow" && r.Message.StartsWith("Skipped invalid")));
            binding.Detach(system); snow.Initialize(); await logger.FlushAsync(timeout.Token);
            Assert.HasCount(2, repository.Query(new(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, Type: "Device"), 0, 20));
        }
        finally { Directory.Delete(folder, true); }
    }
}
