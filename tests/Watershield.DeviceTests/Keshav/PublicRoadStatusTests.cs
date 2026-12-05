using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Contracts;
using Watershield.Core.Mapping;
using Watershield.Core.Public;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;

namespace Watershield.DeviceTests.Keshav;

[TestClass]
public sealed class PublicRoadStatusTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-05T12:00:00Z");
    private static readonly RoadSegment Road = new("internal-road", "King Street", [], Now.AddHours(-2));

    [TestMethod]
    [DataRow("DRY", "Clear")]
    [DataRow("WET", "Wet")]
    [DataRow("SNOW", "Snow-covered")]
    [DataRow("ICE", "Ice risk")]
    public void TranslatesCurrentConditions(string condition, string expected)
    {
        var result = PublicRoadStatusMapper.Map([Road], Snapshot(condition)).Single();
        Assert.AreEqual(expected, result.Condition);
        Assert.AreEqual("King Street", result.Road);
        Assert.AreEqual(Road.LastServiceUtc, result.LastServiceUtc);
    }

    [TestMethod]
    public void HistoricalScoreDoesNotMasqueradeAsCurrentConditions()
    {
        var snapshot = Snapshot("DRY");
        var old = snapshot.Risks[Road.Id];
        snapshot = snapshot with { Risks = new Dictionary<string, RiskAssessment>
        { [Road.Id] = old with { Score = null, Level = null, Historical = old } } };
        Assert.AreEqual("Conditions unavailable", PublicRoadStatusMapper.Map([Road], snapshot).Single().Condition);
    }

    [TestMethod]
    public void StaleConditionIsNotShownAsClear()
    {
        var snapshot = Snapshot("DRY");
        snapshot = snapshot with { Devices = [snapshot.Devices[0] with { Quality = TelemetryQuality.Stale }] };
        Assert.AreEqual("Conditions unavailable", PublicRoadStatusMapper.Map([Road], snapshot).Single().Condition);
    }

    [TestMethod]
    public void ActiveSignAppearsAndClearingRemovesIt()
    {
        var snapshot = Snapshot("ICE");
        var sign = Device(new() { ["sign_active"] = new(true, ""), ["sign_message"] = new("ICY ROAD AHEAD", "") });
        snapshot = snapshot with { Devices = [.. snapshot.Devices, sign] };
        Assert.AreEqual("Icy road ahead", PublicRoadStatusMapper.Map([Road], snapshot).Single().Warning);
        sign = Device(new() { ["sign_active"] = new(false, ""), ["sign_message"] = new("ICY ROAD AHEAD", "") });
        snapshot = snapshot with { Devices = [snapshot.Devices[0], sign] };
        Assert.AreEqual("", PublicRoadStatusMapper.Map([Road], snapshot).Single().Warning);
    }

    [TestMethod]
    public void PublicContractExcludesInternalFieldsAndUnapprovedMessages()
    {
        CollectionAssert.AreEquivalent(new[] { "Road", "Condition", "LastServiceUtc", "Warning" },
            typeof(PublicRoadStatus).GetProperties().Select(p => p.Name).ToArray());
        var snapshot = Snapshot("DRY");
        snapshot = snapshot with { Devices = [.. snapshot.Devices, Device(new()
        { ["sign_active"] = new(true, ""), ["sign_message"] = new("operator-secret", "") })] };
        Assert.AreEqual("", PublicRoadStatusMapper.Map([Road], snapshot).Single().Warning);
    }

    [TestMethod]
    public void UnmonitoredRoadDoesNotBorrowAnotherRoadsCondition()
    {
        var other = Road with { Id = "other", Name = "Other Street", LastServiceUtc = null };
        var result = PublicRoadStatusMapper.Map([Road, other], Snapshot("ICE"))[1];
        Assert.AreEqual("Conditions unavailable", result.Condition);
        Assert.IsNull(result.LastServiceUtc);
    }

    private static SystemSnapshot Snapshot(string condition) => new(
        [Device(new() { ["road_condition"] = new(condition, "") })],
        new Dictionary<string, RiskAssessment> { [Road.Id] = new(Road.Id, 22, RiskLevel.Normal,
            new Dictionary<string, TelemetryValue>(), Now) }, Now);

    private static DeviceSnapshot Device(Dictionary<string, TelemetryValue> values) => new(
        "secret-device", "Internal sensor", DeviceStatus.Online, TelemetryQuality.Ok,
        new("secret-device", "internal-type", Road.Id, Now, values, TelemetryQuality.Ok), 0, [], null);
}
