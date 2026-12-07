using Watershield.Core.Risk;

namespace Watershield.Core.Mapping;

/// <summary>One line in the map's road list.</summary>
/// <param name="Id">Segment ID.</param>
/// <param name="Name">Street name.</param>
/// <param name="Score">Current risk score 0–100, or <c>null</c> when unavailable.</param>
/// <param name="Level">Current risk level, or <c>null</c> when unavailable.</param>
/// <param name="LevelText">"Normal", "Elevated", "High", "Critical" or "Unavailable".</param>
/// <param name="ScoreText">The score as text, or "—" when unavailable.</param>
public sealed record RoadRow(string Id, string Name, int? Score, RiskLevel? Level, string LevelText, string ScoreText);

/// <summary>One line in the selected road's "Conditions" table, e.g. "Road temperature", "-7.5", "°C".</summary>
public sealed record ReadingRow(string Label, string Value, string Unit);

/// <summary>A plow near the selected road, with its distance to the closest point of that road.</summary>
public sealed record NearbyVehicle(string Id, string Status, double DistanceKm);

/// <summary>Everything the details card shows for the selected road.</summary>
/// <param name="Road">The selected segment.</param>
/// <param name="Score">Current score, or <c>null</c> when unavailable.</param>
/// <param name="Level">Current level, or <c>null</c> when unavailable.</param>
/// <param name="RiskText">e.g. "92 · Critical", or "Unavailable".</param>
/// <param name="HistoricalText">The last known score, labelled "Historical: …", shown only while the current risk is unavailable.</param>
/// <param name="Readings">The six readings the risk score was calculated from (empty when unavailable).</param>
/// <param name="LastServiceText">Local last-service time, or "No recorded service".</param>
/// <param name="NearestVehicles">Up to three plows with trusted positions, closest first.</param>
public sealed record RoadDetails(
    RoadSegment Road,
    int? Score,
    RiskLevel? Level,
    string RiskText,
    string? HistoricalText,
    IReadOnlyList<ReadingRow> Readings,
    string LastServiceText,
    IReadOnlyList<NearbyVehicle> NearestVehicles);
