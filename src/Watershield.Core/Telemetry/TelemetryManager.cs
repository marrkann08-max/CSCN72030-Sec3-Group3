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

// polls every device, remembers the latest + last few readings for each one,
// and works out whether a reading can still be trusted (Ok / Stale / Fault)
public sealed class TelemetryManager
{
    public const int HistoryLength = 20;

    private readonly object gate = new();
    private readonly ISensor[] devices;
    private TimeSpan staleAfter;
    private readonly TimeProvider clock;
    private readonly Dictionary<string, TelemetryPacket> latest = new();
    private readonly Dictionary<string, Queue<TelemetryPacket>> history = new();
    private readonly Dictionary<string, string> errors = new();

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

    public event Action<IReadOnlyList<DeviceSnapshot>>? Updated;

    /// <summary>Changes the freshness window used from the next telemetry cycle onward.</summary>
    public void UpdatePollingInterval(TimeSpan interval)
    {
        if (interval <= TimeSpan.Zero || interval.Ticks > TimeSpan.MaxValue.Ticks / 3)
            throw new ArgumentOutOfRangeException(nameof(interval));
        lock (gate) staleAfter = interval * 3;
    }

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
