using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Alarms;
using Watershield.Core.Contracts;
using Watershield.Core.Mapping;
using Watershield.Core.Recommendations;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;

namespace Watershield.DeviceTests.Adil;

[TestClass]
public sealed class AlarmTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.Parse("2026-11-28T12:00:00Z");
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static SystemSnapshot Snapshot(int? score, params DeviceSnapshot[] devices)
    {
        RiskLevel? level = score is null ? null : score >= 80 ? RiskLevel.Critical : score >= 60 ? RiskLevel.High : RiskLevel.Normal;
        return new SystemSnapshot(devices, new Dictionary<string, RiskAssessment>
        {
            ["R-01"] = new("R-01", score, level, new Dictionary<string, TelemetryValue>(), DateTimeOffset.UtcNow)
        }, DateTimeOffset.UtcNow);
    }

    [TestMethod]
    public void DeduplicatesAndClearsAutomatically()
    {
        var manager = new AlarmManager(_ => true);
        manager.Update(Snapshot(90));
        manager.Update(Snapshot(90));
        Assert.HasCount(1, manager.GetAll());
        manager.Update(Snapshot(20));
        Assert.AreEqual(AlarmState.Cleared, manager.GetAll().Single().State);
        manager.Update(Snapshot(90));
        Assert.HasCount(2, manager.GetAll());
    }

    [TestMethod]
    public void RecordsAuthorizedAcknowledgement()
    {
        var clock = new Clock();
        var manager = new AlarmManager(user => user == "Adil", clock);
        manager.Update(Snapshot(90));
        Guid id = manager.GetAll().Single().Id;
        Assert.ThrowsExactly<UnauthorizedAccessException>(() => manager.Acknowledge(id, "Viewer"));
        Assert.IsTrue(manager.Acknowledge(id, "Adil"));
        Assert.AreEqual("Adil", manager.GetAll().Single().AcknowledgedBy);
        Assert.AreEqual(clock.Now, manager.GetAll().Single().AcknowledgedUtc);
    }

    [TestMethod]
    public void RenotifiesAtSixtySeconds()
    {
        var clock = new Clock();
        var manager = new AlarmManager(_ => true, clock);
        var changes = new List<AlarmChange>();
        manager.Changed += changes.Add;
        manager.Update(Snapshot(90));
        clock.Now += TimeSpan.FromSeconds(59);
        manager.Tick();
        Assert.IsFalse(manager.GetAll().Single().Renotified);
        clock.Now += TimeSpan.FromSeconds(1);
        manager.Tick();
        Assert.IsTrue(manager.GetAll().Single().Renotified);
        manager.Acknowledge(manager.GetAll().Single().Id, "Adil");
        clock.Now += TimeSpan.FromSeconds(60);
        manager.Tick();
        Assert.AreEqual(1, changes.Count(change => change.Transition == "Renotified"));
    }

    [TestMethod]
    public void EscalationAndMissingEvidence()
    {
        var manager = new AlarmManager(_ => true);
        manager.Update(Snapshot(65));
        manager.Acknowledge(manager.GetAll().Single().Id, "Adil");
        manager.Update(Snapshot(90));
        Assert.AreEqual(AlarmState.ActiveUnacknowledged, manager.GetAll().Single().State);
        manager.Update(Snapshot(null));
        Assert.IsFalse(manager.GetAll().Single().EvidenceAvailable);
        Assert.AreEqual(AlarmState.ActiveUnacknowledged, manager.GetAll().Single().State);
    }

    [TestMethod]
    public void InvalidAndOfflineDeviceRaisesWarning()
    {
        var packet = new TelemetryPacket("snow", "Snow", "R-01", DateTimeOffset.UtcNow,
            new Dictionary<string, TelemetryValue> { ["snow_depth"] = new(-2d, "cm") }, TelemetryQuality.Ok);
        var device = new DeviceSnapshot("snow", "Snow sensor", DeviceStatus.Online, TelemetryQuality.Ok, packet, 0, [], null);
        var manager = new AlarmManager(_ => true);
        manager.Update(Snapshot(20, device));
        Assert.AreEqual(AlarmSeverity.Warning, manager.GetAll().Single().Severity);
        manager.Update(Snapshot(20, device with { Status = DeviceStatus.Offline }));
        Assert.HasCount(1, manager.GetAll());
    }

    [TestMethod]
    public void RecommendsNearestAvailableVehicle()
    {
        DeviceSnapshot Vehicle(string id, double longitude, string state)
        {
            var packet = new TelemetryPacket(id, "Vehicle", "R-01", DateTimeOffset.UtcNow,
                new Dictionary<string, TelemetryValue>
                {
                    ["vehicle_id"] = new(id, ""), ["vehicle_status"] = new(state, ""),
                    ["latitude"] = new(43d, ""), ["longitude"] = new(longitude, "")
                }, TelemetryQuality.Ok);
            return new DeviceSnapshot(id, id, DeviceStatus.Online, TelemetryQuality.Ok, packet, 0, [], null);
        }

        RoadSegment[] roads = [new("R-01", "King Street", [[new(-80d, 43d), new(-80d, 43d)]], null)];
        var snapshot = Snapshot(90, Vehicle("far", -81, "AVAILABLE"), Vehicle("near", -80.001, "AVAILABLE"), Vehicle("busy", -80, "DISPATCHED"));
        var manager = new AlarmManager(_ => true);
        manager.Update(snapshot);
        var service = new RecommendationService();
        Recommendation recommendation = service.Recommend(manager.GetAll().Single(), snapshot, roads);
        Assert.AreEqual("near", recommendation.VehicleId);
        Assert.AreEqual(80, recommendation.SaltRate);
        StringAssert.Contains(service.Recommend(manager.GetAll().Single(), Snapshot(90), roads).Description, "warning sign");
    }
}
