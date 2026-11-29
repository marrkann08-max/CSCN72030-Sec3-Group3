using System.Globalization;
using Watershield.Core.Contracts;

namespace Watershield.App.ViewModels;

public sealed class DeviceRow
{
    private readonly DeviceStatus deviceStatus;
    private readonly TelemetryQuality quality;

    public DeviceRow(
        string deviceId,
        string name,
        DeviceStatus deviceStatus,
        TelemetryQuality quality,
        DateTimeOffset? lastValidTimestampUtc = null,
        TelemetryPacket? latestPacket = null)
    {
        Id = deviceId;
        Name = name;
        this.deviceStatus = deviceStatus;
        this.quality = quality;
        LastValid = lastValidTimestampUtc?.ToLocalTime().ToString("HH:mm:ss")
            ?? "No valid reading";
        Values = latestPacket is null ? "No reading" : FormatValues(latestPacket);
    }

    public string Id { get; }
    public string Name { get; }
    public string LastValid { get; }
    public string Values { get; }

    public static string FormatValues(TelemetryPacket packet)
    {
        if (packet.Values.Count == 0)
        {
            return "No usable reading";
        }

        return string.Join(" | ", packet.Values.Select(field =>
            $"{field.Key.Replace('_', ' ')}: " +
            $"{Convert.ToString(field.Value.Value, CultureInfo.InvariantCulture)} {field.Value.Unit}".TrimEnd()));
    }

    public string Status => deviceStatus switch
    {
        DeviceStatus.Offline => "OFFLINE",
        DeviceStatus.Fault => "FAULT",
        _ => quality switch
        {
            TelemetryQuality.Ok => "ONLINE",
            TelemetryQuality.Stale => "STALE",
            _ => "FAULT"
        }
    };
}
