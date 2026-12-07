using Watershield.Core.Risk;
using Watershield.Core.Alarms;
using Watershield.Core.Contracts;
using Watershield.Core.Controls;
using Watershield.Core.Mapping;
using Watershield.Core.Telemetry;
using Watershield.Core.Operations;

namespace Watershield.Core.Recommendations;

public sealed record DecisionResult(bool Completed, string Message, IReadOnlyList<ControlFeedback> Results);
public sealed record RecommendationDecision(Guid Id, string SegmentId, string User, bool Override, string Reason,
    DateTimeOffset TimestampUtc, IReadOnlyList<string> Commands);

/// <summary>Authorizes and audits the complete plan before executing its ordered commands.</summary>
public sealed class DecisionWorkflow(Func<string, bool> mayDecide, OperatorControls controls,
    Func<RecommendationDecision, bool> audit, TimeProvider? clock = null, Func<SystemSnapshot?>? currentSnapshot = null)
{
    private readonly TimeProvider clock = clock ?? TimeProvider.System;
    private readonly HashSet<Guid> completedAlarms = new();
    public DecisionResult Execute(Alarm alarm, SystemSnapshot snapshot, string user, bool overriding, string reason,
        IReadOnlyList<ControlRequest> plan, Func<string, bool> confirm)
    {
        DecisionResult Reject(string message) => new(false, message, []);
        if (!mayDecide(user)) return Reject("Only Dispatcher and Administrator users may decide recommendations.");
        if (alarm.State == AlarmState.Cleared || !alarm.EvidenceAvailable || alarm.Kind != AlarmKind.RoadRisk
            || !snapshot.Risks.TryGetValue(alarm.Source, out var risk) || !risk.IsAvailable || risk.Level is not (RiskLevel.High or RiskLevel.Critical)
            || snapshot.TimestampUtc > clock.GetUtcNow() || clock.GetUtcNow() - snapshot.TimestampUtc > TimeSpan.FromSeconds(180))
            return Reject("Current road-risk evidence is required.");
        if (completedAlarms.Contains(alarm.Id)) return Reject("A response was already completed for this alarm. Use direct controls for further treatment.");
        if (overriding && string.IsNullOrWhiteSpace(reason)) return Reject("Enter an override reason. Nothing was sent.");
        if (plan.Count == 0 || plan.Any(p => p.Device.Status != DeviceStatus.Online)) return Reject("The plan needs online target devices.");
        string description = string.Join("\n", plan.Select((p, i) => $"{i + 1}. {p.Device.Name}: {p.Action} {p.Parameter} — {p.Effect}"));
        if (!confirm((overriding ? "Override recommendation" : "Approve recommendation") + "\n" + description + "\nSend this ordered plan?"))
            return Reject("Decision cancelled. Nothing was sent.");
        if (!mayDecide(user)) return Reject("Your session no longer has decision permission.");
        var current = currentSnapshot?.Invoke() ?? snapshot;
        if (alarm.State == AlarmState.Cleared || !alarm.EvidenceAvailable || !current.Risks.TryGetValue(alarm.Source, out var currentRisk)
            || !currentRisk.IsAvailable || currentRisk.Level is not (RiskLevel.High or RiskLevel.Critical) || current.TimestampUtc > this.clock.GetUtcNow()
            || this.clock.GetUtcNow() - current.TimestampUtc > TimeSpan.FromSeconds(180))
            return Reject("Road evidence changed during confirmation. Review the current recommendation.");
        var decision = new RecommendationDecision(Guid.NewGuid(), alarm.Source, user, overriding, reason.Trim(), clock.GetUtcNow(),
            plan.Select(p => p.Device.DeviceId + ": " + p.Action + " " + p.Parameter).ToArray());
        if (!audit(decision)) return Reject("Decision could not be queued for audit. Nothing was sent.");
        var results = new List<ControlFeedback>();
        foreach (var request in plan)
        {
            if (!mayDecide(user)) return new(false, "Permission changed; remaining commands stopped.", results);
            var feedback = controls.Submit(request, user, _ => true);
            results.Add(feedback);
            if (feedback.Result?.Outcome != CommandOutcome.Success)
                return new(false, "Plan stopped after a rejected or failed command. Previous successful steps remain applied. " + feedback.Message, results);
        }
        completedAlarms.Add(alarm.Id);
        return new(true, overriding ? "Override recorded and chosen actions sent." : "Recommendation approved and commands sent in order.", results);
    }

    public static IReadOnlyList<ControlRequest> Plan(Recommendation recommendation, string segment,
        IReadOnlyList<IActuator> devices, string firstSegment, bool warningOnly = false)
    {
        IActuator Device(string id) => devices.Single(d => d.DeviceId == id);
        if (warningOnly || recommendation.VehicleId is null)
            return [new(Device(FleetSimulation.SignId(segment, firstSegment)), "SetMessage", "ICY ROAD AHEAD", "Warn drivers on the selected road")];
        string vehicle = recommendation.VehicleId;
        return [new(Device(FleetSimulation.ControllerId("dispatch", vehicle)), "Dispatch", segment, "Dispatch the selected available plow to this road"),
            new(Device(FleetSimulation.ControllerId("blade", vehicle)), "SetBlade", "DOWN", "Lower this vehicle's blade"),
            new(Device(FleetSimulation.ControllerId("salt", vehicle)), "SetSaltRate", (recommendation.SaltRate ?? 60).ToString(), "Set this vehicle's salt output")];
    }
}
