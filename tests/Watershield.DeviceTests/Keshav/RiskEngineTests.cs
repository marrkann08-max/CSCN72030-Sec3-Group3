using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Contracts;
using Watershield.Core.Risk;

namespace Watershield.DeviceTests.Keshav;

[TestClass]
public sealed class RiskEngineTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 24, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan PollingInterval = TimeSpan.FromSeconds(2);

    [TestMethod]
    public void SrsStormExampleIs94AndCritical()
    {
        RiskAssessment result = Engine().Evaluate("R1", Readings(-8.4, -9.1, 12.4, 88, 0.31, "ICE"), PollingInterval);

        Assert.AreEqual(94, result.Score);
        Assert.AreEqual(RiskLevel.Critical, result.Level);
        Assert.IsTrue(result.IsAvailable);
        Assert.AreEqual(6, result.ContributingReadings.Count);
        Assert.AreEqual(Now, result.TimestampUtc);
    }

    [TestMethod]
    public void SrsImprovedExampleIs22AndNormal()
    {
        RiskAssessment result = Engine().Evaluate("R1", Readings(2, 1, 2, 70, 0.65, "WET"), PollingInterval);

        Assert.AreEqual(22, result.Score);
        Assert.AreEqual(RiskLevel.Normal, result.Level);
    }

    [TestMethod]
    [DataRow(39, RiskLevel.Normal)]
    [DataRow(40, RiskLevel.Elevated)]
    [DataRow(59, RiskLevel.Elevated)]
    [DataRow(60, RiskLevel.High)]
    [DataRow(79, RiskLevel.High)]
    [DataRow(80, RiskLevel.Critical)]
    public void ClassifiesBoundaryScores(int score, RiskLevel expected)
    {
        var engine = new RiskEngine(new RiskOptions { FrictionWeight = 100 }, clock: new FixedClock());
        RiskAssessment result = engine.Evaluate("R1", Readings(2, 1, 0, 50, 1 - score / 100d, "DRY"), PollingInterval);

        Assert.AreEqual(score, result.Score);
        Assert.AreEqual(expected, result.Level);
    }

    [TestMethod]
    [DataRow(-1d, -1d, 50d, "WET", 35d)]
    [DataRow(1d, 0d, 80d, "SNOW", 35d)]
    [DataRow(1d, 0d, 79d, "ICE", 0d)]
    [DataRow(-1d, 1d, 90d, "ICE", 0d)]
    [DataRow(-1d, -1d, 90d, "DRY", 0d)]
    public void IceRuleUsesCombinedInputs(double road, double surface, double humidity, string condition, double expected)
    {
        RiskAssessment result = Engine().Evaluate("R1", Readings(road, surface, 0, humidity, 1, condition), PollingInterval);
        Assert.AreEqual((int)expected, result.Score);
    }

    [TestMethod]
    public void CapsSnowContributionAndTotalScore()
    {
        RiskAssessment result = Engine().Evaluate("R1", Readings(-10, -10, 100, 100, 0, "ICE"), PollingInterval);
        Assert.AreEqual(100, result.Score);
    }

    [TestMethod]
    [DataRow("missing")]
    [DataRow("stale")]
    [DataRow("old")]
    [DataRow("offline")]
    [DataRow("fault")]
    [DataRow("nan")]
    [DataRow("range")]
    [DataRow("condition")]
    [DataRow("segment")]
    [DataRow("unit")]
    public void UnavailableInputRetainsOnlyHistoricalScore(string fault)
    {
        var engine = Engine();
        RiskAssessment previous = engine.Evaluate("R1", Readings(), PollingInterval);
        DeviceReading[] rows = Readings();
        DeviceReading first = rows[0];
        rows[0] = fault switch
        {
            "stale" => first with { Packet = first.Packet with { Quality = TelemetryQuality.Stale } },
            "old" => first with { Packet = first.Packet with { TimestampUtc = Now.AddSeconds(-6) } },
            "offline" => first with { Status = DeviceStatus.Offline },
            "fault" => first with { Packet = first.Packet with { Quality = TelemetryQuality.Fault } },
            "nan" => first with { Packet = first.Packet with { Values = Values("road_temperature", double.NaN, "°C") } },
            "segment" => first with { Packet = first.Packet with { SegmentId = "R2" } },
            "unit" => first with { Packet = first.Packet with { Values = Values("road_temperature", 10d, "°F") } },
            _ => first
        };
        if (fault == "missing") rows = rows.Skip(1).ToArray();
        if (fault == "range") rows[4] = Reading("road_friction", 1.1, "");
        if (fault == "condition") rows[5] = Reading("road_condition", "UNKNOWN", "");

        RiskAssessment result = engine.Evaluate("R1", rows, PollingInterval);

        Assert.IsFalse(result.IsAvailable);
        Assert.IsNull(result.Score);
        Assert.IsNull(result.Level);
        Assert.AreEqual("Risk unavailable", result.Message);
        Assert.AreEqual(previous.Score, result.Historical?.Score);
        Assert.AreEqual(previous.TimestampUtc, result.Historical?.TimestampUtc);
        Assert.IsNull(engine.Evaluate("R2", [], PollingInterval).Historical);
    }

    [TestMethod]
    public void ConfigurationReloadChangesRulesAndRejectsInvalidReplacement()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "{\"CriticalMinimum\":95}");
            var engine = Engine();
            engine.ReloadConfiguration(file);
            Assert.AreEqual(RiskLevel.High, engine.Evaluate("R1", Readings(), PollingInterval).Level);

            File.WriteAllText(file, "{\"ElevatedMinimum\":90,\"HighMinimum\":60}");
            Assert.ThrowsExactly<ArgumentException>(() => engine.ReloadConfiguration(file));
            Assert.AreEqual(RiskLevel.High, engine.Evaluate("R1", Readings(), PollingInterval).Level);
        }
        finally { File.Delete(file); }
    }

    [TestMethod]
    public void StrategyCanBeSubstituted()
    {
        var engine = new RiskEngine(rules: [new ConstantRule()], clock: new FixedClock());
        Assert.AreEqual(42, engine.Evaluate("R1", Readings(), PollingInterval).Score);
    }

    [TestMethod]
    public void NewFaultPacketCannotFallBackToOlderHealthyPacket()
    {
        var engine = Engine();
        RiskAssessment previous = engine.Evaluate("R1", Readings(), PollingInterval);
        DeviceReading[] readings = Readings();
        DeviceReading faulty = readings[0] with
        {
            Packet = readings[0].Packet with
            {
                Values = new Dictionary<string, TelemetryValue>(),
                Quality = TelemetryQuality.Fault
            }
        };
        readings[0] = readings[0] with
        {
            Packet = readings[0].Packet with
            {
                TimestampUtc = Now.AddSeconds(-1)
            }
        };

        RiskAssessment result = engine.Evaluate(
            "R1", [.. readings, faulty], PollingInterval);

        Assert.IsFalse(result.IsAvailable);
        Assert.IsNull(result.Score);
        Assert.IsNull(result.Level);
        Assert.AreEqual("Risk unavailable", result.Message);
        Assert.AreEqual(previous.Score, result.Historical?.Score);
        Assert.AreEqual(previous.TimestampUtc, result.Historical?.TimestampUtc);
    }
    private static RiskEngine Engine() => new(clock: new FixedClock());

    private static DeviceReading[] Readings(double road = -8.4, double surface = -9.1,
        double snow = 12.4, double humidity = 88, double friction = 0.31, string condition = "ICE") =>
    [
        Reading("road_temperature", road, "°C"), Reading("surface_temperature", surface, "°C"),
        Reading("snow_depth", snow, "cm"), Reading("relative_humidity", humidity, "%"),
        Reading("road_friction", friction, ""), Reading("road_condition", condition, "")
    ];

    private static DeviceReading Reading(string name, object value, string unit) => new(
        new TelemetryPacket(name, name, "R1", Now, Values(name, value, unit), TelemetryQuality.Ok), DeviceStatus.Online);

    private static Dictionary<string, TelemetryValue> Values(string name, object value, string unit) =>
        new() { [name] = new(value, unit) };

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class ConstantRule : IRiskRule
    {
        public double Calculate(RiskInputs inputs, RiskOptions options) => 42;
    }
}
