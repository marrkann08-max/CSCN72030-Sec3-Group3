using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.App;
using Watershield.Core.Security;

namespace Watershield.NaitikSprint2Tests;

[TestClass]
public sealed class WpfPermissionTests
{
    [TestMethod]
    [DataRow(UserRole.FieldCrew, false)]
    [DataRow(UserRole.Operator, true)]
    [DataRow(UserRole.Dispatcher, true)]
    [DataRow(UserRole.Administrator, true)]
    public async Task ControlsNavigationFollowsTheAuthenticatedRole(UserRole role, bool visible)
    {
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var session = new UserSession("test-user", role);
                var window = new MainWindow(session.Username,
                    (actor, _) => actor == session.Username && session.Allows(Permission.Control),
                    actor => actor == session.Username && session.Allows(Permission.Acknowledge));
                var tab = (TabItem)window.FindName("ControlsTab");
                Assert.AreEqual(visible ? Visibility.Visible : Visibility.Collapsed, tab.Visibility);
                window.Closed += (_, _) => Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                window.Close();
                Dispatcher.Run();
                completed.TrySetResult();
            }
            catch (Exception error) { completed.TrySetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(15));
    }
}
