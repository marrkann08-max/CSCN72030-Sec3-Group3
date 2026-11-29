using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.App.ViewModels;
using Watershield.Core.Contracts;

namespace Watershield.PrishaSprint2Tests;

[TestClass]
public sealed class DeviceRowTests
{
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
}
