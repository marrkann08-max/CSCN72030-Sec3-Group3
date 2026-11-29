using Watershield.Core.Risk;

namespace Watershield.Core.Mapping;

// one line in the map's road list
public sealed record RoadRow(string Id, string Name, int? Score, RiskLevel? Level, string LevelText, string ScoreText);

// one line in the selected road's "Conditions" table
public sealed record ReadingRow(string Label, string Value, string Unit);

public sealed record NearbyVehicle(string Id, string Status, double DistanceKm);

// everything the details card shows for the selected road
public sealed record RoadDetails(
    RoadSegment Road,
    int? Score,
    RiskLevel? Level,
    string RiskText,
    string? HistoricalText,
    IReadOnlyList<ReadingRow> Readings,
    string LastServiceText,
    IReadOnlyList<NearbyVehicle> NearestVehicles);
