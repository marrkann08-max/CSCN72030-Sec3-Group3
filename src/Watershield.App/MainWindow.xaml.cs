using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Watershield.App.Alarms;
using Watershield.Core.Alarms;
using Watershield.Core.Contracts;
using Watershield.Core.Mapping;
using Watershield.App.Mapping;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;
using Watershield.Devices.Muhammad;
using Watershield.App.Controls;
using Watershield.Core.Controls;
using Watershield.App.ViewModels;
using Watershield.Core.Settings;

namespace Watershield.App;

// One device set and dispatcher for telemetry, risk, map and operator commands.
public partial class MainWindow : Window
{
    public DashboardViewModel ViewModel { get; } = new();
    private TimeSpan pollingInterval = TimeSpan.FromSeconds(2);
    private RiskOptions riskOptions = new();
    private RiskEngine? riskEngine;
    private string activeScenario = "light-snow";
    private SystemSettingsService? settingsService;

    private readonly string dataFolder = Path.Combine(AppContext.BaseDirectory, "data");
    private readonly string authenticatedUser;
    private readonly Func<string, string, bool> canControl;
    private readonly Func<string, bool> canAcknowledge;
    private readonly AlarmManager alarmManager;
    private AlarmCentreWindow? alarmCentre;
    private Public.PublicRoadWindow? publicRoads;
    private RoadSegment[]? roads;
    private SystemManager? system;
    private bool closingAfterShutdown, switching;
    private readonly SemaphoreSlim sessionGate = new(1, 1);

