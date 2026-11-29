using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Mapping;

namespace Watershield.HassnainSprint2Tests;

[TestClass]
public sealed class RoadNetworkTests
{
    private const string TwoRoads = """
        {
          "type": "FeatureCollection",
          "features": [
            { "type": "Feature",
              "properties": { "ROADSEGMENTID": 23084, "STREET": "FAIRWAY RD N", "lastServiceUtc": "2026-11-28T09:30:00Z" },
              "geometry": { "type": "LineString", "coordinates": [[-80.4274, 43.4358], [-80.4258, 43.4369]] } },
            { "type": "Feature",
              "properties": { "segmentId": "R-02", "name": "Test crescent" },
              "geometry": { "type": "MultiLineString", "coordinates": [[[-80.50, 43.40], [-80.49, 43.41]], [[-80.49, 43.41], [-80.48, 43.41], [-80.47, 43.42]]] } }
          ]
        }
        """;

    [TestMethod]
    public void Load_ReadsKitchenerStyleAndOwnStyleSegments()
    {
        RoadSegment[] roads = Load(TwoRoads);

        Assert.HasCount(2, roads);
        Assert.AreEqual("23084", roads[0].Id);
        Assert.AreEqual("FAIRWAY RD N", roads[0].Name);
        Assert.AreEqual(new GeoPoint(-80.4274, 43.4358), roads[0].Lines[0][0]);
        Assert.AreEqual(new DateTimeOffset(2026, 11, 28, 9, 30, 0, TimeSpan.Zero), roads[0].LastServiceUtc);

        Assert.AreEqual("R-02", roads[1].Id);
        Assert.HasCount(2, roads[1].Lines);
        Assert.HasCount(3, roads[1].Lines[1]);
        Assert.IsNull(roads[1].LastServiceUtc);
    }

    [TestMethod]
    [DataRow("[[-999, 43.4], [-80.4, 43.5]]", DisplayName = "longitude out of range")]
    [DataRow("[[-80.5, 95], [-80.4, 43.5]]", DisplayName = "latitude out of range")]
    [DataRow("[[-80.5, 43.4]]", DisplayName = "only one point")]
    [DataRow("[[\"x\", 43.4], [-80.4, 43.5]]", DisplayName = "text instead of a number")]
    [DataRow("[[-80.5], [-80.4, 43.5]]", DisplayName = "point missing its latitude")]
    [DataRow("[[], [-80.4, 43.5]]", DisplayName = "empty point")]
    [DataRow("[-80.5, 43.4]", DisplayName = "numbers instead of a list of points")]
    public void Load_RejectsBadCoordinates(string coordinates)
    {
        string json = $$"""
            { "features": [ { "properties": { "segmentId": "R1" },
              "geometry": { "type": "LineString", "coordinates": {{coordinates}} } } ] }
            """;

        Assert.ThrowsExactly<InvalidDataException>(() => Load(json));
    }

    [TestMethod]
    [DataRow("""{ "features": [] }""", DisplayName = "no roads")]
    [DataRow("""{ "features": [ { "properties": { "segmentId": "R1" }, "geometry": null } ] }""", DisplayName = "missing geometry")]
    [DataRow("""{ "features": [ { "properties": { "segmentId": "R1" }, "geometry": { "type": "Point", "coordinates": [-80.5, 43.4] } } ] }""", DisplayName = "point instead of a line")]
    [DataRow("""{ "features": [ { "properties": { }, "geometry": { "type": "LineString", "coordinates": [[-80.5, 43.4], [-80.4, 43.5]] } } ] }""", DisplayName = "no segment id")]
    [DataRow("""{ "type": "FeatureCollection" }""", DisplayName = "no features list")]
    [DataRow("not json at all", DisplayName = "not json")]
    public void Load_RejectsBrokenFiles(string json)
    {
        Assert.ThrowsExactly<InvalidDataException>(() => Load(json));
    }

    [TestMethod]
    public void Load_RejectsDuplicateSegmentIds()
    {
        string duplicated = TwoRoads.Replace("\"R-02\"", "\"23084\"");

        Assert.ThrowsExactly<InvalidDataException>(() => Load(duplicated));
    }

    [TestMethod]
    public void Load_RealKitchenerFile_HasTwentyUniqueSegmentsInsideTheCity()
    {
        RoadSegment[] roads = RoadNetwork.Load(Path.Combine(AppContext.BaseDirectory, "data", "map", "roads.geojson"));

        Assert.HasCount(20, roads);
        Assert.HasCount(20, roads.Select(road => road.Id).Distinct());
        foreach (GeoPoint point in roads.SelectMany(road => road.Lines).SelectMany(line => line))
        {
            Assert.IsTrue(point.Longitude is > -80.6 and < -80.3, $"{point} is not in Kitchener");
            Assert.IsTrue(point.Latitude is > 43.3 and < 43.55, $"{point} is not in Kitchener");
        }
    }

    [TestMethod]
    public void DistanceKm_IsZeroForTheSamePoint_AndAbout111KmPerDegreeOfLatitude()
    {
        var point = new GeoPoint(-80.49, 43.45);

        Assert.AreEqual(0, RoadNetwork.DistanceKm(point, point));
        Assert.AreEqual(111.19, RoadNetwork.DistanceKm(point, point with { Latitude = 44.45 }), 0.05);
    }

    private static RoadSegment[] Load(string json)
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, json);
            return RoadNetwork.Load(file);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
