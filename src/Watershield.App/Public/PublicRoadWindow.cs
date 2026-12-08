using Watershield.Core.Operations;
using Watershield.Devices.Operations;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using Watershield.Core.Mapping;
using Watershield.Core.Public;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;
using Watershield.Devices.Muhammad;

namespace Watershield.App.Public;

/// <summary>A read-only public screen with an explicit allowlist of displayed fields.</summary>
public sealed class PublicRoadWindow : Window
{
    private readonly DataGrid roads = new() { AutoGenerateColumns = false, IsReadOnly = true,
        CanUserAddRows = false, CanUserDeleteRows = false, HeadersVisibility = DataGridHeadersVisibility.Column };
    private readonly TextBlock status = new() { Text = "Waiting for road conditions…", Margin = new Thickness(0, 12, 0, 0) };
    private SystemManager? system;
    private bool closing;

    public PublicRoadWindow(bool standalone = false)
    {
        Watershield.App.Presentation.WindowAppearance.Apply(this);
        Title = "WATERSHIELD — Public road conditions";
        Width = 1050; Height = 650; MinWidth = 700; MinHeight = 420; FontSize = 16;
        Background = new SolidColorBrush(Color.FromRgb(243, 246, 250));
        var panel = new DockPanel { Margin = new Thickness(28) };
        var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 20) };
        heading.Children.Add(new TextBlock { Text = "Road conditions", FontSize = 30, FontWeight = FontWeights.SemiBold });
        heading.Children.Add(new TextBlock { Text = "Simulated data — prototype. Conditions update automatically.", Margin = new Thickness(0, 8, 0, 8) });
        heading.Children.Add(new TextBlock { Text = "Clear · Wet · Snow-covered · Ice risk · Conditions unavailable",
            TextWrapping = TextWrapping.Wrap });
        DockPanel.SetDock(heading, Dock.Top); panel.Children.Add(heading);
        DockPanel.SetDock(status, Dock.Bottom); panel.Children.Add(status);
        AddColumn("Road", nameof(PublicRoadStatus.Road), 2);
        AddColumn("Condition", nameof(PublicRoadStatus.Condition), 2);
        roads.Columns.Add(new DataGridTextColumn { Header = "Last serviced", Width = new DataGridLength(2, DataGridLengthUnitType.Star),
            Binding = new Binding(nameof(PublicRoadStatus.LastServiceUtc)) { Converter = new ServiceTimeConverter() } });
        AddColumn("Road warning", nameof(PublicRoadStatus.Warning), 2);
        panel.Children.Add(roads); Content = panel;
        if (standalone) Loaded += async (_, _) => await StartAsync();
        Closing += StopAsync;
    }

    private void AddColumn(string header, string property, int width) => roads.Columns.Add(new DataGridTextColumn
    { Header = header, Binding = new Binding(property), Width = new DataGridLength(width, DataGridLengthUnitType.Star) });

    public void Update(IReadOnlyList<RoadSegment> network, SystemSnapshot snapshot)
    {
        roads.ItemsSource = PublicRoadStatusMapper.Map(network, snapshot);
        status.Text = $"Updated {snapshot.TimestampUtc.ToLocalTime():HH:mm:ss}. Service times are shown only when recorded.";
    }

    private async Task StartAsync()
    {
        try
        {
            string data = Path.Combine(AppContext.BaseDirectory, "data");
            var network = RoadNetwork.Load(Path.Combine(data, "map", "roads.geojson"));
            var devices = OperationalDeviceFactory.Create(Path.Combine(data, "scenarios", "light-snow"), network,
                Path.Combine(data, "config", "fleet.csv")).Devices;
            system = new SystemManager(devices, network.Select(r => r.Id),
                new RiskEngine(RiskOptions.Load(Path.Combine(data, "config", "risk.json"))), TimeSpan.FromSeconds(2),
                uiContext: new DispatcherSynchronizationContext(Dispatcher));
            system.CycleCompleted += snapshot =>
            {
                try { RoadServiceLedger.ApplyPublicTimes(network, Path.Combine(AppStorage.RootDirectory, "public-service-times.json")); }
                catch (Exception error) when (error is IOException or System.Text.Json.JsonException or UnauthorizedAccessException) { /* Conditions still update; missing service evidence stays unavailable. */ }
                Update(network, snapshot);
            };
            system.PollingFailed += _ => Dispatcher.BeginInvoke(() => Unavailable());
            await system.StartAsync();
        }
        catch (Exception)
        {
            // Public errors must not expose internal file paths, device identifiers or account details.
            Unavailable();
            if (system is not null) { await system.DisposeAsync(); system = null; }
        }
    }

    public void Unavailable()
    {
        roads.ItemsSource = null;
        status.Text = "Road conditions are temporarily unavailable. Please try again later.";
    }

    private async void StopAsync(object? sender, CancelEventArgs e)
    {
        if (closing || system is null) return;
        e.Cancel = true; closing = true;
        try { await system.DisposeAsync(); }
        finally { system = null; _ = Dispatcher.BeginInvoke(Close); }
    }

    private sealed class ServiceTimeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            value is DateTimeOffset time ? time.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : "No recorded service";
        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
