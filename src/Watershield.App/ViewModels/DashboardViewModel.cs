using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Watershield.Core.Contracts;
using Watershield.Core.Telemetry;

namespace Watershield.App.ViewModels;

public sealed record ReadingRow(string Time, string Values, string Quality);
public sealed record RiskRow(string Segment, string Score, string Level, string Historical);
public sealed record AlarmRow(Guid Id, string Severity, string Source, string Message,
    DateTimeOffset RaisedUtc, bool IsAcknowledged, bool IsCleared);

/// <summary>
/// Projects shared telemetry and alarms into the operator shell. Apply updates on the UI thread.
/// Owns selection/history and permission-aware navigation, not device polling or command execution.
/// </summary>
public sealed class DashboardViewModel : INotifyPropertyChanged
{
    private int pageIndex;
    private DeviceRow? selectedDevice;
    private string? selectedMetric;
    private bool alarmFeedConnected;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string UserName { get; private set; } = "Preview viewer";
    public bool CanAccessControls { get; private set; }

    public ObservableCollection<DeviceRow> Devices { get; } = [];
    public ObservableCollection<ReadingRow> History { get; } = [];
    public ObservableCollection<RiskRow> Risks { get; } = [];
    public ObservableCollection<AlarmRow> Alarms { get; } = [];
    public int DeviceCount => Devices.Count;
    public int HealthyCount => Devices.Count(device => device.Status == "ONLINE");
    public string HighestRisk { get; private set; } = "Risk unavailable";
    public string Weather { get; private set; } = "No current weather reading";
    public string Vehicles { get; private set; } = "0 reporting · 0 available";
    public string LastUpdated { get; private set; } = "—";
    public string StatusMessage { get; private set; } = "Waiting for the first telemetry cycle.";
    public bool HasAlarms => Alarms.Count > 0;
    public bool HasCritical => Alarms.Any(alarm => alarm.Severity == "Critical");
    public string AlarmHeadline => !alarmFeedConnected ? "Alarm feed not connected"
        : Alarms.Count == 0 ? "No active alarms"
        : $"{Alarms[0].Severity}: {Alarms[0].Source} · {Alarms[0].Message}";

