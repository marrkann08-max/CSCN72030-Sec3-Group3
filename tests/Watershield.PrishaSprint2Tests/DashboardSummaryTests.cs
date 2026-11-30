using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.App.ViewModels;
using Watershield.Core.Contracts;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;

namespace Watershield.PrishaSprint2Tests;

[TestClass]
public sealed class DashboardSummaryTests
{
    [TestMethod]
    public void SummarizesOnlyCurrentHealthyTelemetryAndAvailableRisk()
    {
        var now = DateTimeOffset.UtcNow;
        var values = new Dictionary<string, TelemetryValue>
        {
            ["air_temperature"] = new(-2d, "°C"),
            ["latitude"] = new(43d, "°"),
            ["vehicle_status"] = new("AVAILABLE", "")
        };
        var packet = new TelemetryPacket("device", "Simulation", "R1", now, values, TelemetryQuality.Ok);
        var healthy = new DeviceSnapshot("device", "Simulation", DeviceStatus.Online,
            TelemetryQuality.Ok, packet, 0, [packet], null);
        var stale = healthy with { DeviceId = "stale", Quality = TelemetryQuality.Stale };
        var model = new DashboardViewModel();

        model.ApplySnapshot(new SystemSnapshot([healthy, stale],
            new Dictionary<string, RiskAssessment>
            {
                ["R1"] = new("R1", 94, RiskLevel.Critical, values, now),
                ["R2"] = new("R2", null, null, values, now)
            }, now));

        Assert.AreEqual(2, model.DeviceCount);
        Assert.AreEqual(1, model.HealthyCount);
        Assert.AreEqual("94 / Critical", model.HighestRisk);
        Assert.AreEqual("1 reporting · 1 available", model.Vehicles);
        StringAssert.Contains(model.Weather, "-2");
        Assert.HasCount(2, model.Risks);
        Assert.AreEqual("Unavailable", model.Risks[1].Level);
        Assert.AreEqual(now.ToLocalTime().ToString("HH:mm:ss"), model.LastUpdated);
    }

    [TestMethod]
    public void EmptySnapshotClearsPreviousSummary()
    {
        var model = new DashboardViewModel();
        model.ApplySnapshot(new SystemSnapshot([], new Dictionary<string, RiskAssessment>(), DateTimeOffset.UtcNow));

        Assert.AreEqual(0, model.DeviceCount);
        Assert.AreEqual(0, model.HealthyCount);
        Assert.AreEqual("Risk unavailable", model.HighestRisk);
        Assert.AreEqual("No current weather reading", model.Weather);
        Assert.AreEqual("0 reporting · 0 available", model.Vehicles);
    }

    [TestMethod]
    public void AlarmFeedDistinguishesDisconnectedEmptyAndCriticalActiveAlarms()
    {
        var model = new DashboardViewModel();
        Assert.AreEqual("Alarm feed not connected", model.AlarmHeadline);
        var now = DateTimeOffset.UtcNow;
        model.ApplyAlarms([
            new AlarmRow(Guid.NewGuid(), "Warning", "Sensor", "Offline", now, false, false),
            new AlarmRow(Guid.NewGuid(), "Critical", "King Street", "Ice risk", now, false, false),
            new AlarmRow(Guid.NewGuid(), "Critical", "Old road", "Recovered", now, true, true)]);

        Assert.HasCount(2, model.Alarms);
        Assert.IsTrue(model.HasCritical);
        Assert.AreEqual("King Street", model.Alarms[0].Source);
        StringAssert.Contains(model.AlarmHeadline, "Ice risk");

        model.ApplyAlarms([]);
        Assert.IsEmpty(model.Alarms);
        Assert.IsFalse(model.HasCritical);
        Assert.AreEqual("No active alarms", model.AlarmHeadline);
    }
}
