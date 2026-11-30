using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Watershield.Core.Contracts;
using Watershield.Core.Telemetry;

namespace Watershield.App.ViewModels;

public sealed record ReadingRow(string Time, string Values, string Quality);

public sealed class DashboardViewModel : INotifyPropertyChanged
{
    private int pageIndex;
    private DeviceRow? selectedDevice;
    private string? selectedMetric;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string UserName { get; private set; } = "Preview viewer";
    public bool CanAccessControls { get; private set; }

    public ObservableCollection<DeviceRow> Devices { get; } = [];
    public ObservableCollection<ReadingRow> History { get; } = [];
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
