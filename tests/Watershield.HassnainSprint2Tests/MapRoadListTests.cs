using System.Collections.ObjectModel;
using System.ComponentModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Contracts;
using Watershield.Core.Mapping;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;

namespace Watershield.HassnainSprint2Tests;

// the side list of roads, the search box and the structured details card on the map screen
[TestClass]
public sealed class MapRoadListTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private static readonly RoadSegment[] Roads =
    [
        new("S-1", "King St", [[new(-80.50, 43.45), new(-80.49, 43.45)]], null),
        new("S-2", "Weber St", [[new(-80.48, 43.46), new(-80.47, 43.46)]], null),
        new("S-3", "Victoria St", [[new(-80.46, 43.44), new(-80.45, 43.44)]], null),
    ];

    [TestMethod]
    public void RoadList_ShowsWorstRiskFirst_AndUnavailableLast()
    {
        var model = new MapViewModel(Roads);

        model.Update(Snapshot([Risk("S-1", 30, RiskLevel.Normal), Risk("S-3", 85, RiskLevel.Critical)]));

        CollectionAssert.AreEqual(new[] { "S-3", "S-1", "S-2" }, model.VisibleRoads.Select(row => row.Id).ToArray());
        Assert.AreEqual("Critical", model.VisibleRoads[0].LevelText);
        Assert.AreEqual("85", model.VisibleRoads[0].ScoreText);
        Assert.AreEqual("Unavailable", model.VisibleRoads[2].LevelText);
        Assert.AreEqual("—", model.VisibleRoads[2].ScoreText);
    }

    [TestMethod]
    public void RoadList_BeforeAnyPolling_ListsEveryRoadByName()
    {
        var model = new MapViewModel(Roads);

        CollectionAssert.AreEqual(new[] { "King St", "Victoria St", "Weber St" }, model.VisibleRoads.Select(row => row.Name).ToArray());
    }

    [TestMethod]
    [DataRow("weber", "S-2", DisplayName = "by name, any case")]
    [DataRow(" s-3 ", "S-3", DisplayName = "by segment id, trimmed")]
    public void Search_FiltersTheList(string search, string expected)
    {
        var model = new MapViewModel(Roads);

        model.RoadFilter = search;

        Assert.HasCount(1, model.VisibleRoads);
        Assert.AreEqual(expected, model.VisibleRoads[0].Id);
    }

    [TestMethod]
    public void Search_ClearingItBringsEveryRoadBack_AndNotifiesTheView()
    {
        var model = new MapViewModel(Roads);
        var changed = new List<string?>();
        model.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        model.RoadFilter = "king";
        model.RoadFilter = "";

        Assert.HasCount(3, model.VisibleRoads);
        CollectionAssert.Contains(changed, nameof(MapViewModel.VisibleRoads));
    }

    [TestMethod]
    public void Selected_GivesFriendlyReadingsRiskAndClosestPlows()
    {
        var model = new MapViewModel(Roads);
        var risk = new RiskAssessment("S-1", 72, RiskLevel.High, new ReadOnlyDictionary<string, TelemetryValue>(
            new Dictionary<string, TelemetryValue>
            {
                ["road_temperature"] = new(-6.5, "°C"),
                ["road_condition"] = new("SNOW", ""),
            }), Now);
        model.Update(Snapshot([risk], Plow("PLOW-FAR", -80.30, 43.45), Plow("PLOW-NEAR", -80.495, 43.4505)));

        model.Select("S-1");
        RoadDetails details = model.Selected!;

        Assert.AreEqual("King St", details.Road.Name);
        Assert.AreEqual(RiskLevel.High, details.Level);
        Assert.AreEqual(72, details.Score);
        Assert.AreEqual("72 · High", details.RiskText);
        Assert.AreEqual(new ReadingRow("Road temperature", "-6.5", "°C"), details.Readings[0]);
        Assert.AreEqual(new ReadingRow("Road condition", "SNOW", ""), details.Readings[1]);
        Assert.AreEqual("PLOW-NEAR", details.NearestVehicles[0].Id);
        Assert.IsLessThan(0.1, details.NearestVehicles[0].DistanceKm);
        Assert.AreEqual("No recorded service", details.LastServiceText);
    }

    [TestMethod]
    public void Selected_UnavailableRisk_ShowsUnavailableAndLabelsTheOldScoreAsHistorical()
    {
        var model = new MapViewModel(Roads);
        var old = new RiskAssessment("S-1", 45, RiskLevel.Elevated, ReadOnlyDictionary<string, TelemetryValue>.Empty, Now.AddMinutes(-5));
        model.Update(Snapshot([new RiskAssessment("S-1", null, null, ReadOnlyDictionary<string, TelemetryValue>.Empty, Now, old)]));

        model.Select("S-1");

        Assert.AreEqual("Unavailable", model.Selected!.RiskText);
        Assert.IsNull(model.Selected.Level);
        StringAssert.StartsWith(model.Selected.HistoricalText, "Historical: 45 · Elevated");
        Assert.IsEmpty(model.Selected.Readings);
    }

    [TestMethod]
    public void Selected_StaysOnTheSameRoad_AndRefreshesWhenNewDataArrives()
    {
        var model = new MapViewModel(Roads);
        model.Select("S-2");
        var changed = new List<string?>();
        model.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        model.Update(Snapshot([Risk("S-2", 61, RiskLevel.High)]));

        Assert.AreEqual("S-2", model.Selected!.Road.Id);
        Assert.AreEqual("61 · High", model.Selected.RiskText);
        CollectionAssert.Contains(changed, nameof(MapViewModel.Selected));
    }

    [TestMethod]
    public void Selected_IsNullUntilARoadIsPicked()
    {
        var model = new MapViewModel(Roads);
        model.Select("not-a-road");

        Assert.IsNull(model.Selected);
    }

    private static RiskAssessment Risk(string id, int score, RiskLevel level) =>
        new(id, score, level, ReadOnlyDictionary<string, TelemetryValue>.Empty, Now);

    private static SystemSnapshot Snapshot(RiskAssessment[] risks, params DeviceSnapshot[] devices) =>
        new(devices, risks.ToDictionary(risk => risk.SegmentId), Now);

    private static DeviceSnapshot Plow(string id, double longitude, double latitude)
    {
        var packet = new TelemetryPacket("gps-" + id, "VehicleTelemetryModule", "S-1", Now, new Dictionary<string, TelemetryValue>
        {
            ["vehicle_id"] = new(id, ""),
            ["latitude"] = new(latitude, "°"),
            ["longitude"] = new(longitude, "°"),
            ["vehicle_status"] = new("AVAILABLE", ""),
        }, TelemetryQuality.Ok);
        return new DeviceSnapshot(packet.DeviceId, "Vehicle", DeviceStatus.Online, TelemetryQuality.Ok, packet, 0, [packet], null);
    }
}
