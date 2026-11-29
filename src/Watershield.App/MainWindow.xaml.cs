using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Watershield.Core.Contracts;
using Watershield.Core.Mapping;
using Watershield.App.Mapping;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;
using Watershield.Devices.Muhammad;
using Watershield.App.Controls;
using Watershield.Core.Controls;

namespace Watershield.App;

// One device set and dispatcher for telemetry, risk, map and operator commands.
public partial class MainWindow : Window
{
    private static readonly TimeSpan PollingInterval = TimeSpan.FromSeconds(2);

    private readonly string dataFolder = Path.Combine(AppContext.BaseDirectory, "data");
    private RoadSegment[]? roads;
    private SystemManager? system;
    private bool closingAfterShutdown, switching;
    private readonly SemaphoreSlim sessionGate = new(1, 1);

    public MainWindow()
    {
        InitializeComponent();
        PollingText.Text = $"Polling every {PollingInterval.TotalSeconds:0} s";
        Loaded += async (_, _) => await StartScenarioAsync("light-snow");
        Closing += OnClosing;
        foreach (RadioButton option in ScenarioPicker.Children.OfType<RadioButton>())
            option.Checked += async (_, _) => { if (IsLoaded) await StartScenarioAsync((string)option.Tag); };
    }

    private async Task StartScenarioAsync(string scenario)
    {
        if (switching || closingAfterShutdown) return;
        switching = true;
        ScenarioPicker.IsEnabled = false;
        await sessionGate.WaitAsync();
        try
        {
            OperatorPanel.IsEnabled = false;
            // stop the old scenario's devices before starting the new set
            if (system is not null)
            {
                await system.DisposeAsync();
                system = null;
            }

            roads ??= RoadNetwork.Load(Path.Combine(dataFolder, "map", "roads.geojson"));
            var risk = new RiskEngine(RiskOptions.Load(Path.Combine(dataFolder, "config", "risk.json")));

            // the simulated sensors all sit on the first road for now; the other roads
            // correctly show as Unavailable until they get their own sensors
            var devices = DeviceFactory.Create(Path.Combine(dataFolder, "scenarios", scenario), roads[0].Id, roads.Select(road => road.Id));
            ControlTarget[] targets = OperatorTargetFactory.Create(devices);
            string user = Environment.UserName;
            var controls = new OperatorControls((currentUser, deviceId) =>
                currentUser == user && targets.Any(target => target.Device.DeviceId == deviceId));
            OperatorPanel.Configure(controls, user, targets);
            system = new SystemManager(devices, roads.Select(road => road.Id), risk, PollingInterval,
                uiContext: new DispatcherSynchronizationContext(Dispatcher));

            var model = new MapViewModel(roads);
            var map = new LiveMapView(model);
            MapHost.Content = map;
            model.Select(roads[0].Id); // open on the monitored road so there's something to see straight away

            system.CycleCompleted += snapshot =>
            {
                map.Update(snapshot);
                ShowHealth(snapshot);
                OperatorPanel.RefreshTelemetry(snapshot);
                OperatorPanel.IsEnabled = true;
            };
            system.PollingFailed += error => Dispatcher.BeginInvoke(() => ProblemText.Text = "Polling problem: " + error.Message);

            HealthText.Text = "Starting devices…";
            ProblemText.Text = "";
            await system.StartAsync();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
        {
            MapHost.Content = new TextBlock
            {
                Text = "Map unavailable\n\n" + error.Message,
                Margin = new Thickness(40),
                FontSize = 16,
                TextWrapping = TextWrapping.Wrap,
            };
            HealthText.Text = "Not running";
            ProblemText.Text = error.Message;
        }
        finally
        {
            sessionGate.Release();
            ScenarioPicker.IsEnabled = !closingAfterShutdown;
            switching = false;
        }
    }

    private void ShowHealth(SystemSnapshot snapshot)
    {
        int ok = snapshot.Devices.Count(device => device.Quality == TelemetryQuality.Ok);
        int total = snapshot.Devices.Count;
        HealthText.Text = ok == total ? $"All {total} devices reporting" : $"{ok} of {total} devices reporting";
        HealthDot.Fill = ok == total ? RiskColours.Normal : ok == 0 ? RiskColours.Critical : RiskColours.Elevated;

        string[] problems = snapshot.Devices.Where(device => device.Quality != TelemetryQuality.Ok)
            .Select(device => $"{device.Name}: {device.Quality}{(device.Error is null ? "" : " (" + device.Error + ")")}")
            .ToArray();
        ProblemText.Text = string.Join(" · ", problems);
        LastUpdate.Text = snapshot.TimestampUtc.ToLocalTime().ToString("HH:mm:ss");
    }

    // stop polling and shut the devices down before the window actually closes
    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (closingAfterShutdown) return;

        e.Cancel = true;
        closingAfterShutdown = true;
        ScenarioPicker.IsEnabled = false;
        OperatorPanel.IsEnabled = false;
        try
        {
            await sessionGate.WaitAsync();
            try
            {
                if (system is not null) await system.DisposeAsync();
                system = null;
            }
            finally { sessionGate.Release(); }
        }
        finally
        {
            // shutdown can finish instantly, and WPF won't allow Close() while this Closing
            // event is still running - so queue the real close for right after it
            _ = Dispatcher.BeginInvoke(Close);
        }
    }
}
