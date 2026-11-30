using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.App.ViewModels;
using Watershield.Core.Contracts;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;

namespace Watershield.PrishaSprint2Tests;

[TestClass]
public sealed class DashboardDeviceTests
{
    [TestMethod]
    public void SelectedNumericMetricProducesATrendFromUsableReadings()
    {
        var model = new DashboardViewModel();
        SystemSnapshot snapshot = Snapshot(88);
        TelemetryPacket template = snapshot.Devices[0].LatestPacket!;
        TelemetryPacket[] readings = new[] { 82d, 88d, 93d }
            .Select((value, index) => template with
            {
                TimestampUtc = template.TimestampUtc.AddSeconds(index),
                Values = new Dictionary<string, TelemetryValue>
                {
                    ["relative_humidity"] = new(value, "%")
                }
            })
            .ToArray();
        DeviceSnapshot device = snapshot.Devices[0] with
        {
            LatestPacket = readings[^1],
            History = readings
        };

        model.ApplySnapshot(snapshot with { Devices = [device] });
        model.SelectedMetric = "relative_humidity";

        CollectionAssert.Contains(model.Metrics.ToArray(), "relative_humidity");
        Assert.HasCount(3, model.TrendPoints);
        Assert.IsLessThan(model.TrendPoints[2].X, model.TrendPoints[0].X);
        Assert.IsGreaterThan(model.TrendPoints[2].Y, model.TrendPoints[0].Y);
        StringAssert.Contains(model.TrendRange, "%");
    }

    [TestMethod]
    public void SelectedDeviceHistoryShowsOnlyTheLatestTwentyReadings()
    {
        var model = new DashboardViewModel();
        SystemSnapshot snapshot = Snapshot(88);
        TelemetryPacket template = snapshot.Devices[0].LatestPacket!;
        TelemetryPacket[] readings = Enumerable.Range(0, 25)
            .Select(index => template with
            {
                TimestampUtc = template.TimestampUtc.AddSeconds(index),
                Values = new Dictionary<string, TelemetryValue>
                {
                    ["relative_humidity"] = new(50d + index, "%")
                }
            })
            .ToArray();

        DeviceSnapshot device = snapshot.Devices[0] with
        {
            LatestPacket = readings[^1],
            History = readings
        };

        model.ApplySnapshot(snapshot with { Devices = [device] });

        Assert.HasCount(20, model.History);
        Assert.AreEqual("relative humidity: 55 %", model.History[0].Values);
        Assert.AreEqual("relative humidity: 74 %", model.History[^1].Values);
        Assert.AreEqual(
            readings[5].TimestampUtc.ToLocalTime().ToString("HH:mm:ss"),
            model.History[0].Time);
        Assert.AreEqual("Ok", model.History[^1].Quality);
    }

    [TestMethod]
    public void KeepsTheSelectedDeviceWhenSnapshotsAreRefreshed()
    {
        var model = new DashboardViewModel();
        SystemSnapshot first = Snapshot(88);
        DeviceSnapshot secondDevice = first.Devices[0] with
        {
            DeviceId = "HUM-02",
            Name = "Second humidity sensor",
            LatestPacket = first.Devices[0].LatestPacket! with { DeviceId = "HUM-02" },
            History = []
        };
        SystemSnapshot twoDevices = first with
        {
            Devices = [first.Devices[0], secondDevice]
        };

        model.ApplySnapshot(twoDevices);
        model.SelectedDevice = model.Devices[1];
        DeviceRow selected = model.SelectedDevice;

        model.ApplySnapshot(twoDevices);

        Assert.AreSame(selected, model.SelectedDevice);
        Assert.AreEqual("HUM-02", model.SelectedDevice.Id);
    }

    [TestMethod]
    public void RemovesDevicesMissingFromTheLatestSnapshot()
    {
        var model = new DashboardViewModel();
        model.ApplySnapshot(Snapshot(88));
        Assert.HasCount(1, model.Devices);

        model.ApplySnapshot(new SystemSnapshot(
            [], new Dictionary<string, RiskAssessment>(), DateTimeOffset.UtcNow));

        Assert.IsEmpty(model.Devices);
    }

    [TestMethod]
    public void ApplyingSnapshotsUpdatesTheExistingDeviceRow()
    {
        var model = new DashboardViewModel();
        model.ApplySnapshot(Snapshot(88));

        Assert.HasCount(1, model.Devices);
        DeviceRow original = model.Devices[0];
        Assert.AreEqual("HUM-01", original.Id);
        Assert.AreEqual("relative humidity: 88 %", original.Values);

        model.ApplySnapshot(Snapshot(93));

        Assert.HasCount(1, model.Devices);
        Assert.AreSame(original, model.Devices[0]);
        Assert.AreEqual("relative humidity: 93 %", original.Values);
    }

    private static SystemSnapshot Snapshot(double humidity)
    {
        var now = DateTimeOffset.UtcNow;
        var packet = new TelemetryPacket(
            "HUM-01", "HumiditySensor", "R1", now,
            new Dictionary<string, TelemetryValue>
            {
                ["relative_humidity"] = new(humidity, "%")
            }, TelemetryQuality.Ok);

        var device = new DeviceSnapshot(
            "HUM-01", "Humidity sensor", DeviceStatus.Online,
            TelemetryQuality.Ok, packet, 0, [packet], null);

        return new SystemSnapshot([device], new Dictionary<string, RiskAssessment>(), now);
    }
}
