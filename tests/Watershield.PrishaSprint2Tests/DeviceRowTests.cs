using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.App.ViewModels;
using Watershield.Core.Contracts;
using Watershield.Core.Telemetry;
using System.ComponentModel;

namespace Watershield.PrishaSprint2Tests;

[TestClass]
public sealed class DeviceRowTests
{
    [TestMethod]
    public void SnapshotUpdateRefreshesReadingAndNotifiesTheInterface()
    {
        var row = new DeviceRow("HUM-01", "Humidity sensor",
            DeviceStatus.Online, TelemetryQuality.Stale);
        var notifications = new List<string?>();
        ((INotifyPropertyChanged)row).PropertyChanged +=
            (_, change) => notifications.Add(change.PropertyName);

        var now = DateTimeOffset.UtcNow;
        var packet = new TelemetryPacket(
            "HUM-01", "HumiditySensor", "R1", now,
            new Dictionary<string, TelemetryValue>
            {
                ["relative_humidity"] = new(93d, "%")
            }, TelemetryQuality.Ok);

        row.Update(new DeviceSnapshot(
            "HUM-01", "Humidity sensor", DeviceStatus.Online,
            TelemetryQuality.Ok, packet, 0, [packet], null));

        Assert.AreEqual("relative humidity: 93 %", row.Values);
        Assert.AreEqual("ONLINE", row.Status);
        Assert.AreEqual(now.ToLocalTime().ToString("HH:mm:ss"), row.LastValid);
        Assert.IsTrue(notifications.Contains(nameof(DeviceRow.Values)) ||
            notifications.Any(string.IsNullOrEmpty));
    }

    [TestMethod]
    public void DisplaysTelemetryValueWithItsUnit()
    {
        var packet = new TelemetryPacket(
            "HUM-01", "HumiditySensor", "R1", DateTimeOffset.UtcNow,
            new Dictionary<string, TelemetryValue>
            {
                ["relative_humidity"] = new(88d, "%")
            },
            TelemetryQuality.Ok);

        var row = new DeviceRow(
            "HUM-01", "Humidity sensor", DeviceStatus.Online,
            TelemetryQuality.Ok, latestPacket: packet);

        Assert.AreEqual("relative humidity: 88 %", row.Values);
    }

    [TestMethod]
    public void OnlineDeviceWithStaleTelemetryDisplaysStale()
    {
        var row = new DeviceRow(
            deviceId: "HUM-01",
            name: "Humidity sensor",
            deviceStatus: DeviceStatus.Online,
            quality: TelemetryQuality.Stale);

        Assert.AreEqual("STALE", row.Status);
    }

    [TestMethod]
    public void StaleDeviceDisplaysLastValidReadingTime()
    {
        var lastValidTimestamp = new DateTimeOffset(2026, 11, 29, 14, 30, 15, TimeSpan.Zero);
        var row = new DeviceRow(
            deviceId: "HUM-01",
            name: "Humidity sensor",
            deviceStatus: DeviceStatus.Online,
            quality: TelemetryQuality.Stale,
            lastValidTimestampUtc: lastValidTimestamp);

        Assert.AreEqual("STALE", row.Status);
        Assert.AreEqual(
            lastValidTimestamp.ToLocalTime().ToString("HH:mm:ss"),
            row.LastValid);
    }
}
