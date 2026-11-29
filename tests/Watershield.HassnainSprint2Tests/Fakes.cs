using Watershield.Core.Contracts;

namespace Watershield.HassnainSprint2Tests;

// clock we can move by hand so stale checks don't need real waiting
internal sealed class FakeClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;
}

// tiny sensor for the manager tests - counts up each read, or blows up if told to
internal sealed class FakeSensor(FakeClock clock, string id, string segment = "R1") : ISensor
{
    private int reads;

    public string DeviceId => id;
    public string Name => "Fake " + id;
    public DeviceStatus Status { get; set; } = DeviceStatus.Online;
    public Exception? FailWith { get; set; }

    public event Action<DeviceEvent>? EventRaised { add { } remove { } }

    public void Initialize() => Status = DeviceStatus.Online;
    public void Shutdown() => Status = DeviceStatus.Offline;

    public TelemetryPacket ReadTelemetry()
    {
        if (FailWith is not null) throw FailWith;
        reads++;
        return new TelemetryPacket(id, "Fake", segment, clock.GetUtcNow(),
            new Dictionary<string, TelemetryValue> { ["count"] = new((double)reads, "") },
            TelemetryQuality.Ok);
    }
}
