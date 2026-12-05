using System.Windows;
using System.Windows.Controls;
using Watershield.App.Security;
using Watershield.Core.Controls;
using Watershield.Core.History;
using Watershield.Core.Security;

namespace Watershield.App;

public partial class MainWindow
{
    private EventLogBindings? logBindings;

    public void ConfigureServices(AuthService auth, IEventRepository repository, EventLogger logger)
    {
        ConfigureCrew(auth);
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
        AddButton("Sign out", () => { auth.Logout(); Close(); });
    }

    private void ConnectCommandLogging(OperatorControls controls) => logBindings?.Attach(controls);
}
