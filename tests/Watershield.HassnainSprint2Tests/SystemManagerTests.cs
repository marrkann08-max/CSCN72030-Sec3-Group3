using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Contracts;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;
using Watershield.Devices.Muhammad;

namespace Watershield.HassnainSprint2Tests;

[TestClass]
public sealed class SystemManagerTests
{
    private static string Scenario(string name) =>
        Path.Combine(AppContext.BaseDirectory, "data", "scenarios", name);

    [TestMethod]
    public void Factory_BuildsAllThirteenDevices_WithUniqueIds()
    {
        ISensor[] devices = DeviceFactory.Create(Scenario("light-snow"), "R-01");

        Assert.HasCount(13, devices);
        Assert.HasCount(13, devices.Select(device => device.DeviceId).Distinct());
        Assert.HasCount(5, devices.OfType<IActuator>()); // blade, salt, route, sign, dispatch
    }

    [TestMethod]
    public void Factory_RejectsBlankFolderOrSegment()
    {
        Assert.ThrowsExactly<ArgumentException>(() => DeviceFactory.Create(" ", "R-01"));
        Assert.ThrowsExactly<ArgumentException>(() => DeviceFactory.Create(Scenario("light-snow"), ""));
    }

    [TestMethod]
    [DataRow("light-snow")]
    [DataRow("heavy-snow")]
    [DataRow("freezing-rain")]
    public async Task System_PollsEveryDeviceAutomatically_AndScoresTheSegment(string scenario)
    {
        ISensor[] devices = DeviceFactory.Create(Scenario(scenario), "R-01");
        await using var system = new SystemManager(devices, ["R-01"], new RiskEngine(), TimeSpan.FromMilliseconds(50));
        var firstCycle = new TaskCompletionSource<SystemSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        system.CycleCompleted += snapshot => firstCycle.TrySetResult(snapshot);

        await system.StartAsync();
        SystemSnapshot snapshot = await firstCycle.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.HasCount(13, snapshot.Devices);
        foreach (DeviceSnapshot device in snapshot.Devices)
            Assert.AreEqual(TelemetryQuality.Ok, device.Quality, $"{device.DeviceId}: {device.Error}");
        Assert.IsTrue(snapshot.Risks["R-01"].IsAvailable);
    }

    [TestMethod]
    public async Task Stop_ShutsEveryDeviceDown_AndCanStartAgain()
    {
        ISensor[] devices = DeviceFactory.Create(Scenario("light-snow"), "R-01");
        await using var system = new SystemManager(devices, ["R-01"], new RiskEngine(), TimeSpan.FromMilliseconds(50));
        int cycles = 0;
        system.CycleCompleted += _ => Interlocked.Increment(ref cycles);

        await system.StartAsync();
        await WaitUntil(() => Volatile.Read(ref cycles) >= 2);
        await system.StopAsync();

        Assert.IsTrue(devices.All(device => device.Status == DeviceStatus.Offline));
        int afterStop = Volatile.Read(ref cycles);
        await Task.Delay(200);
        Assert.AreEqual(afterStop, Volatile.Read(ref cycles), "no polling after stop");

        await system.StartAsync();
        await WaitUntil(() => Volatile.Read(ref cycles) > afterStop);
        Assert.IsTrue(devices.All(device => device.Status == DeviceStatus.Online));
    }

    [TestMethod]
    public async Task BrokenListener_IsReported_AndPollingKeepsGoing()
    {
        var clock = new FakeClock();
        await using var system = new SystemManager([new FakeSensor(clock, "a")], ["R1"], new RiskEngine(),
            TimeSpan.FromMilliseconds(30));
        int cycles = 0;
        Exception? reported = null;
        system.CycleCompleted += _ =>
        {
            Interlocked.Increment(ref cycles);
            throw new InvalidOperationException("listener broke");
        };
        system.PollingFailed += error => reported = error;

        await system.StartAsync();
        await WaitUntil(() => Volatile.Read(ref cycles) >= 3);

        Assert.AreEqual("listener broke", reported?.Message);
    }

    [TestMethod]
    public async Task UiThreadPollStillQueuedAtStop_DoesNotRunAfterShutdown()
    {
        var clock = new FakeClock();
        var sensor = new FakeSensor(clock, "a");
        var ui = new ManualUiContext();
        await using var system = new SystemManager([sensor], ["R1"], new RiskEngine(), TimeSpan.FromSeconds(1), uiContext: ui);
        int cycles = 0;
        system.CycleCompleted += _ => cycles++;

        await system.StartAsync();
        await WaitUntil(() => ui.Pending > 0); // a poll is waiting for the "UI thread"
        await system.StopAsync();
        ui.RunPending();                        // the UI thread finally gets to it, after stop

        Assert.AreEqual(0, cycles, "a reading was published after the system stopped");
        Assert.AreEqual(DeviceStatus.Offline, sensor.Status);
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var timeout = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > timeout) Assert.Fail("timed out waiting for polling");
            await Task.Delay(10);
        }
    }
}
