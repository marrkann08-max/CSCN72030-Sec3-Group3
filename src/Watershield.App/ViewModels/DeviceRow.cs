using System.Globalization;
using System.ComponentModel;
using Watershield.Core.Contracts;
using Watershield.Core.Telemetry;

namespace Watershield.App.ViewModels;

/// <summary>
/// Display projection for one device: units, core-provided freshness, last-valid time and error.
/// Update the existing row on the UI thread to preserve grid selection during polling.
/// </summary>
public sealed class DeviceRow : INotifyPropertyChanged
{
    private DeviceStatus deviceStatus;
    private TelemetryQuality quality;

    public event PropertyChangedEventHandler? PropertyChanged;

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
    public string Name { get; private set; }
    public string LastValid { get; private set; }
    public string Values { get; private set; }
    public string Age { get; private set; } = "—";
    public string Error { get; private set; } = "No current error";
    public IReadOnlyList<TelemetryPacket> History { get; private set; } = [];

    public void Update(DeviceSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.DeviceId != Id)
        {
            throw new ArgumentException("The snapshot must belong to this device.", nameof(snapshot));
        }

        Name = snapshot.Name;
        deviceStatus = snapshot.Status;
        quality = snapshot.Quality;
        Age = snapshot.AgeSeconds is { } seconds
            ? seconds.ToString("F1", CultureInfo.InvariantCulture) + " s"
            : "—";
        Error = string.IsNullOrWhiteSpace(snapshot.Error)
            ? "No current error"
            : snapshot.Error;
        History = snapshot.History.TakeLast(20).ToArray();
        Values = snapshot.LatestPacket is { } packet ? FormatValues(packet) : "No reading";
        LastValid = snapshot.History
            .LastOrDefault(reading => reading.Quality == TelemetryQuality.Ok)
            ?.TimestampUtc.ToLocalTime().ToString("HH:mm:ss")
            ?? "No valid reading";

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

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
