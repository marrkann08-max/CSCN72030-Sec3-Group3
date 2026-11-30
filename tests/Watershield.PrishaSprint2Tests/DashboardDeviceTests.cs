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
