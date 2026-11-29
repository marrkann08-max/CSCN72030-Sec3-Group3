using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Watershield.Core.Mapping;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;
using Watershield.Devices.Muhammad;

namespace Watershield.App.Mapping;

// standalone window that runs the full polling loop and shows the live map.
// Until Prisha's shell has a map area, MainWindow opens this from a button.
public sealed class LiveMapWindow : Window
{
    private static readonly TimeSpan PollingInterval = TimeSpan.FromSeconds(2);

    private readonly TextBlock status = new() { Margin = new Thickness(16, 6, 16, 10), Foreground = System.Windows.Media.Brushes.DimGray };
    private SystemManager? system;
    private bool closingAfterShutdown;

    public LiveMapWindow(string scenario = "light-snow")
    {
        Title = "WATERSHIELD · Live map";
        Width = 1200;
        Height = 700;
        Loaded += async (_, _) => await StartAsync(scenario);
        Closing += OnClosing;
    }

    private async Task StartAsync(string scenario)
    {
        try
        {
            string data = Path.Combine(AppContext.BaseDirectory, "data");
            RoadSegment[] roads = RoadNetwork.Load(Path.Combine(data, "map", "roads.geojson"));

            // the simulated sensors all sit on the first road for now; the other roads
            // correctly show as Unavailable (grey) until they get their own sensors
            var devices = DeviceFactory.Create(Path.Combine(data, "scenarios", scenario), roads[0].Id, roads.Select(road => road.Id));
            var risk = new RiskEngine(RiskOptions.Load(Path.Combine(data, "config", "risk.json")));
            system = new SystemManager(devices, roads.Select(road => road.Id), risk, PollingInterval,
                uiContext: new DispatcherSynchronizationContext(Dispatcher));

            var map = new LiveMapView(new MapViewModel(roads));
            var layout = new DockPanel();
            DockPanel.SetDock(status, Dock.Bottom);
            layout.Children.Add(status);
            layout.Children.Add(map);
            Content = layout;

            system.CycleCompleted += snapshot =>
            {
                map.Update(snapshot);
                status.Text = $"Scenario: {scenario} · last update {snapshot.TimestampUtc.ToLocalTime():HH:mm:ss} · " +
                              $"{snapshot.Devices.Count} devices · polling every {PollingInterval.TotalSeconds:0} s";
            };
            system.PollingFailed += error => Dispatcher.BeginInvoke(() => status.Text = "Polling problem: " + error.Message);

            await system.StartAsync();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
        {
            Content = new TextBlock { Text = "Could not start the live map: " + error.Message, Margin = new Thickness(20), TextWrapping = TextWrapping.Wrap };
        }
    }

    // stop polling and shut the devices down before the window actually closes
    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (closingAfterShutdown || system is null) return;

        e.Cancel = true;
        closingAfterShutdown = true;
        try
        {
            await system.DisposeAsync();
        }
        finally
        {
            Close();
        }
    }
}
