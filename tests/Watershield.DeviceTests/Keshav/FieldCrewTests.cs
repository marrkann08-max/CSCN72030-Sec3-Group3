using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Alarms;
using Watershield.Core.Contracts;
using Watershield.Core.Crew;
using Watershield.Core.Mapping;
using Watershield.Core.Security;
using Watershield.Core.Telemetry;

namespace Watershield.DeviceTests.Keshav;

[TestClass]
public sealed class FieldCrewTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-05T12:00:00Z");
    private static readonly UserSession Crew = new("crew-one", UserRole.FieldCrew);
    private static readonly UserSession Admin = new("admin", UserRole.Administrator);
    private static readonly RoadSegment[] Roads =
    [new("king", "King Street", [[new(-80.49, 43.45), new(-80.48, 43.46)]], null),
     new("other", "Other Street", [[new(-80.47, 43.44), new(-80.46, 43.43)]], null)];
    private static CrewAssignment Assignment => new("crew-one", "PLOW-04", "gps", "R-02", "route", "blade", "salt", ["king"]);

    [TestMethod]
    public void ShowsAssignedRouteAndEquipment()
    {
        var status = Map(Assignment);
        Assert.AreEqual("Active assignment", status.Message);
        Assert.AreEqual("PLOW-04", status.Vehicle);
        Assert.AreEqual("R-02", status.Route);
        Assert.AreEqual("DISPATCHED", status.VehicleStatus);
        Assert.AreEqual("DOWN", status.Blade);
        Assert.AreEqual("60 %", status.Salt);
        Assert.AreEqual("King Street", status.Roads.Single().Name);
        Assert.IsNotNull(status.Position);
    }

    [TestMethod]
    public void NoAssignmentAndAnotherUsersAssignmentExposeNoRoute()
    {
        foreach (var assignment in new CrewAssignment?[] { null, Assignment with { Username = "other-crew" } })
        {
            var result = Map(assignment);
            Assert.AreEqual("No active assignment", result.Message);
            Assert.IsEmpty(result.Roads);
            Assert.IsEmpty(result.Alarms);
            Assert.AreEqual("—", result.Vehicle);
        }
    }

    [TestMethod]
    [DataRow(UserRole.Operator)]
    [DataRow(UserRole.Dispatcher)]
    [DataRow(UserRole.Administrator)]
    public void RequiresFieldCrewRole(UserRole role) => Assert.ThrowsExactly<UnauthorizedAccessException>(() =>
        FieldCrewStatusMapper.Map(new("crew-one", role), Assignment, Snapshot(), Roads, []));

    [TestMethod]
    public void RouteAlarmsAreFilteredAndCriticalComesFirst()
    {
        var high = Alarm("king", AlarmSeverity.High);
        var critical = Alarm("king", AlarmSeverity.Critical);
        var outside = Alarm("other", AlarmSeverity.Critical);
        var cleared = critical with { Id = Guid.NewGuid(), State = AlarmState.Cleared };
        var health = critical with { Id = Guid.NewGuid(), Kind = AlarmKind.DeviceHealth };
        var status = FieldCrewStatusMapper.Map(Crew, Assignment, Snapshot(), Roads, [high, outside, cleared, health, critical]);
        Assert.HasCount(2, status.Alarms);
        Assert.AreEqual("Critical", status.Alarms[0].Severity);
        Assert.IsTrue(status.Alarms.All(a => a.Road == "King Street"));
    }

    [TestMethod]
    public void StaleReadingsDoNotAppearAsCurrentEquipmentOrPosition()
    {
        var snapshot = Snapshot();
        snapshot = snapshot with { Devices = snapshot.Devices.Select(d => d with { Quality = TelemetryQuality.Stale }).ToArray() };
        var status = FieldCrewStatusMapper.Map(Crew, Assignment, snapshot, Roads, []);
        Assert.AreEqual("Unavailable", status.VehicleStatus);
        Assert.AreEqual("Unavailable", status.Blade);
        Assert.AreEqual("Unavailable", status.Salt);
        Assert.IsNull(status.Position);
        StringAssert.Contains(status.Message, "feedback unavailable");
    }

    [TestMethod]
    public void DifferentVehicleDoesNotLeakItsStateOrPosition()
    {
        var status = Map(Assignment with { VehicleId = "PLOW-99" });
        Assert.AreEqual("Unavailable", status.VehicleStatus);
        Assert.IsNull(status.Position);
    }

    [TestMethod]
    public void DifferentControllerRouteDoesNotReplaceTheCrewAssignment()
    {
        var status = Map(Assignment with { RouteId = "R-01" });
        StringAssert.Contains(status.Message, "feedback differs");
        Assert.AreEqual("R-01", status.Route);
        Assert.AreEqual("King Street", status.Roads.Single().Name);
        Assert.IsEmpty(status.Alarms);
    }

    [TestMethod]
    public void UnknownRoadFailsClosed()
    {
        var status = Map(Assignment with { SegmentIds = ["deleted-road"] });
        Assert.IsEmpty(status.Roads);
        StringAssert.Contains(status.Message, "unavailable");
    }

    [TestMethod]
    public void AssignmentPersistsAcrossStoreInstancesAndCanBeRemoved()
    {
        WithStore((store, path) =>
        {
            Assert.IsNull(store.Find("crew-one"));
            store.Save(Admin, Assignment, Roads.Select(r => r.Id));
            var restored = new CrewAssignmentStore(path).Find("crew-one")!;
            Assert.AreEqual("PLOW-04", restored.VehicleId);
            CollectionAssert.AreEqual(new[] { "king" }, restored.SegmentIds);
            Assert.IsNull(store.Find("other-crew"));
            store.Remove(Admin, "crew-one");
            Assert.IsNull(store.Find("crew-one"));
        });
    }

    [TestMethod]
    public void UnauthorizedOrInvalidUpdatesPreserveExistingAssignment()
    {
        WithStore((store, _) =>
        {
            store.Save(Admin, Assignment, ["king"]);
            Assert.ThrowsExactly<UnauthorizedAccessException>(() => store.Save(Crew, Assignment, ["king"]));
            Assert.ThrowsExactly<UnauthorizedAccessException>(() => store.Remove(Crew, "crew-one"));
            Assert.ThrowsExactly<ArgumentException>(() => store.Save(Admin, Assignment with { SegmentIds = ["unknown"] }, ["king"]));
            Assert.ThrowsExactly<ArgumentException>(() => store.Save(Admin, Assignment with { SegmentIds = [] }, ["king"]));
            Assert.ThrowsExactly<ArgumentException>(() => store.Save(Admin, Assignment with { SaltDeviceId = "blade" }, ["king"]));
            Assert.AreEqual("R-02", store.Find("crew-one")!.RouteId);
        });
    }

    [TestMethod]
    public void CorruptAssignmentsAreReportedInsteadOfSilentlyOverwritten()
    {
        WithStore((store, path) =>
        {
            File.WriteAllText(path, "not json");
            Assert.ThrowsExactly<InvalidDataException>(() => store.Find("crew-one"));
            Assert.ThrowsExactly<InvalidDataException>(() => store.Save(Admin, Assignment, ["king"]));
            Assert.AreEqual("not json", File.ReadAllText(path));
        });
    }

    private static void WithStore(Action<CrewAssignmentStore, string> run)
    {
        string path = Path.Combine(Path.GetTempPath(), "watershield-crew-" + Guid.NewGuid().ToString("N") + ".json");
        try { run(new CrewAssignmentStore(path), path); }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    private static FieldCrewStatus Map(CrewAssignment? assignment) => FieldCrewStatusMapper.Map(Crew, assignment, Snapshot(), Roads, []);
    private static Alarm Alarm(string road, AlarmSeverity severity) => new(Guid.NewGuid(), AlarmKind.RoadRisk,
        road, severity, "Road risk is high", "94", AlarmState.ActiveUnacknowledged, Now, Now);
    private static DeviceSnapshot Device(string id, Dictionary<string, TelemetryValue> values) => new(id, id,
        DeviceStatus.Online, TelemetryQuality.Ok, new(id, "Test", "king", Now, values, TelemetryQuality.Ok), 0, [], null);
    private static SystemSnapshot Snapshot() => new([
        Device("gps", new() { ["vehicle_id"] = new("PLOW-04", ""), ["vehicle_status"] = new("DISPATCHED", ""),
            ["latitude"] = new(43.45, ""), ["longitude"] = new(-80.49, "") }),
        Device("route", new() { ["route_id"] = new("R-02", "") }),
        Device("blade", new() { ["blade_state"] = new("DOWN", "") }),
        Device("salt", new() { ["salt_rate"] = new(60, "%") })], new Dictionary<string, Watershield.Core.Risk.RiskAssessment>(), Now);
}
