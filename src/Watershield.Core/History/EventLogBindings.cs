using Watershield.Core.Alarms;
using Watershield.Core.Contracts;
using Watershield.Core.Controls;
using Watershield.Core.Telemetry;

namespace Watershield.Core.History;

/// <summary>Translates polling, alarm and command notifications into history records.</summary>
/// <remarks>Attach before polling or sending commands. Dispose to detach subscribed callbacks.</remarks>
public sealed class EventLogBindings(EventLogger logger) : IDisposable
{
    private readonly List<Action> unsubscribe = new();

    public void Attach(SystemManager manager)
    {
        void OnCycle(SystemSnapshot snapshot)
        {
            foreach (var device in snapshot.Devices)
                logger.Log(device.DeviceId, "Telemetry",
                    device.Status == DeviceStatus.Online && device.Quality == TelemetryQuality.Ok ? "Info" : "Warning",
                    "System", "Sampled telemetry", device, snapshot.TimestampUtc);
            foreach (var risk in snapshot.Risks.Values)
                logger.Log(risk.SegmentId, "Risk", risk.Score is >= 80 ? "Critical" : risk.Score is >= 60 ? "High" : risk.Score is >= 40 or null ? "Warning" : "Info",
                    "System", risk.Message, risk, risk.TimestampUtc);
        }
        manager.CycleCompleted += OnCycle;
        unsubscribe.Add(() => manager.CycleCompleted -= OnCycle);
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
        void OnCommand(ControlRequest request, string actor, ControlFeedback feedback) =>
            logger.Log(request.Device.DeviceId, "Command",
                feedback.Cancelled || feedback.Result?.Outcome == CommandOutcome.Success ? "Info" : "Warning",
                actor, feedback.Message, new { request.Action, request.Parameter, feedback.Cancelled, feedback.Result });
        controls.Completed += OnCommand;
        unsubscribe.Add(() => controls.Completed -= OnCommand);
    }

    public void Dispose()
    {
        foreach (var detach in unsubscribe) detach();
        unsubscribe.Clear();
    }
}
