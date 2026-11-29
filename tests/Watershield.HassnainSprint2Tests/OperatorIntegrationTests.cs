using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Contracts;
using Watershield.Core.Controls;
using Watershield.Core.Telemetry;
using Watershield.Devices.Muhammad;

namespace Watershield.HassnainSprint2Tests;

[TestClass]
public sealed class OperatorIntegrationTests
{
    [TestMethod]
    [DataRow("light-snow")]
    [DataRow("heavy-snow")]
    [DataRow("freezing-rain")]
    public void ControlsUsePolledInstances_CommandsPersistAndCancellationDoesNotChangeTelemetry(string scenario)
    {
        var devices = DeviceFactory.Create(Path.Combine(AppContext.BaseDirectory, "data", "scenarios", scenario), "R-01");
        var targets = OperatorTargetFactory.Create(devices);
        var telemetry = new TelemetryManager(devices, TimeSpan.FromSeconds(2));
        var controls = new OperatorControls((user, id) => user == "operator" && targets.Any(t => t.Device.DeviceId == id));
        try
        {
            foreach (var device in devices) device.Initialize();
            telemetry.Poll();
            Assert.HasCount(5, targets);
            foreach (var target in targets)
                Assert.AreSame(devices.Single(device => device.DeviceId == target.Device.DeviceId), target.Device);

            var blade = targets.Single(t => t.Device.DeviceId == "blade");
            var salt = targets.Single(t => t.Device.DeviceId == "salt");
            Assert.AreEqual(CommandOutcome.Success, controls.Submit(new(blade.Device, "SetBlade", "DOWN", "Lower blade"), "operator", _ => true).Result!.Outcome);
            Assert.AreEqual(CommandOutcome.Success, controls.Submit(new(salt.Device, "SetSaltRate", "60", "Set output"), "operator", _ => true).Result!.Outcome);
            for (int i = 0; i < 3; i++)
            {
                var snapshot = telemetry.Poll();
                Assert.AreEqual("DOWN", snapshot.Single(d => d.DeviceId == "blade").LatestPacket!.Values["blade_state"].Value);
                Assert.AreEqual(60, snapshot.Single(d => d.DeviceId == "salt").LatestPacket!.Values["salt_rate"].Value);
            }
            Assert.IsTrue(controls.Submit(new(blade.Device, "SetBlade", "UP", "Raise blade"), "operator", _ => false).Cancelled);
            Assert.AreEqual(CommandOutcome.Rejected, controls.Submit(new(salt.Device, "SetSaltRate", "63", "Set output"), "operator", _ => true).Result!.Outcome);
            var after = telemetry.Poll();
            Assert.AreEqual("DOWN", after.Single(d => d.DeviceId == "blade").LatestPacket!.Values["blade_state"].Value);
            Assert.AreEqual(60, after.Single(d => d.DeviceId == "salt").LatestPacket!.Values["salt_rate"].Value);
        }
        finally { foreach (var device in devices) device.Shutdown(); }
    }
}
