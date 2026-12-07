using Watershield.Core.Contracts;
using Watershield.Core.Risk;

namespace Watershield.Core.Telemetry;

/// <summary>Everything one polling cycle produced, handed to every <see cref="SystemManager.CycleCompleted"/> listener.</summary>
/// <param name="Devices">One snapshot per device, with quality, latest reading, age, history and error.</param>
/// <param name="Risks">The risk assessment for every monitored road segment, keyed by segment ID. An unavailable assessment has no score.</param>
/// <param name="TimestampUtc">When the cycle finished.</param>
public sealed record SystemSnapshot(
    IReadOnlyList<DeviceSnapshot> Devices,
    IReadOnlyDictionary<string, RiskAssessment> Risks,
    DateTimeOffset TimestampUtc);

/// <summary>
/// Owns the running device set: starts the devices, polls them on a timer through
/// <see cref="TelemetryManager"/>, scores every road segment with <see cref="RiskEngine"/>, and publishes
/// a <see cref="SystemSnapshot"/> to listeners (dashboard, map, alarms, logging) after each cycle.
/// </summary>
/// <remarks>
/// <para>Each cycle: poll all devices → pass readings (with their trusted quality) to the risk engine → raise <see cref="CycleCompleted"/>.
/// This is the Observer pattern; the GUI, alarm manager and event logger all subscribe to the same event.</para>
/// <para>Lifecycle:</para>
/// <list type="bullet">
/// <item><description><see cref="StartAsync"/> initializes every device and starts polling straight away; calling it while running does nothing.</description></item>
/// <item><description><see cref="StopAsync"/> stops the timer, waits for the polling loop to finish and shuts every device down (all go Offline). A poll still queued on the UI thread is dropped, so nothing is published after stop.</description></item>
/// <item><description>Restart: calling <see cref="StartAsync"/> again after stop re-initializes the same devices.</description></item>
/// <item><description><see cref="DisposeAsync"/> stops and releases the manager; it cannot be started again afterwards.</description></item>
/// <item><description><see cref="UpdatePollingInterval"/> changes the interval while running, without restarting the devices; the stale limit follows it.</description></item>
/// </list>
/// <para>If a cycle throws (for example a listener fails), <see cref="PollingFailed"/> is raised and polling continues.</para>
/// </remarks>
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

    /// <summary>Creates a stopped system manager. Call <see cref="StartAsync"/> to begin polling.</summary>
    /// <param name="devices">The shared device set, normally from <c>DeviceFactory.Create</c>. IDs must be unique.</param>
    /// <param name="segments">Road segment IDs to score every cycle (duplicates are ignored).</param>
    /// <param name="risk">The risk engine used to score each segment.</param>
    /// <param name="interval">Wait between polling cycles (2 seconds by default; an Administrator can change it, see <see cref="UpdatePollingInterval"/>).</param>
    /// <param name="clock">Optional clock for tests. Defaults to the system clock.</param>
    /// <param name="uiContext">
    /// Optional UI synchronization context. When given (the app passes the WPF dispatcher's), each cycle runs
    /// on the UI thread, so operator commands and polling never touch a device at the same time.
    /// </param>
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
        foreach (var device in this.devices) device.EventRaised += RelayDeviceEvent;
    }

    /// <summary>The telemetry manager polling this device set; use it to read snapshots between cycles.</summary>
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

    /// <summary>Raised after every polling cycle with the device snapshots and segment risk assessments.</summary>
    public event Action<SystemSnapshot>? CycleCompleted;
    public event Action<DeviceEvent>? DeviceEventRaised;
    private void RelayDeviceEvent(DeviceEvent item) => DeviceEventRaised?.Invoke(item);

    /// <summary>Raised from the polling thread when a cycle throws (for example a listener fails). Polling keeps going.</summary>
    public event Action<Exception>? PollingFailed;

    /// <summary>Initializes every device and starts polling immediately, then every interval. Does nothing if already running.</summary>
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

    /// <summary>
    /// Stops polling, waits for the current cycle to end and shuts every device down. Nothing is published after
    /// this returns. Does nothing if not running. The system can be started again with <see cref="StartAsync"/>.
    /// </summary>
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

    /// <summary>Stops polling (see <see cref="StopAsync"/>) and releases the manager. It cannot be started again afterwards.</summary>
    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        foreach (var device in devices) device.EventRaised -= RelayDeviceEvent;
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
