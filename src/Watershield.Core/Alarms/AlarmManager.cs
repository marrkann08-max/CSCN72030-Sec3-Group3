using Watershield.Core.Risk;
using System.Globalization;
using Watershield.Core.Contracts;
using Watershield.Core.Telemetry;

namespace Watershield.Core.Alarms;

public enum AlarmSeverity { Warning, High, Critical }
public enum AlarmState { ActiveUnacknowledged, Acknowledged, Cleared }
public enum AlarmKind { RoadRisk, DeviceHealth }

public sealed record Alarm(
    Guid Id,
    AlarmKind Kind,
    string Source,
    AlarmSeverity Severity,
    string Description,
    string Value,
    AlarmState State,
    DateTimeOffset RaisedUtc,
    DateTimeOffset LastNotifiedUtc,
    string? AcknowledgedBy = null,
    DateTimeOffset? AcknowledgedUtc = null,
    DateTimeOffset? ClearedUtc = null,
    bool Renotified = false,
    bool EvidenceAvailable = true);

public sealed record AlarmChange(Alarm Alarm, string Transition, string User, DateTimeOffset TimestampUtc);

public sealed class AlarmManager
{
    private readonly object gate = new();
    private readonly TimeProvider clock;
    private readonly Func<string, bool> canAcknowledge;
    private readonly Dictionary<Guid, Alarm> alarms = new();
    private readonly Dictionary<(AlarmKind Kind, string Source), Guid> active = new();

    public event Action<AlarmChange>? Changed;

    public AlarmManager(Func<string, bool> canAcknowledge, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(canAcknowledge);
        this.canAcknowledge = canAcknowledge;
        this.clock = clock ?? TimeProvider.System;
    }

    public IReadOnlyList<Alarm> GetAll()
    {
        lock (gate)
            return Array.AsReadOnly(alarms.Values.OrderByDescending(a => a.RaisedUtc).ToArray());
    }

    public void Update(SystemSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var changes = new List<AlarmChange>();
        lock (gate)
        {
            foreach (var risk in snapshot.Risks.Values)
            {
                var key = (AlarmKind.RoadRisk, risk.SegmentId);
                if (!risk.IsAvailable)
                {
                    MarkEvidenceUnavailable(key, changes);
                    continue;
                }

                if (risk.Score is int score && risk.Level is RiskLevel.High or RiskLevel.Critical)
                    Signal(key, risk.Level == RiskLevel.Critical ? AlarmSeverity.Critical : AlarmSeverity.High,
                        "Road risk reached High or Critical.", score.ToString(CultureInfo.InvariantCulture), changes);
                else
                    Clear(key, changes);
            }

            foreach (var device in snapshot.Devices)
            {
                var key = (AlarmKind.DeviceHealth, device.DeviceId);
                var invalid = InvalidValues(device.LatestPacket);
                if (device.Status != DeviceStatus.Online || device.Quality != TelemetryQuality.Ok || invalid)
                    Signal(key, AlarmSeverity.Warning,
                        $"{device.Name}: {device.Error ?? "restore valid, current telemetry"}",
                        invalid ? "Invalid value" : $"{device.Status} / {device.Quality}", changes);
                else
                    Clear(key, changes);
            }

            foreach (var key in active.Keys.Where(k => k.Kind == AlarmKind.RoadRisk && !snapshot.Risks.ContainsKey(k.Source)).ToArray())
                MarkEvidenceUnavailable(key, changes);
            Renotify(changes);
        }
        Publish(changes);
    }

    public bool Acknowledge(Guid id, string user)
    {
        var changes = new List<AlarmChange>();
        lock (gate)
        {
            if (string.IsNullOrWhiteSpace(user) || !canAcknowledge(user))
                throw new UnauthorizedAccessException("Your session cannot acknowledge alarms.");
            if (!alarms.TryGetValue(id, out var alarm) || alarm.State != AlarmState.ActiveUnacknowledged)
                return false;
            Save(alarm with { State = AlarmState.Acknowledged, AcknowledgedBy = user,
                AcknowledgedUtc = clock.GetUtcNow(), Renotified = false }, "Acknowledged", user, changes);
        }
        Publish(changes);
        return true;
    }

    public void Tick()
    {
        var changes = new List<AlarmChange>();
        lock (gate) Renotify(changes);
        Publish(changes);
    }

    private void Signal((AlarmKind Kind, string Source) key, AlarmSeverity severity, string description, string value, List<AlarmChange> changes)
    {
        var now = clock.GetUtcNow();
        if (!active.TryGetValue(key, out var id))
        {
            var alarm = new Alarm(Guid.NewGuid(), key.Kind, key.Source, severity, description, value,
                AlarmState.ActiveUnacknowledged, now, now);
            active[key] = alarm.Id;
            Save(alarm, "Raised", "System", changes);
            return;
        }

        var current = alarms[id];
        var next = current with { Severity = severity, Description = description, Value = value,
            EvidenceAvailable = true, Renotified = severity == AlarmSeverity.Critical && current.Renotified };
        var transition = "Updated";
        if (severity > current.Severity)
        {
            next = next with { State = AlarmState.ActiveUnacknowledged, AcknowledgedBy = null,
                AcknowledgedUtc = null, LastNotifiedUtc = now, Renotified = false };
            transition = "Escalated";
        }
        if (next != current) Save(next, transition, "System", changes);
    }

    private void MarkEvidenceUnavailable((AlarmKind Kind, string Source) key, List<AlarmChange> changes)
    {
        if (active.TryGetValue(key, out var id) && alarms[id].EvidenceAvailable)
            Save(alarms[id] with { EvidenceAvailable = false }, "Evidence unavailable", "System", changes);
    }

    private void Clear((AlarmKind Kind, string Source) key, List<AlarmChange> changes)
    {
        if (!active.Remove(key, out var id)) return;
        Save(alarms[id] with { State = AlarmState.Cleared, ClearedUtc = clock.GetUtcNow(), Renotified = false }, "Cleared", "System", changes);
    }

    private void Renotify(List<AlarmChange> changes)
    {
        var now = clock.GetUtcNow();
        foreach (var id in active.Values.ToArray())
        {
            var alarm = alarms[id];
            if (alarm.Severity == AlarmSeverity.Critical && alarm.State == AlarmState.ActiveUnacknowledged
                && !alarm.Renotified && now - alarm.LastNotifiedUtc >= TimeSpan.FromSeconds(60))
                Save(alarm with { Renotified = true, LastNotifiedUtc = now }, "Renotified", "System", changes);
        }
    }

    private void Save(Alarm alarm, string transition, string user, List<AlarmChange> changes)
    {
        alarms[alarm.Id] = alarm;
        changes.Add(new AlarmChange(alarm, transition, user, clock.GetUtcNow()));
    }

    private void Publish(IEnumerable<AlarmChange> changes)
    {
        foreach (var change in changes) Changed?.Invoke(change);
    }

    private static bool InvalidValues(TelemetryPacket? packet)
    {
        if (packet is null) return true;
        foreach (var field in packet.Values)
        {
            if (field.Value.Value is not double number) continue;
            if (!double.IsFinite(number)) return true;
            if (field.Key == "road_friction" && number is < 0 or > 1) return true;
            if (field.Key == "relative_humidity" && number is < 0 or > 100) return true;
            if ((field.Key is "snow_depth" or "wind_speed" or "speed") && number < 0) return true;
        }
        return false;
    }
}
