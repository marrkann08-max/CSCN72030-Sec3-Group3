using Watershield.Core.Contracts;

namespace Watershield.Core.Telemetry;

public sealed record DeviceSnapshot(
    string DeviceId,
    string Name,
    DeviceStatus Status,
    TelemetryQuality Quality,
    TelemetryPacket? LatestPacket,
    double? AgeSeconds,
    IReadOnlyList<TelemetryPacket> History,
    string? Error);

public sealed class TelemetryManager
{
    public TelemetryManager(IEnumerable<ISensor> devices, TimeSpan interval, TimeProvider? clock = null)
    {
    }

    public event Action<IReadOnlyList<DeviceSnapshot>>? Updated;

    public IReadOnlyList<DeviceSnapshot> Poll() => throw new NotImplementedException();

    public IReadOnlyList<DeviceSnapshot> GetSnapshots() => throw new NotImplementedException();
}