    public MainWindow(string user, Func<string, string, bool> canControl,
        Func<string, bool>? canAcknowledge = null)
    {
        authenticatedUser = user;
        this.canControl = canControl;
        this.canAcknowledge = canAcknowledge ?? (_ => false);
        alarmManager = new AlarmManager(this.canAcknowledge);
        InitializeComponent();
        DataContext = ViewModel;
        ViewModel.SetSession(user, canControl(user, ""));
        ControlsTab.SetBinding(VisibilityProperty, new System.Windows.Data.Binding(nameof(DashboardViewModel.CanAccessControls))
        {
            Source = ViewModel,
            Converter = new System.Windows.Controls.BooleanToVisibilityConverter()
        });
        PollingText.Text = $"Polling every {pollingInterval.TotalSeconds:0} s";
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
            roads ??= RoadNetwork.Load(Path.Combine(dataFolder, "map", "roads.geojson"));
            EnsureAlarmCentre();
            string scenarioFolder = Path.Combine(dataFolder, "scenarios", scenario);
            DeviceFactory.ValidateScenario(scenarioFolder, roads[0].Id, roads.Select(road => road.Id));

            // Keep the current polling system and radio selection until every replacement
            // file and header has been opened successfully.
            OperatorPanel.IsEnabled = false;
            publicRoads?.Unavailable();
            crewSnapshot = null;
            crewWindow?.Unavailable("Waiting for current scenario readings");
            if (system is not null) await system.DisposeAsync();
            system = null;

            var risk = new RiskEngine(riskOptions);
            riskEngine = risk;
            var devices = DeviceFactory.Create(scenarioFolder, roads[0].Id, roads.Select(road => road.Id));
            ControlTarget[] targets = OperatorTargetFactory.Create(devices);
            string user = authenticatedUser;
            var controls = new OperatorControls(canControl);
            ConnectCommandLogging(controls);
            OperatorPanel.Configure(controls, user, targets);
            system = new SystemManager(devices, roads.Select(road => road.Id), risk, pollingInterval,
                uiContext: new DispatcherSynchronizationContext(Dispatcher));

            var model = new MapViewModel(roads);
            var map = new LiveMapView(model);
            MapHost.Content = map;
            model.Select(roads[0].Id); // open on the monitored road so there's something to see straight away

            system.CycleCompleted += snapshot =>
            {
                publicRoads?.Update(roads, snapshot);
                ViewModel.SetSession(authenticatedUser, canControl(authenticatedUser, ""));
                ViewModel.ApplySnapshot(snapshot);
                map.Update(snapshot);
                ShowHealth(snapshot);
                OperatorPanel.RefreshTelemetry(snapshot);
                OperatorPanel.IsEnabled = canControl(authenticatedUser, "");
                alarmCentre?.Update(snapshot);
                RefreshCrew(snapshot);
            };
            system.PollingFailed += error => Dispatcher.BeginInvoke(() =>
            {
                publicRoads?.Unavailable();
                crewSnapshot = null;
                crewWindow?.Unavailable("Current readings unavailable");
                ProblemText.Text = "Polling problem: " + error.Message;
                ViewModel.ReportError(ProblemText.Text);
            });

            HealthText.Text = "Starting devices…";
            ProblemText.Text = "";
            activeScenario = scenario;
            ScenarioStatus.Text = ScenarioLabel(scenario);
            SystemStarted?.Invoke(system);
            await system.StartAsync();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException or InvalidOperationException)
        {
            ProblemText.Text = error.Message;
            // Validation failures preserve the existing scenario and its live views.
            // A failure after replacement starts must not leave stale values visible.
            if (system is null)
            {
                publicRoads?.Unavailable();
                crewSnapshot = null;
                crewWindow?.Unavailable("Current readings unavailable");
            }
            ViewModel.ReportError("Could not switch scenario. " + error.Message);
            ScenarioStatus.Text = ScenarioLabel(activeScenario);
            foreach (RadioButton option in ScenarioPicker.Children.OfType<RadioButton>())
                option.IsChecked = string.Equals((string)option.Tag, activeScenario, StringComparison.Ordinal);
        }
        finally
        {
            if (!string.Equals(scenario, activeScenario, StringComparison.Ordinal))
            {
                ScenarioStatus.Text = ScenarioLabel(activeScenario);
                foreach (RadioButton option in ScenarioPicker.Children.OfType<RadioButton>())
                    option.IsChecked = string.Equals((string)option.Tag, activeScenario, StringComparison.Ordinal);
            }
            sessionGate.Release();
            ScenarioPicker.IsEnabled = !closingAfterShutdown;
            switching = false;
        }
    }

    private static string ScenarioLabel(string scenario) => scenario switch
    {
        "light-snow" => "Light snow",
        "heavy-snow" => "Heavy snow",
        "freezing-rain" => "Freezing rain",
        _ => scenario
    };


    public event Action<SystemManager>? SystemStarted;

    public event Action<AlarmChange>? AlarmChanged
    {
        add => alarmManager.Changed += value;
        remove => alarmManager.Changed -= value;
    }

    private void EnsureAlarmCentre()
    {
        if (alarmCentre is not null || roads is null) return;
        alarmCentre = new AlarmCentreWindow(alarmManager, roads, authenticatedUser) { Owner = this };
        alarmCentre.DashboardUpdated += alarms =>
        {
            int active = alarms.Count(alarm => alarm.State != AlarmState.Cleared);
            AlarmCentreButton.Content = active == 0 ? "Alarm Centre" : $"Alarm Centre ({active})";
            ViewModel.ApplyAlarms(alarms.Select(alarm => new AlarmRow(
                alarm.Id, alarm.Severity.ToString(), alarm.Source, alarm.Description,
                alarm.RaisedUtc, alarm.State == AlarmState.Acknowledged,
                alarm.State == AlarmState.Cleared)));
        };
        alarmCentre.Closing += (_, args) =>
        {
            if (!closingAfterShutdown)
            {
                args.Cancel = true;
                alarmCentre.Hide();
            }
        };
        AlarmCentreButton.IsEnabled = true;
    }

    private void OpenAlarmCentre_Click(object sender, RoutedEventArgs e)
    {
        if (alarmCentre is null)
        {
            ProblemText.Text = "The alarm service is not ready.";
            return;
        }
        alarmCentre.Show();
        alarmCentre.Activate();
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
            alarmCentre?.Close();
            publicRoads?.Close();
            crewWindow?.Close();
            // shutdown can finish instantly, and WPF won't allow Close() while this Closing
            // event is still running - so queue the real close for right after it
            _ = Dispatcher.BeginInvoke(Close);
        }
    }

    private void ShowPublicRoads()
    {
        if (publicRoads is null)
        {
            publicRoads = new Public.PublicRoadWindow { Owner = this };
            publicRoads.Closed += (_, _) => publicRoads = null;
        }
        publicRoads.Show();
        publicRoads.Activate();
    }
}
