using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Alarms;
using Watershield.Core.Contracts;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;
using Watershield.Devices.Muhammad;

namespace Watershield.NaitikSprint2Tests;

[TestClass]
public sealed class Sprint3DeviceFaultTests
{
    [TestMethod]
    public async Task RealScenarioKeepsTwelveDevicesPollingWhenHumidityFails()
    {
        string source = Path.Combine(AppContext.BaseDirectory, "data", "scenarios", "light-snow");
        DirectoryInfo scenario = Directory.CreateTempSubdirectory("watershield-fault-");
        try
        {
            foreach (string path in Directory.EnumerateFiles(source, "*.csv"))
                File.Copy(path, Path.Combine(scenario.FullName, Path.GetFileName(path)));
            File.WriteAllText(Path.Combine(scenario.FullName, "humidity.csv"),
                "relative_humidity_percent\n101\ninvalid\n");
            const string road = "road-1";
            var devices = DeviceFactory.Create(scenario.FullName, road);
            await using var manager = new SystemManager(devices, [road], new RiskEngine(), TimeSpan.FromMilliseconds(20));
            var alarms = new AlarmManager(_ => true);
            var second = new TaskCompletionSource<SystemSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
            var count = 0;
            manager.CycleCompleted += snapshot =>
            {
                alarms.Update(snapshot);
                if (++count == 2) second.TrySetResult(snapshot);
            };
            await manager.StartAsync();
            var snapshot = await second.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await manager.StopAsync();

            Assert.HasCount(13, snapshot.Devices);
            var humidity = snapshot.Devices.Single(d => d.DeviceId == "humidity");
            Assert.AreEqual(DeviceStatus.Fault, humidity.Status);
            Assert.AreEqual(TelemetryQuality.Fault, humidity.Quality);
            Assert.IsTrue(snapshot.Devices.Where(d => d.DeviceId != "humidity")
                .All(d => d.Status == DeviceStatus.Online && d.Quality == TelemetryQuality.Ok && d.History.Count == 2));
            Assert.IsFalse(snapshot.Risks[road].IsAvailable);
            Assert.IsTrue(alarms.GetAll().Any(a => a.Kind == AlarmKind.DeviceHealth && a.Source == "humidity"));
            Assert.IsTrue(devices.All(d => d.Status == DeviceStatus.Offline));
        }
        finally
        {
            scenario.Delete(recursive: true);
        }
    }
}
