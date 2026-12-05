using System.IO;
using System.Windows;
using Watershield.App.Security;
using Watershield.Core.History;
using Watershield.Core.Security;

namespace Watershield.App;

public partial class App : Application
{
    protected override async void OnStartup(
        StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // Public mode never opens the user database or asks for credentials.
        if (e.Args.Contains("--public", StringComparer.OrdinalIgnoreCase))
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            MainWindow = new Public.PublicRoadWindow(standalone: true);
            MainWindow.Show();
            return;
        }

        string path = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "WATERSHIELD",
            "events.db");

        EventLogger? logger = null;
        AuthService? auth = null;

        try
        {
            var repository = new SqliteEventRepository(path);
            logger = new EventLogger(repository);
            auth = new AuthService(repository, logger);

            if (new LoginWindow(auth).ShowDialog() != true)
                return;

            string username = auth.Current!.Username;

            var window = new MainWindow(
                username,
                (actor, _) =>
                    auth.Can(actor, Permission.Control),
                actor =>
                    auth.Can(actor, Permission.Acknowledge));

            window.ConfigureServices(
                auth, repository, logger);

            MainWindow = window;

            var finished = new TaskCompletionSource(
                TaskCreationOptions
                    .RunContinuationsAsynchronously);

            window.Closed += (_, _) =>
                finished.TrySetResult();

            window.Show();
            await finished.Task;
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                "Could not run WATERSHIELD. "
                + exception.Message);
        }
        finally
        {
            if (auth?.Current is not null)
                auth.Logout();

            if (logger is not null)
            {
                try
                {
                    await logger.DisposeAsync();
                }
                catch (Exception exception)
                {
                    MessageBox.Show(
                        "Logging warning: "
                        + exception.Message);
                }
            }

            Shutdown();
        }
    }
}
