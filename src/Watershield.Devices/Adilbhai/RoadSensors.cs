using Watershield.Core.Contracts;
using Watershield.Devices.Muhammad;

namespace Watershield.Devices.Adilbhai;

/// <summary>Reads looped road-friction coefficients and publishes values from 0 through 1.</summary>
public sealed class RoadFrictionSensor : CsvWeatherSensor
{
    /// <summary>Creates a road-friction sensor for a road segment and CSV source.</summary>
    public RoadFrictionSensor(
        string deviceId,
        string segmentId,
        string csvPath,
        TimeProvider? clock = null)
        : base(deviceId, segmentId, csvPath, clock)
    {
    }

    /// <summary>Gets the operator-facing device name.</summary>
    public override string Name => "Road friction sensor";

    protected override string[] CsvColumns => ["friction_coefficient"];

    protected override Dictionary<string, TelemetryValue>? ParseRow(string[] fields)
    {
        if (fields.Length != 1 ||
            !TryNumber(fields[0], out double coefficient) ||
            coefficient is < 0 or > 1)
        {
            return null;
        }

        return new Dictionary<string, TelemetryValue>
        {
            ["road_friction"] = new(coefficient, "")
        };
    }
}

/// <summary>Reads looped road-surface condition codes from a scenario CSV.</summary>
public sealed class RoadConditionSensor : CsvWeatherSensor
{
    /// <summary>Creates a road-condition sensor for a road segment and CSV source.</summary>
    public RoadConditionSensor(
        string deviceId,
        string segmentId,
        string csvPath,
        TimeProvider? clock = null)
        : base(deviceId, segmentId, csvPath, clock)
    {
    }

    /// <summary>Gets the operator-facing device name.</summary>
    public override string Name => "Road condition sensor";

    protected override string[] CsvColumns => ["road_condition"];

    protected override Dictionary<string, TelemetryValue>? ParseRow(string[] fields)
    {
        if (fields.Length != 1)
        {
            return null;
        }

        string condition = fields[0].ToUpperInvariant();

        if (condition is not ("DRY" or "WET" or "SNOW" or "ICE"))
        {
            return null;
        }

        return new Dictionary<string, TelemetryValue>
        {
            ["road_condition"] = new(condition, "")
        };
    }
}
