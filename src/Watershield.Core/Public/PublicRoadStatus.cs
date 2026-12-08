using Watershield.Core.Contracts;
using Watershield.Core.Mapping;
using Watershield.Core.Telemetry;

namespace Watershield.Core.Public;

/// <summary>A public-safe road summary. Deliberately excludes device and operator identifiers.</summary>
public sealed record PublicRoadStatus(string Road, string Condition,
    DateTimeOffset? LastServiceUtc, string Warning);

public static class PublicRoadStatusMapper
{
    private static readonly HashSet<string> AllowedWarnings = new(StringComparer.Ordinal)
    {
        "ICY ROAD AHEAD", "SLOW DOWN", "SNOW CLEARING IN PROGRESS"
    };

    /// <summary>Uses current trusted observations; missing evidence stays unavailable.</summary>
    public static IReadOnlyList<PublicRoadStatus> Map(IEnumerable<RoadSegment> roads, SystemSnapshot snapshot)
    {
        return roads.Select(road =>
        {
            var packets = snapshot.Devices.Where(d => d.Status == DeviceStatus.Online
                && d.Quality == TelemetryQuality.Ok && d.LatestPacket?.Quality == TelemetryQuality.Ok
                && d.LatestPacket.SegmentId == road.Id).Select(d => d.LatestPacket!).ToArray();
            string condition = "Conditions unavailable";
            if (snapshot.Risks.TryGetValue(road.Id, out var risk) && risk.IsAvailable)
            {
                string? observed = packets.Select(p => p.Values.GetValueOrDefault("road_condition")?.Value)
                    .OfType<string>().FirstOrDefault();
                condition = observed?.ToUpperInvariant() switch
                {
                    "ICE" => "Ice risk",
                    "SNOW" => "Snow-covered",
                    "WET" => "Wet",
                    "DRY" => "Clear",
                    _ => "Conditions unavailable"
                };
                // The SRS ice rule adds 35 points when the observed temperatures/moisture support ice.
                var values = risk.ContributingReadings;
                double? Number(string key) => values.GetValueOrDefault(key)?.Value is double n ? n : null;
                if (observed is "WET" or "SNOW" or "ICE"
                    && Number("surface_temperature") is double surface && surface <= 0
                    && ((Number("road_temperature") is double temperature && temperature <= 0)
                        || (Number("relative_humidity") is double humidity && humidity >= 80)))
                    condition = "Ice risk";
            }
            var warnings = packets.Where(p => p.Values.GetValueOrDefault("sign_active")?.Value is true)
                .Select(p => p.Values.GetValueOrDefault("sign_message")?.Value as string)
                .Where(message => message is not null && AllowedWarnings.Contains(message))
                .Select(message => message switch
                {
                    "ICY ROAD AHEAD" => "Icy road ahead",
                    "SLOW DOWN" => "Slow down",
                    _ => "Snow clearing in progress"
                }).Distinct();
            return new PublicRoadStatus(road.Name, condition, road.LastServiceUtc, string.Join("; ", warnings));
        }).ToArray();
    }
}
