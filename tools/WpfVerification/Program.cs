using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Watershield.App;
using Watershield.Core.Contracts;
using Watershield.Core.History;
using Watershield.Core.Telemetry;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        double seconds = args.Length > 0 ? double.Parse(args[0], System.Globalization.CultureInfo.InvariantCulture) : 60;
        if (!double.IsFinite(seconds) || seconds < 10 || seconds > 28800) throw new ArgumentException("Run duration must be 10 to 28800 real seconds.");
        string output = Path.GetFullPath(args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "watershield-verification-" + Guid.NewGuid(), "result.json"));
        string folder = Path.Combine(Path.GetTempPath(), "watershield-soak-" + Guid.NewGuid()); Directory.CreateDirectory(folder);
        var repository = new SqliteEventRepository(Path.Combine(folder, "events.db")); repository.Initialize();
        var logger = new EventLogger(repository);
        using var bindings = new EventLogBindings(logger, TimeSpan.FromSeconds(10));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        // No user database or credentials are opened. This executable hosts the actual common window for verification only.
        var window = new MainWindow("Verification session", (_, _) => false) { ShowInTaskbar = false, Opacity = 0 };
        var elapsed = Stopwatch.StartNew();
        int cycles = 0, sessions = 0, exitCode = 1;
        double startupSeconds = 0, maximumUiCallbackMs = 0, peakWorkingSetMb = 0;
        SystemManager? previous = null;
        string? failure = null;
        window.SystemStarted += manager =>
        {
            if (previous is not null) bindings.Detach(previous);
            previous = manager; bindings.Attach(manager); sessions++;
            manager.CycleCompleted += snapshot =>
            {
                cycles++;
                if (cycles == 1) startupSeconds = elapsed.Elapsed.TotalSeconds;
                maximumUiCallbackMs = Math.Max(maximumUiCallbackMs, (DateTimeOffset.UtcNow - snapshot.TimestampUtc).TotalMilliseconds);
                if (snapshot.Devices.Count != 171 || snapshot.Risks.Count != 20 || snapshot.Risks.Values.Any(r => !r.IsAvailable)
                    || snapshot.Devices.Any(d => d.Status != DeviceStatus.Online || d.Quality != TelemetryQuality.Ok)
                    || window.ViewModel.DeviceCount != 171)
                    failure ??= "The actual window lost expected network data or UI binding state.";
            };
        };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        bool finishing = false;
        string scenario = "light-snow";
        timer.Tick += async (_, _) =>
        {
            using var process = Process.GetCurrentProcess();
            peakWorkingSetMb = Math.Max(peakWorkingSetMb, process.WorkingSet64 / 1048576.0);
            if (peakWorkingSetMb > 500) failure ??= "Working set exceeded the SRS 500 MB limit.";
            ((TabControl)window.FindName("Pages")).SelectedIndex = (int)(elapsed.Elapsed.TotalSeconds / 5) % 3;
            string next = elapsed.Elapsed.TotalSeconds < seconds / 3 ? "light-snow" : elapsed.Elapsed.TotalSeconds < seconds * 2 / 3 ? "heavy-snow" : "freezing-rain";
            if (next != scenario)
            {
                scenario = next;
                ((StackPanel)window.FindName("ScenarioPicker")).Children.OfType<RadioButton>().Single(b => (string)b.Tag == next).IsChecked = true;
            }
            if (finishing || failure is null && elapsed.Elapsed.TotalSeconds < seconds) return;
            finishing = true; timer.Stop();
            var closed = new TaskCompletionSource(); window.Closed += (_, _) => closed.TrySetResult(); window.Close();
            try
            {
                await closed.Task.WaitAsync(TimeSpan.FromSeconds(10));
                await logger.DisposeAsync();
                if (cycles == 0) failure ??= "No polling cycles reached the window.";
                if (startupSeconds > 10) failure ??= "Window data startup exceeded 10 seconds.";
                if (maximumUiCallbackMs > 1000) failure ??= "Core-to-UI-binding callback exceeded 1 second.";
                exitCode = failure is null ? 0 : 1;
            }
            catch (Exception error) { failure ??= error.Message; }
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            var result = new { DateUtc = DateTimeOffset.UtcNow, RequestedSeconds = seconds, ObservedSeconds = elapsed.Elapsed.TotalSeconds,
                Cycles = cycles, Scenarios = sessions, Devices = 171, Roads = 20, Vehicles = 6,
                StartupSeconds = startupSeconds, MaximumCoreToUiBindingMs = maximumUiCallbackMs,
                PeakWorkingSetMb = peakWorkingSetMb, Passed = failure is null, Failure = failure,
                Database = Path.Combine(folder, "events.db"),
                Scope = "Actual MainWindow with isolated simulation/history; no sign-in or human usability evidence. An eight-hour result requires RequestedSeconds=28800." };
            string json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(output, json); Console.WriteLine(json); app.Shutdown(exitCode);
        };
        app.DispatcherUnhandledException += (_, e) => { Console.Error.WriteLine(e.Exception); exitCode = 1; app.Shutdown(1); };
        window.Show(); timer.Start(); app.Run();
        return exitCode;
    }
}
