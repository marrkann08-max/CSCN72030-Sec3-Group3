using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.App;
using Watershield.App.ViewModels;
using Watershield.Core.Contracts;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;

namespace Watershield.PrishaSprint2Tests;

[TestClass]
public sealed class DashboardShellTests
{
    [TestMethod]
    [DataRow(1366, 768)]
    [DataRow(1920, 1080)]
    public void ShellBindsDeviceDetailsAndRetainsSharedControls(int width, int height)
    {
        RunSta(() =>
        {
            var window = new MainWindow("Dispatcher", (_, _) => true);
            try
            {
                window.Width = width;
                window.Height = height;
                window.Measure(new Size(width, height));
                window.Arrange(new Rect(0, 0, width, height));
                window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                window.UpdateLayout();
                var root = (FrameworkElement)window.Content;
                root.Measure(new Size(width, height));
                root.Arrange(new Rect(0, 0, width, height));
                root.UpdateLayout();

                Assert.IsInstanceOfType<DashboardViewModel>(window.DataContext);
                var pages = (TabControl)window.FindName("Pages");
                Assert.HasCount(4, pages.Items);
                Assert.IsNotNull(window.FindName("MapHost"));
                Assert.IsNotNull(window.FindName("OperatorPanel"));
                Assert.IsNotNull(window.FindName("SessionActions"));

                var now = DateTimeOffset.UtcNow;
                var packet = new TelemetryPacket("humidity", "HumiditySensor", "R1", now,
                    new Dictionary<string, TelemetryValue> { ["relative_humidity"] = new(88d, "%") },
                    TelemetryQuality.Ok);
                window.ViewModel.ApplySnapshot(new SystemSnapshot(
                    [new DeviceSnapshot("humidity", "Humidity sensor", DeviceStatus.Online,
                        TelemetryQuality.Ok, packet, 0, [packet], null)],
                    new Dictionary<string, RiskAssessment>(), now));
                window.ViewModel.PageIndex = 1;
                window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                window.UpdateLayout();
                
                root.Measure(new Size(width, height));
                root.Arrange(new Rect(0, 0, width, height));
                root.UpdateLayout();

                var list = (DataGrid)window.FindName("DeviceList");
                Assert.AreSame(window.ViewModel.Devices, list.ItemsSource);
                Assert.AreSame(window.ViewModel.SelectedDevice, list.SelectedItem);
                Assert.IsGreaterThan(0d, list.ActualWidth);
                var metrics = (ComboBox)window.FindName("MetricSelector");
                Assert.AreEqual("relative_humidity", metrics.SelectedItem);

                window.ViewModel.SetSession("Viewer", false);
                window.ViewModel.PageIndex = 3;
                window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                window.UpdateLayout();
                
                root.Measure(new Size(width, height));
                root.Arrange(new Rect(0, 0, width, height));
                root.UpdateLayout();
                Assert.AreEqual(Visibility.Collapsed, ((TabItem)window.FindName("ControlsTab")).Visibility);
                Assert.AreEqual(0, pages.SelectedIndex);
            }
            finally { window.Close(); }
        });
    }

    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception error) { failure = error; }
            finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(30)), "WPF layout check timed out.");
        if (failure is not null)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
