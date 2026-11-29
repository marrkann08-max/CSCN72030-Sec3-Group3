using Watershield.Core.Contracts;

namespace Watershield.HassnainSprint2Tests;

// stands in for the WPF dispatcher: posted work just waits in a queue until the test runs it,
// so we can control exactly when a "UI thread" poll happens
internal sealed class ManualUiContext : SynchronizationContext
{
    private readonly Queue<(SendOrPostCallback Callback, object? State)> queue = new();

    public int Pending
    {
        get { lock (queue) return queue.Count; }
    }

    public override void Post(SendOrPostCallback callback, object? state)
    {
        lock (queue) queue.Enqueue((callback, state));
    }

    public void RunPending()
    {
        while (true)
        {
            (SendOrPostCallback Callback, object? State) item;
            lock (queue)
            {
                if (queue.Count == 0) return;
                item = queue.Dequeue();
            }
            item.Callback(item.State);
        }
    }
}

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
