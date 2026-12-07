using Watershield.Core.Contracts;
using Watershield.Core.Risk;

namespace Watershield.Core.Telemetry;

public sealed record SystemSnapshot(
    IReadOnlyList<DeviceSnapshot> Devices,
    IReadOnlyDictionary<string, RiskAssessment> Risks,
    DateTimeOffset TimestampUtc);

// starts the devices, polls them on a timer, scores each road segment and
// tells listeners (map, alarms, logging...) after every cycle
public sealed class SystemManager : IAsyncDisposable
{
    private readonly SemaphoreSlim lifecycle = new(1, 1);
    private readonly ISensor[] devices;
    private readonly string[] segments;
    private TimeSpan interval;
    private readonly object intervalGate = new();
    private TaskCompletionSource intervalChanged = NewIntervalSignal();
    private TimeSpan CurrentInterval { get { lock (intervalGate) return interval; } }
    private readonly RiskEngine risk;
    private readonly TimeProvider clock;
    private readonly SynchronizationContext? uiContext;
    private CancellationTokenSource? cancellation;
    private Task? pollingTask;

    // uiContext is optional: pass the WPF dispatcher's context so polling runs on the UI
    // thread, then operator commands and polling never touch a device at the same time
    public SystemManager(IEnumerable<ISensor> devices, IEnumerable<string> segments, RiskEngine risk,
        TimeSpan interval, TimeProvider? clock = null, SynchronizationContext? uiContext = null)
    {
        ArgumentNullException.ThrowIfNull(devices);
        ArgumentNullException.ThrowIfNull(segments);
        ArgumentNullException.ThrowIfNull(risk);

        this.devices = devices.ToArray();
        this.segments = segments.Distinct().ToArray();
        this.risk = risk;
        this.interval = interval;
        this.clock = clock ?? TimeProvider.System;
        this.uiContext = uiContext;
        Telemetry = new TelemetryManager(this.devices, interval, this.clock);
    }

    public TelemetryManager Telemetry { get; }

    /// <summary>Applies a new polling cadence to the next scheduled cycle without restarting devices.</summary>
    public void UpdatePollingInterval(TimeSpan replacement)
    {
        if (replacement <= TimeSpan.Zero || replacement.Ticks > TimeSpan.MaxValue.Ticks / 3)
            throw new ArgumentOutOfRangeException(nameof(replacement));
        TaskCompletionSource notify;
        lock (intervalGate)
        {
            interval = replacement;
            notify = intervalChanged;
            intervalChanged = NewIntervalSignal();
        }
        notify.TrySetResult();
        Telemetry.UpdatePollingInterval(replacement);
    }

    public event Action<SystemSnapshot>? CycleCompleted;

    // raised from the polling thread when a cycle blows up (e.g. a listener throws)
    public event Action<Exception>? PollingFailed;

    public async Task StartAsync()
    {
        await lifecycle.WaitAsync();
        try
        {
            if (pollingTask is not null) return; // already running

            foreach (ISensor device in devices) device.Initialize();
            cancellation = new CancellationTokenSource();
            CancellationToken token = cancellation.Token;
            pollingTask = Task.Run(() => RunAsync(token));
        }
        finally
        {
            lifecycle.Release();
        }
    }

    public async Task StopAsync()
    {
        await lifecycle.WaitAsync();
        try
        {
            if (pollingTask is null) return;

            cancellation!.Cancel();
            try
            {
                await pollingTask;
            }
            catch (OperationCanceledException)
            {
                // normal way for the loop to end
            }
            finally
            {
                foreach (ISensor device in devices) device.Shutdown();
                cancellation.Dispose();
                cancellation = null;
                pollingTask = null;
            }
        }
        finally
        {
            lifecycle.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        lifecycle.Dispose();
    }

    private async Task RunAsync(CancellationToken token)
    {
        while (true)
        {
            try
            {
                await RunCycleAsync(token);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                // one bad cycle shouldn't stop polling for good
                PollingFailed?.Invoke(error);
            }
            await WaitForNextCycleAsync(token);
        }
    }

    private async Task WaitForNextCycleAsync(CancellationToken token)
    {
        while (true)
        {
            TimeSpan nextInterval;
            Task changed;
            lock (intervalGate)
            {
                nextInterval = interval;
                changed = intervalChanged.Task;
            }

            using var delayCancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
            Task delay = Task.Delay(nextInterval, clock, delayCancellation.Token);
            if (await Task.WhenAny(delay, changed) == delay)
            {
                await delay;
                return;
            }

            delayCancellation.Cancel();
            try { await delay; }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        }
    }

    private static TaskCompletionSource NewIntervalSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private Task RunCycleAsync(CancellationToken token)
    {
        if (uiContext is null)
        {
            PollCycle(token);
            return Task.CompletedTask;
        }

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        uiContext.Post(_ =>
        {
            // the UI thread might only get to this after StopAsync has finished and the
            // devices are shut down - in that case just drop it, don't poll or publish
            if (token.IsCancellationRequested)
            {
                done.TrySetCanceled(token);
                return;
            }

            try
            {
                PollCycle(token);
                done.SetResult();
            }
            catch (Exception error)
            {
                done.SetException(error);
            }
        }, null);

        // if the window is closing and the dispatcher never runs this, stop can still finish
        return done.Task.WaitAsync(token);
    }

    private void PollCycle(CancellationToken token)
    {
        IReadOnlyList<DeviceSnapshot> readings = Telemetry.Poll();

        // hand the risk engine our view of quality (so stale/faulty readings make it "unavailable")
        DeviceReading[] inputs = readings
            .Where(item => item.LatestPacket is not null)
            .Select(item => new DeviceReading(item.LatestPacket! with { Quality = item.Quality }, item.Status))
            .ToArray();

        var risks = segments.ToDictionary(id => id, id => risk.Evaluate(id, inputs, CurrentInterval));

        // stop may have been asked for while this poll was running - don't publish after that
        if (token.IsCancellationRequested) return;
        CycleCompleted?.Invoke(new SystemSnapshot(readings, risks, clock.GetUtcNow()));
    }
}
