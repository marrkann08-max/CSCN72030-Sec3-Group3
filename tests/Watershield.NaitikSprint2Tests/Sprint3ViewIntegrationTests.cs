using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Data.Sqlite;
using Watershield.App;
using Watershield.App.Crew;
using Watershield.App.Public;
using Watershield.Core.Crew;
using Watershield.Core.History;
using Watershield.Core.Mapping;
using Watershield.Core.Risk;
using Watershield.Core.Security;
using Watershield.Core.Settings;
using Watershield.Core.Telemetry;

namespace Watershield.NaitikSprint2Tests;

[TestClass]
public sealed class Sprint3ViewIntegrationTests
{
    [TestMethod]
    [DataRow(UserRole.Administrator)]
    [DataRow(UserRole.Operator)]
    [DataRow(UserRole.FieldCrew)]
    public async Task SharedSession_UsesSavedSettingsAndFeedsRoleViews(UserRole role)
    {
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            async Task Run()
            {
                string folder = Path.Combine(Path.GetTempPath(), "watershield-views-" + Guid.NewGuid());
                Directory.CreateDirectory(folder);
                string? previous = Environment.GetEnvironmentVariable(AppStorage.DirectoryEnvironmentVariable);
                MainWindow? window = null;
                EventLogger? logger = null;
                Exception? failure = null;
                try
                {
                    Environment.SetEnvironmentVariable(AppStorage.DirectoryEnvironmentVariable, folder);
                    var repository = new SqliteEventRepository(Path.Combine(folder, "events.db"));
                    repository.Initialize();
                    logger = new EventLogger(repository);
                    var auth = new AuthService(repository, logger);
                    const string password = "View-integration-123!";
                    await auth.BootstrapAsync("admin", password);
                    Assert.IsTrue(await auth.LoginAsync("admin", password));
                    if (role != UserRole.Administrator)
                    {
                        await auth.CreateUserAsync("member", password, role);
                        Assert.IsTrue(await auth.LoginAsync("member", password));
                    }
                    var settings = new SystemSettings(1, new RiskOptions());
                    File.WriteAllText(Path.Combine(folder, "settings.json"), JsonSerializer.Serialize(settings));
                    string actor = auth.Current!.Username;
                    var roads = RoadNetwork.Load(Path.Combine(AppContext.BaseDirectory, "data", "map", "roads.geojson"));
                    if (role == UserRole.FieldCrew)
                        new CrewAssignmentStore(Path.Combine(folder, "crew-assignments.json")).Save(
                            new("admin", UserRole.Administrator),
                            new(actor, "PLOW-04", "vehicle-gps", "R-01", "route", "blade", "salt", [roads[0].Id]),
                            roads.Select(r => r.Id));
                    window = new MainWindow(actor, (user, _) => auth.Can(user, Permission.Control),
                        user => auth.Can(user, Permission.Acknowledge)) { ShowInTaskbar = false, Opacity = 0 };
                    var snapshots = new List<SystemSnapshot>();
                    window.SystemStarted += system => system.CycleCompleted += snapshots.Add;
                    window.ConfigureServices(auth, repository, logger);
                    window.Show();
                    await Until(() => snapshots.Count >= 2);
                    Assert.AreEqual("Polling every 1 s", ((TextBlock)window.FindName("PollingText")).Text);
                    var buttons = ((StackPanel)window.FindName("SessionActions")).Children.OfType<Button>().ToArray();
                    Assert.AreEqual(role == UserRole.Administrator, buttons.Any(b => Equals(b.Content, "Settings")));
                    Assert.AreEqual(role == UserRole.Administrator, buttons.Any(b => Equals(b.Content, "Assign crew")));
                    Assert.AreEqual(role != UserRole.FieldCrew, window.ViewModel.CanAccessControls);
                    buttons.Single(b => Equals(b.Content, "Public view")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    var publicWindow = window.OwnedWindows.OfType<PublicRoadWindow>().Single();
                    publicWindow.Opacity = 0;
                    await Until(() => Private<DataGrid>(publicWindow, "roads").Items.Count == roads.Length);
                    Assert.HasCount(4, Private<DataGrid>(publicWindow, "roads").Columns);
                    Assert.IsTrue(Private<DataGrid>(publicWindow, "roads").IsReadOnly);
                    if (role == UserRole.FieldCrew)
                    {
                        var crew = window.OwnedWindows.OfType<FieldCrewWindow>().Single();
                        crew.Opacity = 0;
                        await Until(() => Private<FieldCrewStatus?>(crew, "latest")?.Roads.Count > 0);
                        Assert.AreEqual("PLOW-04", Private<FieldCrewStatus>(crew, "latest").Vehicle);
                        Assert.IsFalse(buttons.Any(b => Equals(b.Content, "Settings") || Equals(b.Content, "Assign crew")));
                        // Removing this account's assignment clears the existing route on the next shared poll.
                        new CrewAssignmentStore(Path.Combine(folder, "crew-assignments.json")).Remove(new("admin", UserRole.Administrator), actor);
                        await Until(() => Private<TextBlock>(crew, "heading").Text == "No active assignment");
                        Assert.IsNull(Private<FieldCrewStatus?>(crew, "latest"));
                    }
                    var closed = new TaskCompletionSource();
                    window.Closed += (_, _) => closed.TrySetResult();
                    window.Close();
                    await closed.Task.WaitAsync(TimeSpan.FromSeconds(10));
                    Assert.IsFalse(publicWindow.IsVisible);
                }
                catch (Exception error) { failure = error; }
                finally
                {
                    if (window?.IsVisible == true) window.Close();
                    if (logger is not null) await logger.DisposeAsync();
                    Environment.SetEnvironmentVariable(AppStorage.DirectoryEnvironmentVariable, previous);
                    SqliteConnection.ClearAllPools();
                    Directory.Delete(folder, true);
                    if (failure is null) completed.TrySetResult(); else completed.TrySetException(failure);
                    Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                }
            }
            _ = Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() => _ = Run()));
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(35));
    }

    private static T Private<T>(object instance, string name) =>
        (T)instance.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(instance)!;

    private static async Task Until(Func<bool> condition)
    {
        for (int i = 0; i < 100; i++)
        {
            if (condition()) return;
            await Task.Delay(100);
        }
        Assert.Fail("The integrated role view did not receive its expected state.");
    }
}
