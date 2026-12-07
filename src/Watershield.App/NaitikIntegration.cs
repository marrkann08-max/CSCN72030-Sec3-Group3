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
        logBindings = new EventLogBindings(logger);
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

        if (auth.Can(authenticatedUser, Permission.History))
            AddButton("History", () => new HistoryWindow(new HistoryService(repository, auth)) { Owner = this }.Show());
        if (auth.Can(authenticatedUser, Permission.ManageUsers))
            AddButton("Manage users", () => new AccountWindow(auth) { Owner = this }.ShowDialog());
        if (auth.Can(authenticatedUser, Permission.ManageSettings))
        {
            string settingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WATERSHIELD", "settings.json");
            settingsService = new SystemSettingsService(settingsPath,
                actor => auth.Can(actor, Permission.ManageSettings),
                (actor, name, oldValue, newValue) => logger.Log("SystemSettings", "Audit", "Info", actor,
                    $"Changed {name}: {oldValue} -> {newValue}", new { oldValue, newValue }));
            SystemSettings saved = settingsService.Load(RiskOptions.Load(Path.Combine(dataFolder, "config", "risk.json")));
            pollingInterval = TimeSpan.FromSeconds(saved.PollingIntervalSeconds);
            riskOptions = saved.Risk;
            PollingText.Text = $"Polling every {pollingInterval.TotalSeconds:0} s";
            AddButton("Settings", () => new SettingsWindow(settingsService, authenticatedUser, ApplySettings) { Owner = this }.ShowDialog());
        }
        AddButton("Sign out", () => { auth.Logout(); Close(); });
    }

    private void ConnectCommandLogging(OperatorControls controls) => logBindings?.Attach(controls);

    private void ApplySettings(SystemSettings settings)
    {
        pollingInterval = TimeSpan.FromSeconds(settings.PollingIntervalSeconds);
        riskOptions = settings.Risk;
        system?.UpdatePollingInterval(pollingInterval);
        riskEngine?.UpdateOptions(riskOptions);
        PollingText.Text = $"Polling every {pollingInterval.TotalSeconds:0} s";
    }
}
