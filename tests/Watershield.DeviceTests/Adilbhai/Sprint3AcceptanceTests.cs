using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Contracts;
using Watershield.Core.Risk;
using Watershield.Core.Settings;
using Watershield.Core.Telemetry;
using Watershield.Devices.Muhammad;

namespace Watershield.DeviceTests.Adilbhai;

[TestClass]
public sealed class Sprint3AcceptanceTests
{
    [TestMethod]
    [DataRow("light-snow", RiskLevel.High)]
    [DataRow("heavy-snow", RiskLevel.Critical)]
    [DataRow("freezing-rain", RiskLevel.High)]
    public void ScenarioLoadsAllThirteenDevicesWithExpectedRisk(string scenario, RiskLevel expected)
    {
        DeviceFactory.ValidateScenario(Scenario(scenario), "R-01", ["R-01", "R-02"]);
        ISensor[] devices = DeviceFactory.Create(Scenario(scenario), "R-01", ["R-01", "R-02"]);
        Assert.AreEqual(13, devices.Length);
        foreach (ISensor device in devices) device.Initialize();
        try
        {
            Assert.IsTrue(devices.All(device => device.Status == DeviceStatus.Online),
                string.Join(", ", devices.Where(device => device.Status != DeviceStatus.Online).Select(device => device.Name)));
            var telemetry = new TelemetryManager(devices, TimeSpan.FromSeconds(2));
            IReadOnlyList<DeviceSnapshot> rows = telemetry.Poll();
            Assert.AreEqual(13, rows.Count);
            Assert.IsTrue(rows.All(row => row.Status == DeviceStatus.Online && row.Quality == TelemetryQuality.Ok));
            var readings = rows.Where(row => row.LatestPacket is not null)
                .Select(row => new DeviceReading(row.LatestPacket!, row.Status));
            RiskAssessment risk = new RiskEngine(RiskOptions.Load(Path.Combine(AppContext.BaseDirectory, "data", "config", "risk.json")))
                .Evaluate("R-01", readings, TimeSpan.FromSeconds(2));
            Assert.AreEqual(expected, risk.Level, $"Scenario {scenario} scored {risk.Score}.");
        }
        finally { foreach (ISensor device in devices) device.Shutdown(); }
    }

    [TestMethod]
    public void ScenarioValidationNamesMissingAndInvalidRequiredFiles()
    {
        string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            foreach (string source in Directory.GetFiles(Scenario("light-snow"), "*.csv"))
                File.Copy(source, Path.Combine(folder, Path.GetFileName(source)));
            string missing = Path.Combine(folder, "road-friction.csv");
            File.Delete(missing);
            FileNotFoundException missingError = Assert.ThrowsException<FileNotFoundException>(
                () => DeviceFactory.ValidateScenario(folder, "R-01"));
            StringAssert.Contains(missingError.Message, "road-friction.csv");

            File.Copy(Path.Combine(Scenario("light-snow"), "road-friction.csv"), missing);
            File.WriteAllText(Path.Combine(folder, "road-temperature.csv"), "wrong_header\n-5\n");
            InvalidDataException invalidError = Assert.ThrowsException<InvalidDataException>(
                () => DeviceFactory.ValidateScenario(folder, "R-01"));
            StringAssert.Contains(invalidError.Message, "road-temperature.csv");
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [TestMethod]
    public void SettingsRejectInvalidAndUnauthorizedChangesAndPersistAcceptedChanges()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "settings.json");
        var audit = new List<(string User, string Setting, string OldValue, string NewValue)>();
        var service = new SystemSettingsService(path, user => user == "admin",
            (user, setting, oldValue, newValue) => { audit.Add((user, setting, oldValue, newValue)); return true; });
        try
        {
            SystemSettings initial = service.Load();
            Assert.IsFalse(service.TrySave("operator", initial with { PollingIntervalSeconds = 5 }, out _));
            Assert.IsFalse(service.TrySave("admin", initial with { PollingIntervalSeconds = 0 }, out string message));
            StringAssert.Contains(message, "1 and 60");
            Assert.IsFalse(service.TrySave("admin", initial with { Risk = initial.Risk with { HighMinimum = 35 } }, out _));
            Assert.IsTrue(service.TrySave("admin", initial with
            {
                PollingIntervalSeconds = 5,
                Risk = initial.Risk with { ElevatedMinimum = 45, HighMinimum = 65, CriticalMinimum = 85 }
            }, out _));
            var restarted = new SystemSettingsService(path, user => user == "admin", (_, _, _, _) => true);
            SystemSettings persisted = restarted.Load();
            Assert.AreEqual(5, persisted.PollingIntervalSeconds);
            Assert.AreEqual(45, persisted.Risk.ElevatedMinimum);
            Assert.AreEqual(65, persisted.Risk.HighMinimum);
            Assert.AreEqual(85, persisted.Risk.CriticalMinimum);
            Assert.AreEqual(4, audit.Count);
            Assert.IsTrue(audit.All(item => item.User == "admin" && item.OldValue != item.NewValue));
        }
        finally { if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path)!, recursive: true); }
    }

    [TestMethod]
    public async Task RunningSystemUsesUpdatedPollingIntervalWithoutRestart()
    {
        var sensor = new CountingSensor();
        await using var system = new SystemManager([sensor], ["R-01"], new RiskEngine(), TimeSpan.FromSeconds(2));
        var firstCycle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondCycle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        DateTimeOffset firstAt = default;
        system.CycleCompleted += _ =>
        {
            if (firstCycle.TrySetResult())
            {
                firstAt = DateTimeOffset.UtcNow;
                system.UpdatePollingInterval(TimeSpan.FromMilliseconds(200));
            }
            else secondCycle.TrySetResult();
        };
        await system.StartAsync();
        await secondCycle.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.AreEqual(DeviceStatus.Online, sensor.Status, "settings update must not restart or stop the device");
        Assert.IsTrue(DateTimeOffset.UtcNow - firstAt >= TimeSpan.FromMilliseconds(150));
    }

    private static string Scenario(string scenario) => Path.Combine(AppContext.BaseDirectory, "scenarios", scenario);

    private sealed class CountingSensor : ISensor
    {
        public string DeviceId => "test";
        public string Name => "Polling test sensor";
        public string SegmentId => "R-01";
        public DeviceStatus Status { get; private set; } = DeviceStatus.Offline;
        public event Action<DeviceEvent>? EventRaised;
        public void Initialize() => Status = DeviceStatus.Online;
        public TelemetryPacket ReadTelemetry() => new(DeviceId, "Test", SegmentId, DateTimeOffset.UtcNow,
            new Dictionary<string, TelemetryValue>(), TelemetryQuality.Ok);
        public void Shutdown() => Status = DeviceStatus.Offline;
    }
}
