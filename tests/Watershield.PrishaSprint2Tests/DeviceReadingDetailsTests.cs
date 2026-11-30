using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.App.ViewModels;
using Watershield.Core.Contracts;
using Watershield.Core.Telemetry;

namespace Watershield.PrishaSprint2Tests;

[TestClass]
public sealed class DeviceReadingDetailsTests
{
    [TestMethod]
    [DataRow(0d, "0.0 s")]
    [DataRow(0.26d, "0.3 s")]
    [DataRow(6d, "6.0 s")]
    public void ShowsReadingAgeInSeconds(double seconds, string expected)
    {
        var row = CreateRow();
        row.Update(Snapshot(seconds, null));

        Assert.AreEqual(expected, row.Age);
    }

    [TestMethod]
    public void UnknownAgeShowsAnUnavailableMarker()
    {
        var row = CreateRow();
        row.Update(Snapshot(null, null));

        Assert.AreEqual("—", row.Age);
    }

    [TestMethod]
    public void DisplaysTheLatestDeviceError()
    {
        var row = CreateRow();
        row.Update(Snapshot(6, "Cannot read simulation data.") with
        {
            Status = DeviceStatus.Fault,
            Quality = TelemetryQuality.Fault
        });

        Assert.AreEqual("Cannot read simulation data.", row.Error);
        Assert.AreEqual("FAULT", row.Status);
    }

    [TestMethod]
    public void ADeviceWithoutAnErrorShowsAnExplicitEmptyState()
    {
        var row = CreateRow();
        row.Update(Snapshot(0, null));

        Assert.AreEqual("No current error", row.Error);
    }

    [TestMethod]
    public void RecoveryRefreshesAgeAndClearsThePreviousError()
    {
        var row = CreateRow();
        row.Update(Snapshot(6, "Device stopped responding."));
        var notifications = new List<string?>();
        row.PropertyChanged += (_, change) => notifications.Add(change.PropertyName);

        row.Update(Snapshot(0, null));

        Assert.AreEqual("0.0 s", row.Age);
        Assert.AreEqual("No current error", row.Error);
        Assert.IsTrue(notifications.Contains(nameof(DeviceRow.Age)) || notifications.Any(string.IsNullOrEmpty));
        Assert.IsTrue(notifications.Contains(nameof(DeviceRow.Error)) || notifications.Any(string.IsNullOrEmpty));
    }

    [TestMethod]
    public void MissingLatestPacketShowsNoReadingAndUnknownAge()
    {
        var row = CreateRow();
        row.Update(Snapshot(null, null) with { LatestPacket = null, History = [] });

        Assert.AreEqual("No reading", row.Values);
        Assert.AreEqual("—", row.Age);
        Assert.AreEqual("No valid reading", row.LastValid);
    }

    private static DeviceRow CreateRow() =>
        new("HUM-01", "Humidity sensor", DeviceStatus.Online, TelemetryQuality.Ok);

    private static DeviceSnapshot Snapshot(double? ageSeconds, string? error)
    {
        var packet = new TelemetryPacket(
            "HUM-01", "HumiditySensor", "R1", DateTimeOffset.UtcNow,
            new Dictionary<string, TelemetryValue> { ["relative_humidity"] = new(88d, "%") },
            TelemetryQuality.Ok);

        return new DeviceSnapshot(
            "HUM-01", "Humidity sensor", DeviceStatus.Online, TelemetryQuality.Ok,
            packet, ageSeconds, [packet], error);
    }
}
