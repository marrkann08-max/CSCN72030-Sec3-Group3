namespace Watershield.Core.Mapping;

public sealed record GeoPoint(double Longitude, double Latitude);

public sealed record RoadSegment(string Id, string Name, GeoPoint[][] Lines, DateTimeOffset? LastServiceUtc);

public static class RoadNetwork
{
    public static RoadSegment[] Load(string path) => throw new NotImplementedException();

    public static double DistanceKm(GeoPoint first, GeoPoint second) => throw new NotImplementedException();
}
