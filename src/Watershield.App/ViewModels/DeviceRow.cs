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
        TelemetryQuality quality)
    {
        Id = deviceId;
        Name = name;
        this.deviceStatus = deviceStatus;
        this.quality = quality;
    }

    public string Id { get; }
    public string Name { get; }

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
