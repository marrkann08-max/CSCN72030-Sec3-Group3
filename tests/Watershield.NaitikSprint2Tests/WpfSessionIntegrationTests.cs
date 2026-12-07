using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Data.Sqlite;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.App;
using Watershield.App.Controls;
using Watershield.Core.Alarms;
using Watershield.Core.Contracts;
using Watershield.Core.Controls;
using Watershield.Core.History;
using Watershield.Core.Security;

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
                try
                {
                    string database = Path.Combine(folder, "events.db");
                    var repository = new SqliteEventRepository(database);
                    repository.Initialize();
                    logger = new EventLogger(repository);
                    var auth = new AuthService(repository, logger);
                    await auth.BootstrapAsync("admin", "Integration-password-123!");
                    Assert.IsTrue(await auth.LoginAsync("admin", "Integration-password-123!"));
                    window = new MainWindow("admin", (actor, _) => auth.Can(actor, Permission.Control),
                        actor => auth.Can(actor, Permission.Acknowledge)) { ShowInTaskbar = false, Opacity = 0 };
                    window.ConfigureServices(auth, repository, logger);
                    window.Show();
                    var panel = (OperatorControlsPanel)window.FindName("OperatorPanel");
                    await Until(() => panel.IsEnabled);
                    var selector = (ListBox)panel.FindName("DeviceSelector");
                    var blade = ((IEnumerable<ControlTarget>)selector.ItemsSource).Single(t => t.Device.DeviceId == "blade");
                    var controls = Private<OperatorControls>(panel, "controls");
                    Assert.AreEqual(CommandOutcome.Success, controls.Submit(new(blade.Device, "SetBlade", "DOWN", "Lower blade"), "admin", _ => true).Result!.Outcome);
                    await Until(() => ((TextBlock)panel.FindName("LiveTelemetry")).Text.Contains("blade_state: DOWN"));
                    var picker = (StackPanel)window.FindName("ScenarioPicker");
                    picker.Children.OfType<RadioButton>().Single(b => (string)b.Tag == "heavy-snow").IsChecked = true;
                    var alarms = Private<AlarmManager>(window, "alarmManager");
                    await Until(() => alarms.GetAll().Any(a => a.Kind == AlarmKind.RoadRisk && a.Severity == AlarmSeverity.Critical && a.State != AlarmState.Cleared));
                    var alarm = alarms.GetAll().Single(a => a.Kind == AlarmKind.RoadRisk && a.State != AlarmState.Cleared);
                    Assert.IsTrue(alarms.Acknowledge(alarm.Id, "admin"));
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    await logger.FlushAsync(timeout.Token);
                    var all = new HistoryFilter(DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
                    var persisted = new SqliteEventRepository(database);
                    persisted.Initialize();
                    var records = persisted.Query(all, 0, 1000);
                    foreach (string category in new[] { "Telemetry", "Risk", "Command", "Alarm", "Audit" })
                        Assert.IsTrue(records.Any(e => e.Type == category), $"Missing {category} records");
                    Assert.IsTrue(records.Any(e => e.Type == "Alarm" && e.Message == "Acknowledged" && e.User == "admin"));
                    Assert.HasCount(1, ((StackPanel)window.FindName("SessionActions")).Children.OfType<Button>().Where(b => b.Name == "AlarmCentreButton"));
                    auth.Logout();
                    var newBlade = ((IEnumerable<ControlTarget>)selector.ItemsSource).Single(t => t.Device.DeviceId == "blade");
                    controls = Private<OperatorControls>(panel, "controls");
                    Assert.AreEqual(CommandOutcome.Rejected, controls.Submit(new(newBlade.Device, "SetBlade", "UP", "Raise blade"), "admin", _ => true).Result!.Outcome);
                    Assert.ThrowsExactly<UnauthorizedAccessException>(() => alarms.Acknowledge(alarm.Id, "admin"));
                    var closed = new TaskCompletionSource();
                    window.Closed += (_, _) => closed.TrySetResult();
                    window.Close();
                    await closed.Task.WaitAsync(TimeSpan.FromSeconds(10));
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
