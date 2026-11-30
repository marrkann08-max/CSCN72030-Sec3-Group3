using Watershield.Core.Alarms;
using Watershield.Core.Contracts;
using Watershield.Core.Mapping;
using Watershield.Core.Telemetry;

namespace Watershield.Core.Recommendations;

public sealed record Recommendation(string Description, string? VehicleId = null, string? Destination = null, int? SaltRate = null);

public sealed class RecommendationService
{
    public Recommendation Recommend(Alarm alarm, SystemSnapshot snapshot, IReadOnlyList<RoadSegment> roads)
    {
        if (alarm.Kind != AlarmKind.RoadRisk || !alarm.EvidenceAvailable)
            return new("Restore valid, current telemetry before selecting a road treatment.");
        var road = roads.FirstOrDefault(candidate => candidate.Id == alarm.Source);
        if (road is null || road.Lines.Length == 0 || road.Lines[0].Length == 0)
            return new("Road location is unavailable. Verify the road map before dispatching.");

        var candidates = new List<(string Id, double Distance)>();
        foreach (var device in snapshot.Devices.Where(d => d.Status == DeviceStatus.Online && d.Quality == TelemetryQuality.Ok))
        {
            var values = device.LatestPacket?.Values;
            if (values is null || !values.TryGetValue("vehicle_status", out var state) || state.Value.ToString() != "AVAILABLE"
                || !values.TryGetValue("vehicle_id", out var id) || !values.TryGetValue("latitude", out var latitude)
                || !values.TryGetValue("longitude", out var longitude) || latitude.Value is not double lat
                || longitude.Value is not double lon || !double.IsFinite(lat) || !double.IsFinite(lon)
                || lat is < -90 or > 90 || lon is < -180 or > 180) continue;
            candidates.Add((id.Value.ToString()!, RoadNetwork.DistanceToRoadKm(road, new GeoPoint(lon, lat))));
        }

        if (candidates.Count == 0)
            return new("No available vehicle has a current position. Consider activating a warning sign.");
        var nearest = candidates.OrderBy(c => c.Distance).ThenBy(c => c.Id, StringComparer.Ordinal).First();
        var salt = alarm.Severity == AlarmSeverity.Critical ? 80 : 60;
        return new($"Consider dispatching {nearest.Id} ({nearest.Distance:F2} km away) and setting salt to {salt}%. Dispatcher or Administrator approval is required.",
            nearest.Id, alarm.Source, salt);
    }
}
