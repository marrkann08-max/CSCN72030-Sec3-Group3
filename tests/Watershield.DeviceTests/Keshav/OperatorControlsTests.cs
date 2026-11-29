using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Contracts;
using Watershield.Core.Controls;
using Watershield.Devices.Adilbhai;
using Watershield.Devices.Keshav;

namespace Watershield.DeviceTests.Keshav;

[TestClass]
public sealed class OperatorControlsTests
{
    [TestMethod]
    public void CancelledBladeCommandIsNeverSent()
    {
        var device = new RecordingActuator();
        var controls = new OperatorControls((_, _) => true);
        var request = new ControlRequest(device, "SetBlade", "DOWN", "Lower the blade");

        ControlFeedback feedback = controls.Submit(request, "Keshav", _ => false);

        Assert.IsTrue(feedback.Cancelled);
        Assert.IsNull(feedback.Result);
        Assert.AreEqual(0, device.Commands.Count);
        Assert.AreEqual("UP", device.State);
    }

    [TestMethod]
    public void ConfirmedCommandReturnsOutcomeStateAndIssuingUser()
    {
        var device = new RecordingActuator();
        var controls = new OperatorControls((user, id) => user == "Keshav" && id == device.DeviceId);
        string? confirmation = null;

        ControlFeedback feedback = controls.Submit(new(device, "SetBlade", "DOWN", "Lower the blade"), "Keshav",
            message => { confirmation = message; return true; });

        Assert.AreEqual(CommandOutcome.Success, feedback.Result?.Outcome);
        Assert.AreEqual("DOWN", feedback.Result?.NewState);
        Assert.HasCount(1, device.Commands);
        Assert.AreEqual("Keshav", device.Commands[0].IssuedBy);
        StringAssert.Contains(confirmation!, device.DeviceId);
        StringAssert.Contains(confirmation!, "DOWN");
        StringAssert.Contains(confirmation!, "Lower the blade");
    }

    [TestMethod]
    [DataRow("offline")]
    [DataRow("unauthorized")]
    [DataRow("anonymous")]
    public void InvalidSessionDoesNotPromptOrSend(string reason)
    {
        var device = new RecordingActuator();
        if (reason == "offline") device.Shutdown();
        var controls = new OperatorControls((_, _) => reason != "unauthorized");
        bool prompted = false;
        ControlFeedback feedback = controls.Submit(new(device, "SetBlade", "DOWN", "Lower blade"),
            reason == "anonymous" ? "" : "Keshav", _ => { prompted = true; return true; });

        Assert.AreEqual(CommandOutcome.Rejected, feedback.Result?.Outcome);
        Assert.IsFalse(prompted);
        Assert.IsEmpty(device.Commands);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void RechecksStatusAndPermissionsAfterConfirmation(bool disconnect)
    {
        var device = new RecordingActuator();
        bool allowed = true;
        var controls = new OperatorControls((_, _) => allowed);
        ControlFeedback feedback = controls.Submit(new(device, "SetBlade", "DOWN", "Lower blade"), "Keshav", _ =>
        {
            if (disconnect) device.Shutdown();
            else allowed = false;
            return true;
        });

        Assert.AreEqual(CommandOutcome.Rejected, feedback.Result?.Outcome);
        Assert.IsEmpty(device.Commands);
    }

    [TestMethod]
    public void RealBladeCancellationPreservesPositionAndConfirmationLowersIt()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(file, ["blade_state", "UP"]);
            var blade = new SnowplowBladeController("blade", "R1", file);
            blade.Initialize();
            var controls = new OperatorControls((_, _) => true);
            var request = new ControlRequest(blade, "SetBlade", "DOWN", "Lower blade");
            controls.Submit(request, "Keshav", _ => false);
            Assert.AreEqual(BladePosition.Up, blade.Position);
            Assert.AreEqual(CommandOutcome.Success, controls.Submit(request, "Keshav", _ => true).Result?.Outcome);
            Assert.AreEqual("DOWN", blade.ReadTelemetry().Values["blade_state"].Value);
        }
        finally { File.Delete(file); }
    }

    [TestMethod]
    public void RealSaltControllerAccepts60AndRejects130WithUsefulMessage()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(file, ["salt_rate_percent", "0"]);
            var salt = new SaltSpreaderController("salt", "R1", file);
            salt.Initialize();
            var controls = new OperatorControls((_, _) => true);
            ControlFeedback valid = controls.Submit(new(salt, "SetSaltRate", "60", "Set salt output"), "Keshav", _ => true);
            Assert.AreEqual(CommandOutcome.Success, valid.Result?.Outcome);
            Assert.AreEqual(60, salt.RatePercent);

            bool prompted = false;
            ControlFeedback invalid = controls.Submit(new(salt, "SetSaltRate", "130", "Set salt output"), "Keshav",
                _ => { prompted = true; return true; });
            Assert.AreEqual(CommandOutcome.Rejected, invalid.Result?.Outcome);
            StringAssert.Contains(invalid.Message, "Enter 0 to 100 %");
            Assert.IsFalse(prompted);
            Assert.AreEqual(60, salt.RatePercent);
        }
        finally { File.Delete(file); }
    }

    [TestMethod]
    [DataRow("SetSaltRate", "-5")]
    [DataRow("SetSaltRate", "11")]
    [DataRow("SetSaltRate", "abc")]
    [DataRow("SetBlade", "SIDEWAYS")]
    public void InvalidValuesNeverReachTheDevice(string action, string value)
    {
        var device = new RecordingActuator();
        var controls = new OperatorControls((_, _) => true);
        ControlFeedback result = controls.Submit(new(device, action, value, "Change output"), "Keshav", _ => true);
        Assert.AreEqual(CommandOutcome.Rejected, result.Result?.Outcome);
        Assert.IsEmpty(device.Commands);
    }

    [TestMethod]
    public void DeviceFailureIsDisplayedAsFailed()
    {
        var device = new RecordingActuator { ThrowOnExecute = true };
        ControlFeedback feedback = new OperatorControls((_, _) => true)
            .Submit(new(device, "SetBlade", "DOWN", "Lower blade"), "Keshav", _ => true);
        Assert.AreEqual(CommandOutcome.Failed, feedback.Result?.Outcome);
        StringAssert.Contains(feedback.Message, "Device disconnected");
    }

    private sealed class RecordingActuator : IActuator
    {
        public string DeviceId => "blade";
        public string Name => "Test blade";
        public DeviceStatus Status { get; private set; } = DeviceStatus.Online;
        public string State { get; private set; } = "UP";
        public bool ThrowOnExecute { get; init; }
        public List<ControlCommand> Commands { get; } = [];
        public event Action<DeviceEvent>? EventRaised { add { } remove { } }
        public void Initialize() => Status = DeviceStatus.Online;
        public void Shutdown() => Status = DeviceStatus.Offline;
        public TelemetryPacket ReadTelemetry() => throw new NotSupportedException();
        public CommandResult Execute(ControlCommand command)
        {
            if (ThrowOnExecute) throw new InvalidOperationException("Device disconnected");
            Commands.Add(command);
            State = command.Parameter!;
            return new(command.CommandId, CommandOutcome.Success, State, "Updated");
        }
    }
}
