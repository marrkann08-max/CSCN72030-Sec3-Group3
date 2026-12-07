using Watershield.Core.Risk;
using Watershield.Core.Telemetry;

namespace Watershield.Core.Operations;

public sealed record RiskSample(DateTimeOffset TimestampUtc, int? Score);
public sealed record ResponseMarker(DateTimeOffset TimestampUtc, int BeforeScore, string Action, string User);
public sealed record ResponseTrend(IReadOnlyList<RiskSample> Samples, IReadOnlyList<ResponseMarker> Responses,
    string Assessment);

/// <summary>Bounded observations and response markers; never assumes controls caused a change in weather.</summary>
public sealed class ResponseTracker
{
    private readonly Dictionary<string, Queue<RiskSample>> samples = new();
    private readonly Dictionary<string, Queue<ResponseMarker>> responses = new();
    public TimeSpan ExpectedInterval { get; set; } = TimeSpan.FromSeconds(2);
    public TimeSpan EvaluationPeriod { get; set; } = TimeSpan.FromMinutes(2);
    public void Update(SystemSnapshot snapshot)
    {
        foreach (var risk in snapshot.Risks.Values)
        {
            if (!samples.TryGetValue(risk.SegmentId, out var queue)) samples[risk.SegmentId] = queue = new();
            queue.Enqueue(new(risk.TimestampUtc, risk.Score));
            while (queue.Count > Math.Clamp((int)EvaluationPeriod.TotalSeconds + 300, 300, 3900)) queue.Dequeue();
        }
    }
    public void Mark(string segment, DateTimeOffset time, int before, string action, string user)
    {
        if (!responses.TryGetValue(segment, out var queue)) responses[segment] = queue = new();
        queue.Enqueue(new(time, before, action, user));
        while (queue.Count > 30) queue.Dequeue();
    }
    public ResponseTrend For(string segment, DateTimeOffset now)
    {
        var history = samples.GetValueOrDefault(segment)?.ToArray() ?? [];
        var actions = responses.GetValueOrDefault(segment)?.ToArray() ?? [];
        var last = actions.LastOrDefault();
        string assessment = "No response recorded.";
        if (last is not null)
        {
            var after = history.Where(s => s.TimestampUtc > last.TimestampUtc).ToArray();
            var current = after.LastOrDefault();
            var baseline = history.LastOrDefault(s => s.TimestampUtc <= last.TimestampUtc);
            var relevant = baseline is null ? after : new[] { baseline }.Concat(after).ToArray();
            bool covered = baseline?.Score is not null && last.TimestampUtc - baseline.TimestampUtc <= ExpectedInterval * 3
                && after.Length > 0 && after.All(s => s.Score.HasValue)
                && relevant.Zip(relevant.Skip(1), (a, b) => b.TimestampUtc - a.TimestampUtc).All(gap => gap <= ExpectedInterval * 3)
                && current is not null && now - current.TimestampUtc < ExpectedInterval * 3;
            assessment = current?.Score is null ? "Current risk unavailable; result cannot be assessed."
                : current.Score < last.BeforeScore ? $"Observed improvement: {last.BeforeScore} → {current.Score}."
                : now - last.TimestampUtc < EvaluationPeriod ? "Observing response…"
                : !covered ? "Insufficient continuous observations to assess improvement."
                : "No improvement";
        }
        return new(history, actions, assessment);
    }
}
