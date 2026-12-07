using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.App;
using Watershield.App.Alarms;
using Watershield.App.Controls;
using Watershield.App.Mapping;
using Watershield.Core.Alarms;
using Watershield.Core.Contracts;
using Watershield.Core.Controls;
using Watershield.Core.History;
using Watershield.Core.Mapping;
using Watershield.Core.Security;
using Watershield.Core.Telemetry;

namespace Watershield.NaitikSprint2Tests;

[TestClass]
public sealed class WpfSessionIntegrationTests
{
    [TestMethod]
    public async Task AuthenticatedWindow_PollsCommandsAcknowledgesAndPersistsEvents()
    {
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            async Task Run()
            {
                string folder = Path.Combine(Path.GetTempPath(), "watershield-session-" + Guid.NewGuid());
                Directory.CreateDirectory(folder);
                MainWindow? window = null;
                EventLogger? logger = null;
                string? previousStorage = Environment.GetEnvironmentVariable(AppStorage.DirectoryEnvironmentVariable);
                try
                {
                    Environment.SetEnvironmentVariable(AppStorage.DirectoryEnvironmentVariable, folder);
                    string database = Path.Combine(folder, "events.db");
                    var repository = new SqliteEventRepository(database);
                    repository.Initialize();
                    logger = new EventLogger(repository);
                    var auth = new AuthService(repository, logger);
                    await auth.BootstrapAsync("admin", "Integration-password-123!");
                    Assert.IsTrue(await auth.LoginAsync("admin", "Integration-password-123!"));
                    window = new MainWindow("admin", (actor, _) => auth.Can(actor, Permission.Control),
                        actor => auth.Can(actor, Permission.Acknowledge)) { ShowInTaskbar = false, Opacity = 0 };
                    var sessions = new List<List<SystemSnapshot>>();
                    window.SystemStarted += manager =>
                    {
                        var snapshots = new List<SystemSnapshot>();
                        sessions.Add(snapshots);
                        manager.CycleCompleted += snapshots.Add;
                    };
                    window.ConfigureServices(auth, repository, logger);
                    window.Show();
                    var panel = (OperatorControlsPanel)window.FindName("OperatorPanel");
                    await Until(() => panel.IsEnabled);
                    var selector = (ListBox)panel.FindName("DeviceSelector");
                    var blade = ((IEnumerable<ControlTarget>)selector.ItemsSource).Single(t => t.Device.DeviceId == "blade");
                    CheckCurrentScenario(window, sessions[0][^1], "Light snow");
                    var controls = Private<OperatorControls>(panel, "controls");
                    Assert.AreEqual(CommandOutcome.Success, controls.Submit(new(blade.Device, "SetBlade", "DOWN", "Lower blade"), "admin", _ => true).Result!.Outcome);
                    await Until(() => ((TextBlock)panel.FindName("LiveTelemetry")).Text.Contains("blade_state: DOWN"));
                    Assert.AreEqual("DOWN", BladeFeedback(sessions[0][^1]));
                    Assert.IsTrue(controls.Submit(new(blade.Device, "SetBlade", "UP", "Raise blade"), "admin", _ => false).Cancelled);
                    Assert.AreEqual(CommandOutcome.Rejected, controls.Submit(new(blade.Device, "SetBlade", "SIDEWAYS", "Bad position"), "admin", _ => true).Result!.Outcome);

                    using (var blocker = new SqliteConnection($"Data Source={database};Pooling=False"))
                    {
                        blocker.Open();
                        using (var writeLock = blocker.BeginTransaction())
                        {
                            var before = sessions[0].Count;
                            var warning = (TextBlock)window.FindName("LoggingStatus");
                            await Until(() => warning.Text.Contains("Database unavailable", StringComparison.Ordinal));
                            await Until(() => sessions[0].Count > before);
                            Assert.AreEqual("DOWN", BladeFeedback(sessions[0][^1]));
                        }
                    }
                    await Until(() => ((TextBlock)window.FindName("LoggingStatus")).Text == "Database connection restored.");

                    var picker = (StackPanel)window.FindName("ScenarioPicker");
                    var lightCycles = sessions[0].Count;
                    picker.Children.OfType<RadioButton>().Single(b => (string)b.Tag == "heavy-snow").IsChecked = true;
                    var alarms = Private<AlarmManager>(window, "alarmManager");
                    await Until(() => sessions.Count == 2 && sessions[1].Count > 0
                        && alarms.GetAll().Any(a => a.Kind == AlarmKind.RoadRisk && a.Severity == AlarmSeverity.Critical && a.State == AlarmState.ActiveUnacknowledged));
                    CheckCurrentScenario(window, sessions[1][^1], "Heavy snow");
                    Assert.AreEqual(DeviceStatus.Offline, blade.Device.Status);
                    var heavyBlade = ((IEnumerable<ControlTarget>)selector.ItemsSource).Single(t => t.Device.DeviceId == "blade");
                    Assert.AreNotSame(blade.Device, heavyBlade.Device);

                    var alarm = alarms.GetAll().First(a => a.Kind == AlarmKind.RoadRisk && a.State != AlarmState.Cleared);
                    var centre = Private<AlarmCentreWindow>(window, "alarmCentre");
                    var alarmGrid = Private<DataGrid>(centre, "list");
                    alarmGrid.SelectedItem = alarmGrid.Items.OfType<Alarm>().Single(a => a.Id == alarm.Id);
                    var acknowledge = ((DockPanel)centre.Content).Children.OfType<StackPanel>().Single()
                        .Children.OfType<Button>().Single();
                    acknowledge.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    var acknowledged = (Alarm)alarmGrid.SelectedItem;
                    Assert.AreEqual(alarm.Id, acknowledged.Id);
                    Assert.AreEqual(AlarmState.Acknowledged, acknowledged.State);
                    Assert.AreEqual("admin", acknowledged.AcknowledgedBy);
                    Assert.IsTrue(window.ViewModel.Alarms.Single(a => a.Id == alarm.Id).IsAcknowledged);

                    var heavyCycles = sessions[1].Count;
                    picker.Children.OfType<RadioButton>().Single(b => (string)b.Tag == "freezing-rain").IsChecked = true;
                    await Until(() => sessions.Count == 3 && sessions[2].Count >= 2);
                    CheckCurrentScenario(window, sessions[2][^1], "Freezing rain");
                    Assert.AreEqual(DeviceStatus.Offline, heavyBlade.Device.Status);
                    Assert.HasCount(lightCycles, sessions[0]);
                    Assert.HasCount(heavyCycles, sessions[1]);
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    await logger.FlushAsync(timeout.Token);
                    var all = new HistoryFilter(DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
                    var persisted = new SqliteEventRepository(database);
                    persisted.Initialize();
                    var records = persisted.Query(all, 0, 1000);
                    foreach (string category in new[] { "Telemetry", "Risk", "Command", "Alarm", "Audit" })
                        Assert.IsTrue(records.Any(e => e.Type == category), $"Missing {category} records");
                    Assert.IsTrue(records.Any(e => e.Type == "Telemetry" && e.Source == "blade"
                        && e.TimestampUtc == sessions[0][0].TimestampUtc));
                    var sampledRisk = sessions[1][0].Risks.Values.First();
                    Assert.IsTrue(records.Any(e => e.Type == "Risk" && e.Source == sampledRisk.SegmentId
                        && e.TimestampUtc == sampledRisk.TimestampUtc));
                    Assert.IsTrue(records.Any(e => e.Type == "Command" && e.Source == "blade" && e.User == "admin"));
                    Assert.IsTrue(records.Any(e => e.Type == "Alarm" && e.Message == "Acknowledged" && e.User == "admin"));
                    Assert.HasCount(1, ((StackPanel)window.FindName("SessionActions")).Children.OfType<Button>().Where(b => b.Name == "AlarmCentreButton"));
                    auth.Logout();
                    var newBlade = ((IEnumerable<ControlTarget>)selector.ItemsSource).Single(t => t.Device.DeviceId == "blade");
                    controls = Private<OperatorControls>(panel, "controls");
                    Assert.AreEqual(CommandOutcome.Rejected, controls.Submit(new(newBlade.Device, "SetBlade", "UP", "Raise blade"), "admin", _ => true).Result!.Outcome);
                    Assert.ThrowsExactly<UnauthorizedAccessException>(() => alarms.Acknowledge(alarm.Id, "admin"));
                    var closed = new TaskCompletionSource();
                    var freezeCycles = sessions[2].Count;
                    window.Closed += (_, _) => closed.TrySetResult();
                    window.Close();
                    await closed.Task.WaitAsync(TimeSpan.FromSeconds(10));
                    Assert.HasCount(freezeCycles, sessions[2]);
                    Assert.AreEqual(DeviceStatus.Offline, newBlade.Device.Status);
                    await logger.DisposeAsync();
                    logger = null;
                    completed.TrySetResult();
                }
                catch (Exception error) { completed.TrySetException(error); }
                finally
                {
                    if (window?.IsVisible == true) window.Close();
                    if (logger is not null) await logger.DisposeAsync();
                    Environment.SetEnvironmentVariable(AppStorage.DirectoryEnvironmentVariable, previousStorage);
                    SqliteConnection.ClearAllPools();
                    Directory.Delete(folder, true);
                    Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                }
            }
            _ = Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() => _ = Run()));
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(45));
    }

    private static T Private<T>(object instance, string name) =>
        (T)instance.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(instance)!;

    private static string? BladeFeedback(SystemSnapshot snapshot) =>
        snapshot.Devices.Single(row => row.DeviceId == "blade").LatestPacket?.Values["blade_state"].Value.ToString();

    private static void CheckCurrentScenario(MainWindow window, SystemSnapshot snapshot, string label)
    {
        Assert.AreEqual(label, ((TextBlock)window.FindName("ScenarioStatus")).Text);
        Assert.HasCount(171, snapshot.Devices);
        Assert.IsTrue(snapshot.Devices.All(device => device.Status == DeviceStatus.Online && device.Quality == TelemetryQuality.Ok));
        CollectionAssert.AreEquivalent(snapshot.Devices.Select(d => d.DeviceId).ToArray(),
            window.ViewModel.Devices.Select(d => d.Id).ToArray());
        var map = (LiveMapView)((ContentControl)window.FindName("MapHost")).Content;
        Assert.AreSame(snapshot, Private<MapViewModel>(map, "model").Snapshot);
    }

    private static async Task Until(Func<bool> condition)
    {
        for (int i = 0; i < 100; i++)
        {
            if (condition()) return;
            await Task.Delay(100);
        }
        Assert.Fail("The shared window did not reach its expected live state.");
    }
}
