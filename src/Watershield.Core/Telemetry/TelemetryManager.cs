using Watershield.Core.Contracts;

namespace Watershield.Core.Telemetry;

/// <summary>
/// What the system currently knows about one device after a poll.
/// </summary>
/// <param name="DeviceId">The device's unique ID, e.g. <c>road-temp</c>.</param>
/// <param name="Name">Human-readable device name.</param>
/// <param name="Status">The device's own status (Online, Offline or Fault) at the time of the snapshot.</param>
/// <param name="Quality">
/// How far the latest reading can be trusted: <see cref="TelemetryQuality.Ok"/>,
/// <see cref="TelemetryQuality.Stale"/> (3 or more polling intervals old) or
/// <see cref="TelemetryQuality.Fault"/> (device not online, last read failed, no reading yet, or a future timestamp).
/// </param>
/// <param name="LatestPacket">The last reading that was read successfully, or <c>null</c> if none yet. It is kept even after a later failure, so check <paramref name="Quality"/> before trusting it.</param>
/// <param name="AgeSeconds">Seconds since <paramref name="LatestPacket"/> was taken, or <c>null</c> when there is no reading.</param>
/// <param name="History">Up to the last <see cref="TelemetryManager.HistoryLength"/> successful readings, oldest first.</param>
/// <param name="Error">Message from the last failed read, or "Device is offline."; <c>null</c> when the last read worked.</param>
public sealed record DeviceSnapshot(
    string DeviceId,
    string Name,
    DeviceStatus Status,
    TelemetryQuality Quality,
    TelemetryPacket? LatestPacket,
    double? AgeSeconds,
    IReadOnlyList<TelemetryPacket> History,
    string? Error);

/// <summary>
/// Reads every device once per <see cref="Poll"/>, keeps the latest reading and a short history
/// for each one, and decides whether each reading can still be trusted.
/// </summary>
/// <remarks>
/// <para>
/// Failure isolation: each device is read inside its own try/catch. Whatever one device throws only
/// marks that device as <see cref="TelemetryQuality.Fault"/> with the error message; the rest of the
/// poll carries on. Offline devices are skipped without being read.
/// </para>
/// <para>
/// Freshness: a reading becomes <see cref="TelemetryQuality.Stale"/> once it is three polling intervals
/// old, the same limit the risk engine uses (REQ-FUN-007).
/// </para>
/// <para>Thread-safe: polls and snapshot reads are serialized with a lock.</para>
/// </remarks>
public sealed class TelemetryManager
{
    /// <summary>How many successful readings are kept per device for history and trends.</summary>
    public const int HistoryLength = 20;

    private readonly object gate = new();
    private readonly ISensor[] devices;
    private TimeSpan staleAfter;
    private readonly TimeProvider clock;
    private readonly Dictionary<string, TelemetryPacket> latest = new();
    private readonly Dictionary<string, Queue<TelemetryPacket>> history = new();
    private readonly Dictionary<string, string> errors = new();

    /// <summary>Creates a manager for a fixed set of devices.</summary>
    /// <param name="devices">The devices to poll. Each needs a unique, nonblank ID.</param>
    /// <param name="interval">The polling interval; readings older than three intervals are reported as stale.</param>
    /// <param name="clock">Optional clock, so tests can control time. Defaults to the system clock.</param>
    /// <exception cref="ArgumentException">A device is null, has a blank ID, or two devices share an ID.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The interval is zero, negative or too large.</exception>
    public TelemetryManager(IEnumerable<ISensor> devices, TimeSpan interval, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(devices);
        if (interval <= TimeSpan.Zero || interval.Ticks > TimeSpan.MaxValue.Ticks / 3)
            throw new ArgumentOutOfRangeException(nameof(interval));

        this.devices = devices.ToArray();
        // check for nulls first, otherwise the duplicate check below would crash on them
        if (this.devices.Any(device => device is null || string.IsNullOrWhiteSpace(device.DeviceId))
            || this.devices.Select(device => device.DeviceId).Distinct().Count() != this.devices.Length)
            throw new ArgumentException("Devices need unique nonblank IDs.", nameof(devices));

        // same freshness limit as the risk engine (3 polling intervals)
        staleAfter = interval * 3;
        this.clock = clock ?? TimeProvider.System;
        foreach (ISensor device in this.devices)
            history.Add(device.DeviceId, new Queue<TelemetryPacket>());
    }

