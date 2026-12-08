using Watershield.Core.Alarms;
using Watershield.Core.Contracts;
using Watershield.Core.Controls;
using Watershield.Core.Telemetry;

namespace Watershield.Core.History;

/// <summary>Translates polling, alarm and command notifications into history records.</summary>
/// <remarks>Attach before polling or sending commands. Dispose to detach subscribed callbacks.</remarks>
public sealed class EventLogBindings(EventLogger logger, TimeSpan? sampleInterval = null) : IDisposable
{
    private readonly List<Action> unsubscribe = new();
    private readonly Dictionary<SystemManager, Action> managerSubscriptions = new();
    private Action? detachControls;
    public void Detach(SystemManager manager)
    {
        if (managerSubscriptions.Remove(manager, out var detach)) detach();
    }

    public void Attach(SystemManager manager)
    {
        if (managerSubscriptions.ContainsKey(manager)) return;
        DateTimeOffset? lastSample = null;
        void OnDeviceEvent(DeviceEvent item) => logger.Log(item.DeviceId, "Device", "Warning", "System", item.Message, item, item.TimestampUtc);
        manager.DeviceEventRaised += OnDeviceEvent;

        void OnCycle(SystemSnapshot snapshot)
        {
            if (lastSample is DateTimeOffset last && snapshot.TimestampUtc - last < (sampleInterval ?? TimeSpan.Zero)) return;
            lastSample = snapshot.TimestampUtc;
            foreach (var device in snapshot.Devices)
                logger.Log(device.DeviceId, "Telemetry",
                    device.Status == DeviceStatus.Online && device.Quality == TelemetryQuality.Ok ? "Info" : "Warning",
                    "System", "Sampled telemetry", new { device.DeviceId, device.Name, device.Status, device.Quality, device.LatestPacket, device.AgeSeconds, device.Error }, snapshot.TimestampUtc);
            foreach (var risk in snapshot.Risks.Values)
                logger.Log(risk.SegmentId, "Risk", risk.Level?.ToString() switch { "Critical" => "Critical", "High" => "High", "Elevated" or null => "Warning", _ => "Info" },
                    "System", risk.Message, risk, risk.TimestampUtc);
        }
        manager.CycleCompleted += OnCycle;
        managerSubscriptions[manager] = () => { manager.DeviceEventRaised -= OnDeviceEvent; manager.CycleCompleted -= OnCycle; };
    }

    public void Attach(AlarmManager manager)
    {
        void OnAlarm(AlarmChange change) => LogAlarm(change);
        manager.Changed += OnAlarm;
        unsubscribe.Add(() => manager.Changed -= OnAlarm);
    }

    public void LogAlarm(AlarmChange change) => logger.Log(change.Alarm.Source, "Alarm",
        change.Alarm.Severity.ToString(), change.User, change.Transition, change, change.TimestampUtc);

    public void Attach(OperatorControls controls)
    {
        detachControls?.Invoke();
        void OnCommand(ControlRequest request, string actor, ControlFeedback feedback) =>
            logger.Log(request.Device.DeviceId, "Command",
                feedback.Cancelled || feedback.Result?.Outcome == CommandOutcome.Success ? "Info" : "Warning",
                actor, feedback.Message, new { request.Action, request.Parameter, feedback.Cancelled, feedback.Result });
        controls.Completed += OnCommand;
        detachControls = () => controls.Completed -= OnCommand;
    }

    public void Dispose()
    {
        foreach (var detach in managerSubscriptions.Values) detach();
        managerSubscriptions.Clear();
        detachControls?.Invoke(); detachControls = null;
        foreach (var detach in unsubscribe) detach();
        unsubscribe.Clear();
    }
}
