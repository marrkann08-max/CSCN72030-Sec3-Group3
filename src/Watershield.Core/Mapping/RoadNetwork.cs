using System.Globalization;
using System.Text.Json;

namespace Watershield.Core.Mapping;

public sealed record GeoPoint(double Longitude, double Latitude);

public sealed record RoadSegment(string Id, string Name, GeoPoint[][] Lines, DateTimeOffset? LastServiceUtc);

// loads road shapes from GeoJSON. Works with the City of Kitchener export
// (ROADSEGMENTID / STREET) and our own simpler one (segmentId / name / lastServiceUtc)
public static class RoadNetwork
{
    public static RoadSegment[] Load(string path)
    {
        try
        {
            using JsonDocument json = JsonDocument.Parse(File.ReadAllText(path));
            RoadSegment[] roads = json.RootElement.GetProperty("features").EnumerateArray().Select(ReadRoad).ToArray();

            if (roads.Length == 0)
                throw new InvalidDataException("The road file has no road segments.");
            if (roads.Select(road => road.Id).Distinct().Count() != roads.Length)
                throw new InvalidDataException("Road segment IDs must be unique.");
            return roads;
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            // all the "json wasn't shaped like we expected" errors end up as one clear exception
            throw new InvalidDataException($"The road file is not valid GeoJSON road data: {error.Message}", error);
        }
    }

    // great-circle (haversine) distance, good enough for "which plow is closest"
    public static double DistanceKm(GeoPoint first, GeoPoint second)
    {
        const double toRadians = Math.PI / 180;
        double latitude = (second.Latitude - first.Latitude) * toRadians;
        double longitude = (second.Longitude - first.Longitude) * toRadians;
        double a = Math.Pow(Math.Sin(latitude / 2), 2)
            + Math.Cos(first.Latitude * toRadians) * Math.Cos(second.Latitude * toRadians) * Math.Pow(Math.Sin(longitude / 2), 2);
        return 6371 * 2 * Math.Asin(Math.Sqrt(Math.Clamp(a, 0, 1)));
    }

    // shortest distance from a point to anywhere along the road (not just its corner points).
    // Each piece of road is short, so a flat x/y projection is plenty accurate for finding the spot
    public static double DistanceToRoadKm(RoadSegment road, GeoPoint point)
    {
        double best = double.PositiveInfinity;
        double kmPerLon = 111.32 * Math.Cos(point.Latitude * Math.PI / 180), kmPerLat = 110.57;

        foreach (GeoPoint[] line in road.Lines)
        {
            for (int i = 0; i + 1 < line.Length; i++)
            {
                GeoPoint a = line[i], b = line[i + 1];
                double abX = (b.Longitude - a.Longitude) * kmPerLon, abY = (b.Latitude - a.Latitude) * kmPerLat;
                double apX = (point.Longitude - a.Longitude) * kmPerLon, apY = (point.Latitude - a.Latitude) * kmPerLat;
                double lengthSquared = abX * abX + abY * abY;
                double t = lengthSquared == 0 ? 0 : Math.Clamp((apX * abX + apY * abY) / lengthSquared, 0, 1);
                var closest = new GeoPoint(a.Longitude + (b.Longitude - a.Longitude) * t, a.Latitude + (b.Latitude - a.Latitude) * t);
                best = Math.Min(best, DistanceKm(closest, point));
            }
        }

        return best;
    }

    private static RoadSegment ReadRoad(JsonElement feature)
    {
        JsonElement properties = feature.GetProperty("properties");

        string? Text(string name) =>
            properties.TryGetProperty(name, out JsonElement value) && value.ValueKind != JsonValueKind.Null
                ? value.ToString()
                : null;

        string id = Text("segmentId") ?? Text("ROADSEGMENTID") ?? "";
        if (string.IsNullOrWhiteSpace(id)) throw new InvalidDataException("A road segment is missing its ID.");
        string name = Text("name") ?? Text("STREET") ?? id;

        if (!feature.TryGetProperty("geometry", out JsonElement geometry) || geometry.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"Road {id} has no geometry.");

        JsonElement coordinates = geometry.GetProperty("coordinates");
        JsonElement[] parts = geometry.GetProperty("type").GetString() switch
        {
            "LineString" => [coordinates],
            "MultiLineString" => coordinates.EnumerateArray().ToArray(),
            _ => throw new InvalidDataException($"Road {id} must be a LineString or MultiLineString.")
        };

        GeoPoint[][] lines = parts.Select(ReadLine).ToArray();
        if (lines.Length == 0 || lines.Any(line => line.Length < 2))
            throw new InvalidDataException($"Road {id} needs at least two points per line.");

        DateTimeOffset? lastService = DateTimeOffset.TryParse(Text("lastServiceUtc"), CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal, out DateTimeOffset serviced) ? serviced : null;

        return new RoadSegment(id, name, lines, lastService);
    }

    private static GeoPoint[] ReadLine(JsonElement line) =>
        line.EnumerateArray().Select(point =>
        {
            // every point has to be [longitude, latitude] (a third number for height is allowed)
            if (point.ValueKind != JsonValueKind.Array || point.GetArrayLength() < 2)
                throw new InvalidDataException("Each road point needs a longitude and a latitude.");

            double longitude = point[0].GetDouble();
            double latitude = point[1].GetDouble();
            if (!double.IsFinite(longitude) || !double.IsFinite(latitude)
                || longitude is < -180 or > 180 || latitude is < -90 or > 90)
                throw new InvalidDataException("Road coordinates must be WGS84 longitude/latitude.");
            return new GeoPoint(longitude, latitude);
        }).ToArray();
}