    /// <summary>Raised after every <see cref="Poll"/> with the same snapshots that <see cref="Poll"/> returns.</summary>
    public event Action<IReadOnlyList<DeviceSnapshot>>? Updated;

    /// <summary>Changes the freshness window used from the next telemetry cycle onward.</summary>
    public void UpdatePollingInterval(TimeSpan interval)
    {
        if (interval <= TimeSpan.Zero || interval.Ticks > TimeSpan.MaxValue.Ticks / 3)
            throw new ArgumentOutOfRangeException(nameof(interval));
        lock (gate) staleAfter = interval * 3;
    }

    /// <summary>
    /// Reads every online device once, updates the latest reading and history for each, and returns
    /// one snapshot per device in the order the devices were given.
    /// </summary>
    public IReadOnlyList<DeviceSnapshot> Poll()
    {
        IReadOnlyList<DeviceSnapshot> snapshots;
        lock (gate)
        {
            foreach (ISensor device in devices) ReadDevice(device);
            snapshots = BuildSnapshots();
        }

        // raised outside the lock so a slow listener can't block the next poll
        Updated?.Invoke(snapshots);
        return snapshots;
    }

    /// <summary>
    /// Returns the current snapshots without reading any device. Quality and age are recalculated
    /// against the clock, so a reading can turn stale between polls.
    /// </summary>
    public IReadOnlyList<DeviceSnapshot> GetSnapshots()
    {
        lock (gate) return BuildSnapshots();
    }

    private void ReadDevice(ISensor device)
    {
        if (device.Status == DeviceStatus.Offline)
        {
            errors[device.DeviceId] = "Device is offline.";
            return;
        }

        try
        {
            TelemetryPacket packet = device.ReadTelemetry();
            if (packet.DeviceId != device.DeviceId)
                throw new InvalidDataException("Reading belongs to another device.");

            latest[device.DeviceId] = packet;
            errors.Remove(device.DeviceId);
            Queue<TelemetryPacket> readings = history[device.DeviceId];
            readings.Enqueue(packet);
            while (readings.Count > HistoryLength) readings.Dequeue();
        }
        catch (Exception error)
        {
            // whatever one device throws, it only marks that device as faulty -
            // the rest of the poll carries on
            errors[device.DeviceId] = error.Message;
        }
    }

    private IReadOnlyList<DeviceSnapshot> BuildSnapshots()
    {
        DateTimeOffset now = clock.GetUtcNow();
        var snapshots = new List<DeviceSnapshot>(devices.Length);

        foreach (ISensor device in devices)
        {
            latest.TryGetValue(device.DeviceId, out TelemetryPacket? packet);
            errors.TryGetValue(device.DeviceId, out string? error);
            double? age = packet is null ? null : Math.Max(0, (now - packet.TimestampUtc).TotalSeconds);

            // only trust the reading if the device is online, the last read worked,
            // and the timestamp isn't from the future
            TelemetryQuality quality = TelemetryQuality.Fault;
            if (device.Status == DeviceStatus.Online && error is null && packet is not null && packet.TimestampUtc <= now)
            {
                quality = packet.Quality;
                if (quality == TelemetryQuality.Ok && now - packet.TimestampUtc >= staleAfter)
                    quality = TelemetryQuality.Stale;
            }

            snapshots.Add(new DeviceSnapshot(device.DeviceId, device.Name, device.Status, quality, packet, age,
                Array.AsReadOnly(history[device.DeviceId].ToArray()), error));
        }

        return snapshots.AsReadOnly();
    }
}