    public void ApplyAlarms(IEnumerable<AlarmRow> alarms)
    {
        alarmFeedConnected = true;
        Alarms.Clear();
        foreach (var alarm in alarms.Where(alarm => !alarm.IsCleared)
            .OrderByDescending(alarm => alarm.Severity == "Critical" ? 3 : alarm.Severity == "High" ? 2 : 1)
            .ThenBy(alarm => alarm.IsAcknowledged).ThenByDescending(alarm => alarm.RaisedUtc))
        {
            Alarms.Add(alarm);
        }
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    public void ReportError(string message)
    {
        StatusMessage = message;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StatusMessage)));
    }
    public ObservableCollection<string> Metrics { get; } = [];
    public PointCollection TrendPoints { get; private set; } = [];
    public string TrendRange { get; private set; } = "Select a numeric reading to see its trend.";

    public string? SelectedMetric
    {
        get => selectedMetric;
        set
        {
            if (selectedMetric == value)
            {
                return;
            }

            selectedMetric = value;
            RefreshTrend();
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedMetric)));
        }
    }

    public DeviceRow? SelectedDevice
    {
        get => selectedDevice;
        set
        {
            if (ReferenceEquals(selectedDevice, value))
            {
                return;
            }

            selectedDevice = value;
            RefreshHistory();
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedDevice)));
        }
    }

    public void ApplySnapshot(SystemSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        foreach (DeviceSnapshot device in snapshot.Devices)
        {
            DeviceRow? row = Devices.FirstOrDefault(existing => existing.Id == device.DeviceId);
            if (row is null)
            {
                row = new DeviceRow(device.DeviceId, device.Name, device.Status, device.Quality);
                row.Update(device);
                Devices.Add(row);
            }
            else
            {
                row.Update(device);
            }
        }

        var currentIds = snapshot.Devices.Select(device => device.DeviceId).ToHashSet();
        foreach (DeviceRow removed in Devices.Where(row => !currentIds.Contains(row.Id)).ToArray())
        {
            Devices.Remove(removed);
        }

        if (SelectedDevice is null || !Devices.Contains(SelectedDevice))
        {
            SelectedDevice = Devices.FirstOrDefault();
        }

        RefreshHistory();
        Risks.Clear();
        foreach (var risk in snapshot.Risks.Values.OrderByDescending(risk => risk.Score ?? -1))
        {
            Risks.Add(new RiskRow(risk.SegmentId, risk.Score?.ToString() ?? "—",
                risk.Level?.ToString() ?? "Unavailable",
                risk.Historical is { } old ? $"Historical {old.Score} at {old.TimestampUtc:u}" : ""));
        }
        HighestRisk = snapshot.Risks.Values.Where(risk => risk.IsAvailable)
            .OrderByDescending(risk => risk.Score).Select(risk => risk.Message)
            .FirstOrDefault() ?? "Risk unavailable";
        var healthy = snapshot.Devices.Where(device => device.Status == DeviceStatus.Online &&
            device.Quality == TelemetryQuality.Ok).Select(device => device.LatestPacket)
            .OfType<TelemetryPacket>().ToArray();
        var weather = healthy.FirstOrDefault(packet => packet.Values.ContainsKey("air_temperature"));
        Weather = weather is null ? "No current weather reading" : DeviceRow.FormatValues(weather);
        var vehicles = healthy.Where(packet => packet.Values.ContainsKey("latitude") &&
            packet.Values.ContainsKey("vehicle_status")).ToArray();
        int available = vehicles.Count(packet => packet.Values["vehicle_status"].Value.ToString() == "AVAILABLE");
        Vehicles = $"{vehicles.Length} reporting · {available} available";
        LastUpdated = snapshot.TimestampUtc.ToLocalTime().ToString("HH:mm:ss");
        StatusMessage = $"{HealthyCount}/{DeviceCount} devices online";
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    private void RefreshHistory()
    {
        History.Clear();
        if (SelectedDevice is null)
        {
            RefreshMetrics();
            return;
        }

        foreach (var packet in SelectedDevice.History)
        {
            History.Add(new ReadingRow(
                packet.TimestampUtc.ToLocalTime().ToString("HH:mm:ss"),
                DeviceRow.FormatValues(packet),
                packet.Quality.ToString()));
        }

        RefreshMetrics();
    }

    private void RefreshMetrics()
    {
        string? previous = selectedMetric;
        Metrics.Clear();
        var latest = SelectedDevice?.History.LastOrDefault();
        if (latest is not null)
        {
            foreach (var field in latest.Values)
            {
                if (TryNumber(field.Value.Value, out _))
                {
                    Metrics.Add(field.Key);
                }
            }
        }

        selectedMetric = previous is not null && Metrics.Contains(previous)
            ? previous
            : Metrics.FirstOrDefault();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedMetric)));
        RefreshTrend();
    }

    private void RefreshTrend()
    {
        var values = new List<double>();
        string unit = "";
        foreach (var packet in SelectedDevice?.History ?? [])
        {
            if (packet.Quality == TelemetryQuality.Ok &&
                selectedMetric is not null &&
                packet.Values.TryGetValue(selectedMetric, out var field) &&
                TryNumber(field.Value, out double number))
            {
                values.Add(number);
                unit = field.Unit;
            }
        }

        var points = new PointCollection();
        TrendRange = SelectedDevice is null
            ? "Select a numeric reading to see its trend."
            : "No numeric history for this selection.";

        if (values.Count > 0)
        {
            double minimum = values.Min();
            double maximum = values.Max();
            // Scale before subtraction so opposite large finite values cannot overflow.
            double scale = Math.Max(Math.Abs(minimum), Math.Abs(maximum));
            double low = scale == 0 ? 0 : minimum / scale;
            double high = scale == 0 ? 0 : maximum / scale;

            for (int index = 0; index < values.Count; index++)
            {
                double x = 10 + index * 480d / Math.Max(1, values.Count - 1);
                double y = minimum == maximum
                    ? 60
                    : 110 - (values[index] / scale - low) / (high - low) * 100;
                points.Add(new Point(x, y));
            }

            TrendRange = string.Create(CultureInfo.InvariantCulture,
                $"{selectedMetric} · {values.Count} readings · {minimum:0.##} to {maximum:0.##} {unit}");
        }

        TrendPoints = points;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TrendPoints)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TrendRange)));
    }

    private static bool TryNumber(object value, out double number)
    {
        number = value switch
        {
            double real => real,
            float real => real,
            decimal real => (double)real,
            int integer => integer,
            long integer => integer,
            _ => double.NaN
        };
        return double.IsFinite(number);
    }

    public int PageIndex
    {
        get => pageIndex;
        set
        {
            int next = value == 3 && !CanAccessControls
                ? 0
                : Math.Clamp(value, 0, 3);

            if (pageIndex == next)
            {
                return;
            }

            pageIndex = next;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PageIndex)));
        }
    }

    public void SetSession(string userName, bool canControl)
    {
        UserName = userName;
        CanAccessControls = canControl;

        if (!canControl && PageIndex == 3)
        {
            PageIndex = 0;
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UserName)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanAccessControls)));
    }
}
