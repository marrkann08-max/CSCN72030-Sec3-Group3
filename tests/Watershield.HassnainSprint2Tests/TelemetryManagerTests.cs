using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Contracts;
using Watershield.Core.Telemetry;

namespace Watershield.HassnainSprint2Tests;

[TestClass]
public sealed class TelemetryManagerTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    [TestMethod]
    public void Poll_ReadsEveryDevice_AndKeepsTheLast20Readings()
    {
        var clock = new FakeClock();
        var manager = new TelemetryManager([new FakeSensor(clock, "a"), new FakeSensor(clock, "b")], Interval, clock);

        for (int i = 0; i < 25; i++) manager.Poll();
        var snapshots = manager.GetSnapshots();

        Assert.HasCount(2, snapshots);
        Assert.AreEqual("a", snapshots[0].DeviceId);
        Assert.AreEqual(TelemetryQuality.Ok, snapshots[0].Quality);
        Assert.AreEqual(25.0, (double)snapshots[0].LatestPacket!.Values["count"].Value);
        Assert.HasCount(20, snapshots[0].History);
        Assert.AreEqual(6.0, (double)snapshots[0].History[0].Values["count"].Value); // oldest 5 dropped
    }

    [TestMethod]
    public void Poll_OneBrokenDevice_IsFault_ButTheOthersStillGetRead()
    {
        var clock = new FakeClock();
        var good = new FakeSensor(clock, "good");
        var broken = new FakeSensor(clock, "broken") { FailWith = new FormatException("garbage row") };
        var manager = new TelemetryManager([broken, good], Interval, clock);

        var snapshots = manager.Poll();

        Assert.AreEqual(TelemetryQuality.Fault, snapshots[0].Quality);
        Assert.AreEqual("garbage row", snapshots[0].Error);
        Assert.AreEqual(TelemetryQuality.Ok, snapshots[1].Quality);
        Assert.IsNull(snapshots[1].Error);
    }

    [TestMethod]
    public void Poll_DeviceThatStartsFailing_DoesNotKeepShowingItsOldReadingAsOk()
    {
        var clock = new FakeClock();
        var sensor = new FakeSensor(clock, "a");
        var manager = new TelemetryManager([sensor], Interval, clock);
        manager.Poll();

        sensor.FailWith = new InvalidOperationException("lost connection");
        var snapshot = manager.Poll()[0];

        Assert.AreEqual(TelemetryQuality.Fault, snapshot.Quality);
        Assert.IsNotNull(snapshot.LatestPacket); // last reading is still there for history, just not trusted
    }

    [TestMethod]
    public void OfflineDevice_IsNotRead_AndShowsAsFault()
    {
        var clock = new FakeClock();
        var sensor = new FakeSensor(clock, "a") { Status = DeviceStatus.Offline };
        var manager = new TelemetryManager([sensor], Interval, clock);

        var snapshot = manager.Poll()[0];

        Assert.AreEqual(TelemetryQuality.Fault, snapshot.Quality);
        Assert.IsNull(snapshot.LatestPacket);
        Assert.IsNotNull(snapshot.Error);
    }

    [TestMethod]
    public void Reading_GoesStale_AfterThreePollingIntervals()
    {
        var clock = new FakeClock();
        var manager = new TelemetryManager([new FakeSensor(clock, "a")], Interval, clock);
        manager.Poll();

        clock.Now += TimeSpan.FromSeconds(5.9);
        Assert.AreEqual(TelemetryQuality.Ok, manager.GetSnapshots()[0].Quality);

        clock.Now += TimeSpan.FromSeconds(0.1);
        var snapshot = manager.GetSnapshots()[0];
        Assert.AreEqual(TelemetryQuality.Stale, snapshot.Quality);
        Assert.AreEqual(6.0, snapshot.AgeSeconds!.Value, 0.001);
    }

    [TestMethod]
    public void Poll_RaisesUpdated_WithTheSameSnapshot()
    {
        var clock = new FakeClock();
        var manager = new TelemetryManager([new FakeSensor(clock, "a")], Interval, clock);
        IReadOnlyList<DeviceSnapshot>? published = null;
        manager.Updated += snapshots => published = snapshots;

        var returned = manager.Poll();

        Assert.AreSame(returned, published);
    }

    [TestMethod]
    public void Constructor_RejectsMissingBlankOrDuplicateDevices_AndBadIntervals()
    {
        var clock = new FakeClock();

        Assert.ThrowsExactly<ArgumentException>(() =>
            new TelemetryManager([new FakeSensor(clock, "a"), new FakeSensor(clock, "a")], Interval, clock));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new TelemetryManager([new FakeSensor(clock, " ")], Interval, clock));
        Assert.ThrowsExactly<ArgumentException>(() =>
            new TelemetryManager([new FakeSensor(clock, "a"), null!], Interval, clock));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new TelemetryManager([new FakeSensor(clock, "a")], TimeSpan.Zero, clock));
    }
}
