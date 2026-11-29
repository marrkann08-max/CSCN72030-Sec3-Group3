using Watershield.Core.Contracts;

namespace Watershield.Core.Risk;

public enum RiskLevel { Normal, Elevated, High, Critical }

public sealed record DeviceReading(TelemetryPacket Packet, DeviceStatus Status);

public sealed record RiskAssessment(string SegmentId, int? Score, RiskLevel? Level,
    IReadOnlyDictionary<string, TelemetryValue> ContributingReadings, DateTimeOffset TimestampUtc,
    RiskAssessment? Historical = null)
{
    public bool IsAvailable => Score.HasValue;
    public string Message => IsAvailable ? $"{Score} / {Level}" : "Risk unavailable";
}
