using Watershield.Core.Contracts;
using Watershield.Core.Risk;

namespace Watershield.Core.Telemetry;

public sealed record SystemSnapshot(
    IReadOnlyList<DeviceSnapshot> Devices,
    IReadOnlyDictionary<string, RiskAssessment> Risks,
    DateTimeOffset TimestampUtc);

public sealed class SystemManager : IAsyncDisposable
{
    public SystemManager(IEnumerable<ISensor> devices, IEnumerable<string> segments, RiskEngine risk,
        TimeSpan interval, TimeProvider? clock = null, SynchronizationContext? uiContext = null)
    {
        Telemetry = new TelemetryManager(devices, interval, clock);
    }

    public TelemetryManager Telemetry { get; }

    public event Action<SystemSnapshot>? CycleCompleted;
    public event Action<Exception>? PollingFailed;

    public Task StartAsync() => throw new NotImplementedException();

    public Task StopAsync() => throw new NotImplementedException();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
