using System.IO;
using System.Windows;
using System.Windows.Controls;
using Watershield.App.Security;
using Watershield.Core.Controls;
using Watershield.Core.History;
using Watershield.Core.Security;
using Watershield.Core.Risk;
using Watershield.Core.Settings;

namespace Watershield.App;

public partial class MainWindow
{
    private EventLogBindings? logBindings;

    public void ConfigureServices(AuthService auth, IEventRepository repository, EventLogger logger)
    {
        eventLogger = logger;
        mayDecide = actor => auth.Can(actor, Permission.ApproveRecommendation);
        serviceLedger = new Watershield.Core.Operations.RoadServiceLedger(repository, logger, Path.Combine(AppStorage.RootDirectory, "public-service-times.json"));
        ConfigureCrew(auth);
        logBindings = new EventLogBindings(logger, TimeSpan.FromSeconds(10));
        SystemStarted += logBindings.Attach;
        AlarmChanged += logBindings.LogAlarm;
        void ReportStatus(string message)
        {
            if (!Dispatcher.HasShutdownStarted)
                _ = Dispatcher.BeginInvoke(() => LoggingStatus.Text = message);
        }
        logger.StatusChanged += ReportStatus;
        ReportStatus(logger.Status);
        Closed += (_, _) =>
        {
            SystemStarted -= logBindings.Attach;
            AlarmChanged -= logBindings.LogAlarm;
            logger.StatusChanged -= ReportStatus;
            logBindings.Dispose();
        };

        void AddButton(string text, Action action)
        {
            var button = new Button { Content = text, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(8, 0, 0, 0) };
            button.Click += (_, _) => action();
            SessionActions.Children.Add(button);
        }

        AddButton("Public view", ShowPublicRoads);
        if (auth.Current?.Role == UserRole.FieldCrew)
            AddButton("My route", ShowCrewRoute);
        if (auth.Can(authenticatedUser, Permission.History))
            AddButton("History", () => new HistoryWindow(new HistoryService(repository, auth)) { Owner = this }.Show());
        if (auth.Can(authenticatedUser, Permission.ManageUsers))
        {
            AddButton("Manage users", () => new AccountWindow(auth) { Owner = this }.ShowDialog());
            AddButton("Assign crew", () => ManageCrew(auth, repository, logger));
        }

        // All signed-in roles use the same persisted operating settings.
        // Only Administrators receive the settings editor or save permission.
        string settingsPath = Path.Combine(AppStorage.RootDirectory, "settings.json");
        settingsService = new SystemSettingsService(settingsPath,
            actor => auth.Can(actor, Permission.ManageSettings),
            (actor, name, oldValue, newValue) => logger.Log("SystemSettings", "Audit", "Info", actor,
                $"Changed {name}: {oldValue} -> {newValue}", new { oldValue, newValue }));
        SystemSettings saved = settingsService.Load(RiskOptions.Load(Path.Combine(dataFolder, "config", "risk.json")));
        ApplySettings(saved);
        if (settingsService.LoadWarning is string warning)
        {
            configurationWarning = warning;
            ProblemText.Text = warning;
            logger.Log("SystemSettings", "Audit", "Warning", authenticatedUser, warning);
        }
        if (auth.Can(authenticatedUser, Permission.ManageSettings))
        {
            AddButton("Settings", () => new SettingsWindow(settingsService, authenticatedUser, ApplySettings) { Owner = this }.ShowDialog());
        }
        AddButton("Sign out", () => { auth.Logout(); Close(); });
    }

    private void ConnectCommandLogging(OperatorControls controls) => logBindings?.Attach(controls);

    private void ApplySettings(SystemSettings settings)
    {
        pollingInterval = TimeSpan.FromSeconds(settings.PollingIntervalSeconds);
        riskOptions = settings.Risk;
        responses.ExpectedInterval = pollingInterval;
        configurationWarning = settingsService?.LoadWarning;
        responses.EvaluationPeriod = TimeSpan.FromSeconds(settings.ResponseWindowSeconds);
        system?.UpdatePollingInterval(pollingInterval);
        riskEngine?.UpdateOptions(riskOptions);
        PollingText.Text = $"Polling every {pollingInterval.TotalSeconds:0} s";
    }
}
