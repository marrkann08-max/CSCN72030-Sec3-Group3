using System.Collections.ObjectModel;
using System.ComponentModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Contracts;
using Watershield.Core.Mapping;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;

namespace Watershield.HassnainSprint2Tests;

[TestClass]
public sealed class MapViewModelTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private static readonly RoadSegment Road = new("R-01", "King St", [[new(-80.50, 43.45), new(-80.49, 43.45), new(-80.48, 43.45)]],
        new DateTimeOffset(2026, 11, 28, 9, 30, 0, TimeSpan.Zero));

    [TestMethod]
    public void Update_ShowsVehiclesFromGoodGpsReadingsOnly()
    {
        var model = new MapViewModel([Road]);

        model.Update(Snapshot(
            Vehicle("vehicle-1", "PLOW-1", -80.49, 43.451, TelemetryQuality.Ok),
            Vehicle("vehicle-2", "PLOW-2", -80.40, 43.40, TelemetryQuality.Stale), // old position, don't draw it
            Device("road-temp", ["road_temperature"] )));                           // not a vehicle

        Assert.HasCount(1, model.Vehicles);
        Assert.AreEqual("PLOW-1", model.Vehicles[0].Id);
        Assert.AreEqual(new GeoPoint(-80.49, 43.451), model.Vehicles[0].Position);
        Assert.AreEqual("AVAILABLE", model.Vehicles[0].Status);
    }

    [TestMethod]
    public void Update_VehicleWithoutIdOrStatus_FallsBackToTheDeviceId()
    {
        var model = new MapViewModel([Road]);
        var packet = new TelemetryPacket("gps-7", "Gps", "R-01", Now, new Dictionary<string, TelemetryValue>
        {
            ["latitude"] = new(43.45, "°"),
            ["longitude"] = new(-80.49, "°"),
        }, TelemetryQuality.Ok);

        model.Update(Snapshot(Wrap(packet)));

        Assert.AreEqual("gps-7", model.Vehicles[0].Id);
        Assert.AreEqual("UNKNOWN", model.Vehicles[0].Status);
    }

    [TestMethod]
    public void Select_ShowsRoadRiskReadingsServiceAndNearestVehiclesClosestFirst()
    {
        var model = new MapViewModel([Road]);
        var risk = new RiskAssessment("R-01", 72, RiskLevel.High,
            new ReadOnlyDictionary<string, TelemetryValue>(new Dictionary<string, TelemetryValue>
            {
                ["road_temperature"] = new(-6.5, "°C"),
            }), Now);
        model.Update(Snapshot(risk,
            Vehicle("v-far", "PLOW-FAR", -80.30, 43.45, TelemetryQuality.Ok),
            Vehicle("v-near", "PLOW-NEAR", -80.49, 43.4501, TelemetryQuality.Ok)));

        model.Select("R-01");

        StringAssert.Contains(model.Details, "King St");
        StringAssert.Contains(model.Details, "R-01");
        StringAssert.Contains(model.Details, "72 / High");
        StringAssert.Contains(model.Details, "road_temperature: -6.5 °C");
        StringAssert.Contains(model.Details, "2026-11-28 09:30");
        StringAssert.Contains(model.Details, "Nearest vehicles");
        Assert.IsLessThan(model.Details.IndexOf("PLOW-FAR"), model.Details.IndexOf("PLOW-NEAR"), "closest plow listed first");
    }

    [TestMethod]
    public void Select_UnavailableRisk_ShowsTheLastKnownScoreAsHistorical()
    {
        var model = new MapViewModel([Road]);
        var old = new RiskAssessment("R-01", 45, RiskLevel.Elevated, ReadOnlyDictionary<string, TelemetryValue>.Empty, Now.AddMinutes(-5));
        var unavailable = new RiskAssessment("R-01", null, null, ReadOnlyDictionary<string, TelemetryValue>.Empty, Now, old);
        model.Update(Snapshot(unavailable));

        model.Select("R-01");

        StringAssert.Contains(model.Details, "Risk unavailable");
        StringAssert.Contains(model.Details, "Historical: 45 / Elevated");
        StringAssert.Contains(model.Details, "No current vehicle telemetry");
    }

    [TestMethod]
    public void Select_BeforeFirstPoll_StillShowsTheRoad_AndNotifiesTheView()
    {
        var model = new MapViewModel([Road]);
        var changed = new List<string?>();
        ((INotifyPropertyChanged)model).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        model.Select("R-01");

        StringAssert.Contains(model.Details, "King St");
        StringAssert.Contains(model.Details, "Risk unavailable");
        CollectionAssert.Contains(changed, nameof(MapViewModel.Details));
    }

    [TestMethod]
    public void Select_UnknownRoad_KeepsThePrompt()
    {
        var model = new MapViewModel([Road]);

        model.Select("nope");

        StringAssert.StartsWith(model.Details, "Select a road segment");
    }

    private static SystemSnapshot Snapshot(params DeviceSnapshot[] devices) =>
        new(devices, new Dictionary<string, RiskAssessment>(), Now);

    private static SystemSnapshot Snapshot(RiskAssessment risk, params DeviceSnapshot[] devices) =>
        new(devices, new Dictionary<string, RiskAssessment> { [risk.SegmentId] = risk }, Now);

    private static DeviceSnapshot Vehicle(string deviceId, string plow, double longitude, double latitude, TelemetryQuality quality)
    {
        var packet = new TelemetryPacket(deviceId, "VehicleTelemetryModule", "R-01", Now, new Dictionary<string, TelemetryValue>
        {
            ["vehicle_id"] = new(plow, ""),
            ["latitude"] = new(latitude, "°"),
            ["longitude"] = new(longitude, "°"),
            ["vehicle_status"] = new("AVAILABLE", ""),
        }, TelemetryQuality.Ok);
        return Wrap(packet) with { Quality = quality };
    }

    private static DeviceSnapshot Device(string deviceId, string[] keys) =>
        Wrap(new TelemetryPacket(deviceId, "Sensor", "R-01", Now,
            keys.ToDictionary(key => key, _ => new TelemetryValue(1.0, "")), TelemetryQuality.Ok));

    private static DeviceSnapshot Wrap(TelemetryPacket packet) =>
        new(packet.DeviceId, packet.DeviceType, DeviceStatus.Online, packet.Quality, packet, 0, [packet], null);
}
