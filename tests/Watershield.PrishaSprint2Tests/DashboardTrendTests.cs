using System.ComponentModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.App.ViewModels;
using Watershield.Core.Contracts;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;

namespace Watershield.PrishaSprint2Tests;

[TestClass]
public sealed class DashboardTrendTests
{
    [TestMethod]
    public void NoDeviceShowsAnEmptyTrendWithGuidance()
    {
        var model = new DashboardViewModel();

        Assert.IsEmpty(model.Metrics);
        Assert.IsEmpty(model.TrendPoints);
        StringAssert.Contains(model.TrendRange, "Select");
    }

    [TestMethod]
    public void AutomaticallySelectsANumericMetricAndExcludesTextFields()
    {
        var model = new DashboardViewModel();
        model.ApplySnapshot(Snapshot(Packet(82), Packet(93)));

        CollectionAssert.AreEqual(new[] { "relative_humidity" }, model.Metrics.ToArray());
        Assert.AreEqual("relative_humidity", model.SelectedMetric);
        Assert.HasCount(2, model.TrendPoints);
    }

    [TestMethod]
    public void ConstantReadingsProduceAFiniteHorizontalLine()
    {
        var model = new DashboardViewModel();
        model.ApplySnapshot(Snapshot(Packet(88), Packet(88), Packet(88)));

        Assert.HasCount(3, model.TrendPoints);
        Assert.AreEqual(model.TrendPoints[0].Y, model.TrendPoints[2].Y);
        Assert.IsTrue(model.TrendPoints.All(point => double.IsFinite(point.X) && double.IsFinite(point.Y)));
    }

    [TestMethod]
    public void OneReadingProducesOneFinitePoint()
    {
        var model = new DashboardViewModel();
        model.ApplySnapshot(Snapshot(Packet(88)));

        Assert.HasCount(1, model.TrendPoints);
        Assert.IsTrue(double.IsFinite(model.TrendPoints[0].X));
        Assert.IsTrue(double.IsFinite(model.TrendPoints[0].Y));
    }

    [TestMethod]
    public void IgnoresFaultyStaleAndNonfiniteReadings()
    {
        var model = new DashboardViewModel();
        model.ApplySnapshot(Snapshot(
            Packet(81), Packet(82, TelemetryQuality.Fault),
            Packet(83, TelemetryQuality.Stale), Packet(double.NaN),
            Packet(double.PositiveInfinity), Packet(double.NegativeInfinity), Packet(93)));

        Assert.HasCount(2, model.TrendPoints);
        StringAssert.Contains(model.TrendRange, "%");
        StringAssert.Contains(model.TrendRange, "81");
        StringAssert.Contains(model.TrendRange, "93");
    }

    [TestMethod]
    public void MissingMetricInAHistoryPacketIsSkipped()
    {
        var model = new DashboardViewModel();
        var missing = Packet(88) with { Values = new Dictionary<string, TelemetryValue>() };
        model.ApplySnapshot(Snapshot(Packet(82), missing, Packet(93)));

        Assert.HasCount(2, model.TrendPoints);
    }

    [TestMethod]
    public void LatestTwentyReadingsBoundTheTrend()
    {
        var model = new DashboardViewModel();
        model.ApplySnapshot(Snapshot(Enumerable.Range(0, 25).Select(index => Packet(50d + index)).ToArray()));

        Assert.HasCount(20, model.TrendPoints);
        StringAssert.Contains(model.TrendRange, "55");
        StringAssert.Contains(model.TrendRange, "74");
    }

    [TestMethod]
    public void ChangingMetricRebuildsTrendAndNotifiesBindings()
    {
        var model = new DashboardViewModel();
        TelemetryPacket Reading(double humidity, double speed) => Packet(humidity) with
        {
            Values = new Dictionary<string, TelemetryValue>
            {
                ["relative_humidity"] = new(humidity, "%"),
                ["speed"] = new(speed, "km/h")
            }
        };
        model.ApplySnapshot(Snapshot(Reading(82, 24), Reading(93, 12)));
        var notifications = new List<string?>();
        model.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);

        model.SelectedMetric = "speed";

        Assert.HasCount(2, model.TrendPoints);
        Assert.IsLessThan(model.TrendPoints[1].Y, model.TrendPoints[0].Y);
        StringAssert.Contains(model.TrendRange, "km/h");
        Assert.IsTrue(notifications.Contains("TrendPoints") || notifications.Any(string.IsNullOrEmpty));
        Assert.IsTrue(notifications.Contains("TrendRange") || notifications.Any(string.IsNullOrEmpty));
    }

    [TestMethod]
    public void SnapshotRefreshPreservesMetricAndUpdatesTrend()
    {
        var model = new DashboardViewModel();
        model.ApplySnapshot(Snapshot(Packet(82)));
        model.SelectedMetric = "relative_humidity";

        model.ApplySnapshot(Snapshot(Packet(82), Packet(93)));

        Assert.AreEqual("relative_humidity", model.SelectedMetric);
        Assert.HasCount(2, model.TrendPoints);
    }

    [TestMethod]
    public void TextOnlyDeviceShowsNoNumericHistory()
    {
        var model = new DashboardViewModel();
        var textOnly = Packet(88) with
        {
            Values = new Dictionary<string, TelemetryValue> { ["vehicle_status"] = new("AVAILABLE", "") }
        };
        model.ApplySnapshot(Snapshot(textOnly));

        Assert.IsEmpty(model.Metrics);
        Assert.IsNull(model.SelectedMetric);
        Assert.IsEmpty(model.TrendPoints);
        StringAssert.Contains(model.TrendRange, "No numeric history");
    }

    [TestMethod]
    public void RemovingTheSelectedDeviceClearsTheTrend()
    {
        var model = new DashboardViewModel();
        model.ApplySnapshot(Snapshot(Packet(88)));

        model.ApplySnapshot(new SystemSnapshot([], new Dictionary<string, RiskAssessment>(), DateTimeOffset.UtcNow));

        Assert.IsNull(model.SelectedDevice);
        Assert.IsNull(model.SelectedMetric);
        Assert.IsEmpty(model.Metrics);
        Assert.IsEmpty(model.TrendPoints);
    }

    [TestMethod]
    public void UnusableHistoryShowsAnEmptyState()
    {
        var model = new DashboardViewModel();
        model.ApplySnapshot(Snapshot(Packet(88, TelemetryQuality.Fault)));

        Assert.IsEmpty(model.TrendPoints);
        StringAssert.Contains(model.TrendRange, "No numeric history");
    }

    private static TelemetryPacket Packet(double humidity, TelemetryQuality quality = TelemetryQuality.Ok) =>
        new("HUM-01", "HumiditySensor", "R1", DateTimeOffset.UtcNow,
            new Dictionary<string, TelemetryValue>
            {
                ["relative_humidity"] = new(humidity, "%"),
                ["vehicle_status"] = new("DISPATCHED", "")
            }, quality);

    private static SystemSnapshot Snapshot(params TelemetryPacket[] readings)
    {
        var ordered = readings.Select((packet, index) => packet with
        {
            TimestampUtc = DateTimeOffset.UnixEpoch.AddSeconds(index)
        }).ToArray();
        var device = new DeviceSnapshot(
            "HUM-01", "Humidity sensor", DeviceStatus.Online, ordered[^1].Quality,
            ordered[^1], 0, ordered, null);
        return new SystemSnapshot([device], new Dictionary<string, RiskAssessment>(), ordered[^1].TimestampUtc);
    }
}
