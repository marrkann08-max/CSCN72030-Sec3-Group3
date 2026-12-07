using System.Collections.ObjectModel;
using Watershield.Core.Contracts;

namespace Watershield.Core.Risk;

public sealed class RiskEngine
{
    private static readonly (string Name, string Unit)[] RequiredFields =
    [
        ("road_temperature", "°C"), ("surface_temperature", "°C"), ("snow_depth", "cm"),
        ("relative_humidity", "%"), ("road_friction", ""), ("road_condition", "")
    ];

    private readonly object gate = new();
    private readonly IRiskRule[] rules;
    private readonly TimeProvider clock;
    private readonly Dictionary<string, RiskAssessment> history = new();
    private RiskOptions options;

    public RiskEngine(RiskOptions? options = null, IEnumerable<IRiskRule>? rules = null, TimeProvider? clock = null)
    {
        this.options = options ?? new RiskOptions();
        this.options.Validate();
        this.rules = rules?.ToArray() ?? [new FrictionRule(), new SnowAccumulationRule(), new IceFormationRule()];
        this.clock = clock ?? TimeProvider.System;
    }

    public void ReloadConfiguration(string path)
    {
        RiskOptions replacement = RiskOptions.Load(path);
        lock (gate) options = replacement;
    }

    /// <summary>Atomically replaces validated risk options for subsequent evaluations.</summary>
    public void UpdateOptions(RiskOptions replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        replacement.Validate();
        lock (gate) options = replacement;
    }

    public RiskAssessment Evaluate(string segmentId, IEnumerable<DeviceReading> readings, TimeSpan pollingInterval)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(segmentId);
        ArgumentNullException.ThrowIfNull(readings);
        if (pollingInterval <= TimeSpan.Zero || pollingInterval.Ticks > TimeSpan.MaxValue.Ticks / 3)
            throw new ArgumentOutOfRangeException(nameof(pollingInterval));

        lock (gate)
        {
            DateTimeOffset now = clock.GetUtcNow();
            var fields = new Dictionary<string, (TelemetryValue Value, DeviceReading Reading)>();
            foreach (DeviceReading reading in readings.Where(item => item.Packet.SegmentId == segmentId)
                .GroupBy(item => item.Packet.DeviceId)
                .Select(group => group.MaxBy(item => item.Packet.TimestampUtc)!)
                .OrderByDescending(item => item.Packet.TimestampUtc))
            {
                foreach (var field in reading.Packet.Values)
                    fields.TryAdd(field.Key, (field.Value, reading));
            }

            var values = new Dictionary<string, TelemetryValue>();
            foreach (var field in RequiredFields)
            {
                if (!fields.TryGetValue(field.Name, out var data)
                    || data.Reading.Status != DeviceStatus.Online
                    || data.Reading.Packet.Quality != TelemetryQuality.Ok
                    || now - data.Reading.Packet.TimestampUtc >= pollingInterval * 3
                    || data.Reading.Packet.TimestampUtc > now
                    || data.Value.Unit != field.Unit)
                    return Unavailable(segmentId, now);

                values.Add(field.Name, data.Value);
            }

            if (!TryInputs(values, out RiskInputs inputs)) return Unavailable(segmentId, now);

            double total = rules.Sum(rule => rule.Calculate(inputs, options));
            if (!double.IsFinite(total) || total < 0) return Unavailable(segmentId, now);
            int score = (int)Math.Round(Math.Min(total, 100), MidpointRounding.AwayFromZero);
            RiskLevel level = score >= options.CriticalMinimum ? RiskLevel.Critical
                : score >= options.HighMinimum ? RiskLevel.High
                : score >= options.ElevatedMinimum ? RiskLevel.Elevated : RiskLevel.Normal;
            var assessment = new RiskAssessment(segmentId, score, level,
                new ReadOnlyDictionary<string, TelemetryValue>(values), now);
            history[segmentId] = assessment;
            return assessment;
        }
    }

    private RiskAssessment Unavailable(string segmentId, DateTimeOffset now)
    {
        history.TryGetValue(segmentId, out RiskAssessment? previous);
        return new RiskAssessment(segmentId, null, null,
            ReadOnlyDictionary<string, TelemetryValue>.Empty, now, previous);
    }

    private static bool TryInputs(Dictionary<string, TelemetryValue> values, out RiskInputs inputs)
    {
        inputs = null!;
        if (!TryNumber(values["road_temperature"].Value, out double road)
            || !TryNumber(values["surface_temperature"].Value, out double surface)
            || !TryNumber(values["snow_depth"].Value, out double snow)
            || !TryNumber(values["relative_humidity"].Value, out double humidity)
            || !TryNumber(values["road_friction"].Value, out double friction)
            || snow < 0 || humidity is < 0 or > 100 || friction is < 0 or > 1
            || values["road_condition"].Value is not string condition)
            return false;

        condition = condition.Trim().ToUpperInvariant();
        if (condition is not ("DRY" or "WET" or "SNOW" or "ICE")) return false;
        inputs = new RiskInputs(road, surface, snow, humidity, friction, condition);
        return true;
    }

    private static bool TryNumber(object value, out double number)
    {
        number = value switch
        {
            double real => real,
            float real => real,
            decimal real => (double)real,
            int integer => integer,
            long integer => integer,
            _ => double.NaN
        };
        return double.IsFinite(number);
    }
}
