using Watershield.Core.Operations;
using Watershield.Core.Recommendations;
using Watershield.Core.History;
using Watershield.Devices.Operations;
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
    private FleetSimulation? fleet;
    private RoadServiceLedger? serviceLedger;
    private EventLogger? eventLogger;
    private Func<string, bool> mayDecide = _ => false;
    private SystemSnapshot? latestSnapshot;
    private ResponseTracker responses = new();
    private string? configurationWarning;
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
            var replacement = OperationalDeviceFactory.Create(scenarioFolder, roads, Path.Combine(dataFolder, "config", "fleet.csv"));

            // Keep the current polling system and radio selection until every replacement
            // file and header has been opened successfully.
            OperatorPanel.IsEnabled = false;
            publicRoads?.Unavailable();
            crewSnapshot = null;
            crewWindow?.Unavailable("Waiting for current scenario readings");
            if (system is not null) { logBindings?.Detach(system); await system.DisposeAsync(); }
            system = null;

            var risk = new RiskEngine(riskOptions);
            riskEngine = risk;
            var devices = replacement.Devices;
            fleet = replacement.Fleet;
            fleet.Serviced += service =>
            {
                try { serviceLedger?.Record(service); }
                catch (IOException error) { ProblemText.Text = "Service export warning: " + error.Message; }
            };
            responses = new ResponseTracker { ExpectedInterval = pollingInterval, EvaluationPeriod = TimeSpan.FromSeconds(settingsService?.Load().ResponseWindowSeconds ?? 120) };
            latestSnapshot = null;
            ControlTarget[] targets = OperatorTargetFactory.Create(devices).Where(t => canControl(authenticatedUser, t.Device.DeviceId)).ToArray();
            string user = authenticatedUser;
            var controls = new OperatorControls(canControl);
            ConnectCommandLogging(controls);
            OperatorPanel.Configure(controls, user, targets);
            controls.Completed += (request, actor, feedback) =>
            {
                if (feedback.Result?.Outcome != CommandOutcome.Success || fleet is null) return;
                var kind = request.Action == "AssignRoute" ? "route" : "dispatch";
                var vehicle = fleet.Vehicles.FirstOrDefault(v => FleetSimulation.ControllerId(kind, v.VehicleId) == request.Device.DeviceId);
                if (vehicle is null || request.Action is not ("Dispatch" or "AssignRoute")) return;
                if (crewAuth?.Current is { Role: Watershield.Core.Security.UserRole.Dispatcher or Watershield.Core.Security.UserRole.Administrator } session)
                {
                    try
                    {
                        int changed = crewAssignments?.UpdateVehicleRoute(session, vehicle.VehicleId, vehicle.RouteId,
                            fleet.RouteSegments(vehicle.RouteId), roads.Select(r => r.Id)) ?? 0;
                        if (changed > 0) eventLogger?.Log(vehicle.VehicleId, "Audit", "Info", actor, "Crew route synchronized with vehicle assignment", new { vehicle.RouteId, Changed = changed });
                    }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
                    { ProblemText.Text = "Vehicle command succeeded, but crew assignment could not be updated: " + error.Message; }
                }
                if (request.Action == "Dispatch" && latestSnapshot?.Risks.GetValueOrDefault(vehicle.Destination)?.Score is int before)
                    responses.Mark(vehicle.Destination, DateTimeOffset.UtcNow, before, "Dispatch " + vehicle.VehicleId, actor);
            };
            // Observer only: SubmitCore has already authorized, confirmed and executed this command.
            // This listener appends history markers and never executes commands or edits crew assignments.
            controls.Completed += (request, actor, feedback) =>
            {
                if (feedback.Result?.Outcome != CommandOutcome.Success || latestSnapshot is null || fleet is null) return;
                string? segment = null;
                if (request.Action is "SetMessage" or "Deactivate")
                    segment = roads.FirstOrDefault(r => FleetSimulation.SignId(r.Id, roads[0].Id) == request.Device.DeviceId)?.Id;
                else if (request.Action is "SetBlade" or "SetSaltRate" or "Recall")
                {
                    string kind = request.Action == "SetBlade" ? "blade" : request.Action == "SetSaltRate" ? "salt" : "dispatch";
                    segment = fleet.Vehicles.FirstOrDefault(v => FleetSimulation.ControllerId(kind, v.VehicleId) == request.Device.DeviceId)?.Destination;
                }
                if (!string.IsNullOrEmpty(segment) && latestSnapshot.Risks.GetValueOrDefault(segment)?.Score is int before)
                    responses.Mark(segment, DateTimeOffset.UtcNow, before, request.Effect, actor);
            };
            var decisions = new DecisionWorkflow(mayDecide, controls, decision => eventLogger?.Log(decision.SegmentId, "Decision", "Info",
                decision.User, decision.Override ? "Recommendation overridden" : "Recommendation approved", decision, decision.TimestampUtc) == true,
                currentSnapshot: () => latestSnapshot);
            alarmCentre!.ConfigureDecisions((alarm, overriding, reason, warningOnly) =>
            {
                if (latestSnapshot is null) return new(false, "Wait for current readings.", []);
                var recommendation = new RecommendationService().Recommend(alarm, latestSnapshot, roads);
                var plan = DecisionWorkflow.Plan(recommendation, alarm.Source, devices.OfType<IActuator>().ToArray(), roads[0].Id, warningOnly);
                var outcome = decisions.Execute(alarm, latestSnapshot, authenticatedUser, overriding, reason, plan,
                    prompt => MessageBox.Show(alarmCentre, prompt, "Confirm response plan", MessageBoxButton.YesNo,
                        MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes);
                eventLogger?.Log(alarm.Source, "DecisionResult", outcome.Completed ? "Info" : "Warning", authenticatedUser, outcome.Message, outcome);
                return outcome;
            }, () => mayDecide(authenticatedUser));
            system = new SystemManager(devices, roads.Select(road => road.Id), risk, pollingInterval,
                uiContext: new DispatcherSynchronizationContext(Dispatcher));

            var model = new MapViewModel(roads, responses);
            var map = new LiveMapView(model);
            MapHost.Content = map;
            model.Select(roads[0].Id); // open on the monitored road so there's something to see straight away

            system.CycleCompleted += snapshot =>
            {
                latestSnapshot = snapshot;
                serviceLedger?.Apply(roads);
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
            if (system is null) MapHost.Content = new TextBlock { Text = "Map unavailable. Check scenario, fleet, map and configuration files. " + error.Message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(24) };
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
                if (system is not null) { logBindings?.Detach(system); await system.DisposeAsync(); }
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
