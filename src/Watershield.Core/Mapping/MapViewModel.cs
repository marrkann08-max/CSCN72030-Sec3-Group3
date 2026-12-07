using Watershield.Core.Operations;
using System.ComponentModel;
using System.Globalization;
using Watershield.Core.Contracts;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;

namespace Watershield.Core.Mapping;

/// <summary>A plow drawn on the map.</summary>
/// <param name="Id">Vehicle ID from the <c>vehicle_id</c> value, or the device ID if the packet has none.</param>
/// <param name="Position">Latest trusted GPS position.</param>
/// <param name="Status">Value of <c>vehicle_status</c>, or <c>UNKNOWN</c>.</param>
public sealed record VehicleMarker(string Id, GeoPoint Position, string Status);

/// <summary>
/// Everything the live map shows, with no WPF code so it can be unit tested: plow positions, the road list
/// (sorted by risk and searchable) and the details for the selected road. <c>LiveMapView</c> draws it.
/// </summary>
/// <remarks>
/// <para>Call <see cref="Update"/> with each <see cref="SystemSnapshot"/> from <see cref="SystemManager.CycleCompleted"/>.</para>
/// <para>Unavailable data: a road with no current risk score (missing, stale, faulty or offline inputs) is listed as
/// "Unavailable" with score "—" and sorted last. If the risk engine kept an older score it is shown separately as
/// historical. Plows only appear when their GPS reading has <see cref="TelemetryQuality.Ok"/> quality.</para>
/// </remarks>
public sealed class MapViewModel : INotifyPropertyChanged
{
    /// <summary>The <see cref="Details"/> text shown before any road is selected.</summary>
    public const string Prompt = "Select a road segment to inspect its conditions.";

    private static readonly Dictionary<string, string> FriendlyNames = new()
    {
        ["road_temperature"] = "Road temperature",
        ["surface_temperature"] = "Surface temperature",
        ["snow_depth"] = "Snow depth",
        ["relative_humidity"] = "Humidity",
        ["road_friction"] = "Road friction",
        ["road_condition"] = "Road condition",
    };

    private string? selectedId;
    private string roadFilter = "";

    /// <summary>Creates the model for a fixed set of roads, usually from <see cref="RoadNetwork.Load"/>.</summary>
    public MapViewModel(RoadSegment[] roads, ResponseTracker? responses = null)
    {
        ArgumentNullException.ThrowIfNull(roads);
        Responses = responses ?? new ResponseTracker();
        Roads = roads;
        VisibleRoads = BuildRoadList();
    }

    /// <summary>All road segments on the map.</summary>
    public RoadSegment[] Roads { get; }
    public ResponseTracker Responses { get; }
    public ResponseTrend? SelectedTrend => selectedId is null ? null : Responses.For(selectedId, Snapshot?.TimestampUtc ?? DateTimeOffset.UtcNow);

    /// <summary>The latest polling snapshot, or <c>null</c> before the first <see cref="Update"/>.</summary>
    public SystemSnapshot? Snapshot { get; private set; }

    /// <summary>Plows with a trusted (Ok) GPS reading in the latest snapshot.</summary>
    public VehicleMarker[] Vehicles { get; private set; } = [];

    /// <summary>Roads matching <see cref="RoadFilter"/>: worst risk first, then by score, unavailable roads last, then by name.</summary>
    public IReadOnlyList<RoadRow> VisibleRoads { get; private set; }

    /// <summary>Details for the selected road, or <c>null</c> until a valid road is selected. Refreshed on every update.</summary>
    public RoadDetails? Selected { get; private set; }

    /// <summary>Plain-text version of the selected road's details (handy for tooltips and screen readers).</summary>
    public string Details { get; private set; } = Prompt;

    /// <summary>Search text; matches street name or segment ID, case-insensitive, ignoring surrounding spaces. Empty shows every road.</summary>
    public string RoadFilter
    {
        get => roadFilter;
        set
        {
            roadFilter = value ?? "";
            VisibleRoads = BuildRoadList();
            Notify(nameof(RoadFilter));
            Notify(nameof(VisibleRoads));
        }
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Applies a new polling snapshot: refreshes plow positions, the road list and the selected road's details.</summary>
    public void Update(SystemSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Snapshot = snapshot;
        Responses.Update(snapshot);

        // only draw positions we trust right now - a stale GPS fix would put the plow in the wrong place
        Vehicles = snapshot.Devices
            .Where(device => device.Quality == TelemetryQuality.Ok && device.LatestPacket is not null)
            .Select(device => ToVehicle(device.LatestPacket!))
            .OfType<VehicleMarker>()
            .ToArray();
        VisibleRoads = BuildRoadList();

        Notify(nameof(Snapshot));
        Notify(nameof(Vehicles));
        Notify(nameof(VisibleRoads));
        RefreshSelection();
    }

    /// <summary>Selects a road by segment ID. An unknown ID leaves the current details as they are.</summary>
    public void Select(string segmentId)
    {
        selectedId = segmentId;
        RefreshSelection();
    }

    /// <summary>The latest risk assessment for a segment, or <c>null</c> if there is none yet.</summary>
    public RiskAssessment? RiskFor(string segmentId) => Snapshot?.Risks.GetValueOrDefault(segmentId);

    private IReadOnlyList<RoadRow> BuildRoadList()
    {
        string search = roadFilter.Trim();
        return Roads
            .Where(road => search.Length == 0
                || road.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || road.Id.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Select(road =>
            {
                RiskAssessment? risk = RiskFor(road.Id);
                int? score = risk?.Score;
                return new RoadRow(road.Id, road.Name, score, risk?.Level, risk?.Level?.ToString() ?? "Unavailable",
                    score?.ToString(CultureInfo.InvariantCulture) ?? "—");
            })
            // worst first, roads with no current score at the bottom
            .OrderByDescending(row => row.Level.HasValue)
            .ThenByDescending(row => row.Level)
            .ThenByDescending(row => row.Score)
            .ThenBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private void RefreshSelection()
    {
        RoadSegment? road = Roads.FirstOrDefault(item => item.Id == selectedId);
        if (road is null) return; // nothing (valid) selected, keep whatever is showing

        RiskAssessment? risk = RiskFor(road.Id);
        Selected = new RoadDetails(
            road,
            risk?.Score,
            risk?.Level,
            risk is { IsAvailable: true } ? $"{risk.Score} · {risk.Level}" : "Unavailable",
            risk is { IsAvailable: false, Historical: { } old }
                ? $"Historical: {old.Score} · {old.Level} at {old.TimestampUtc.ToLocalTime():HH:mm}"
                : null,
            (risk?.ContributingReadings ?? new Dictionary<string, TelemetryValue>())
                .Select(item => new ReadingRow(FriendlyName(item.Key),
                    Convert.ToString(item.Value.Value, CultureInfo.InvariantCulture) ?? "", item.Value.Unit))
                .ToArray(),
            road.LastServiceUtc?.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "No recorded service",
            NearestVehicles(road));

        Details = DescribeAsText(road, risk);
        Notify(nameof(Selected));
        Notify(nameof(Details));
    }

    private NearbyVehicle[] NearestVehicles(RoadSegment road) =>
        Vehicles
            .Select(vehicle => new NearbyVehicle(vehicle.Id, vehicle.Status, RoadNetwork.DistanceToRoadKm(road, vehicle.Position)))
            .OrderBy(vehicle => vehicle.DistanceKm)
            .Take(3)
            .ToArray();

    private string DescribeAsText(RoadSegment road, RiskAssessment? risk)
    {
        var lines = new List<string> { road.Name, $"Segment {road.Id}", "", $"Risk: {risk?.Message ?? "Risk unavailable"}" };
        if (risk is { IsAvailable: false, Historical: { } historical })
            lines.Add($"Historical: {historical.Message} at {historical.TimestampUtc:yyyy-MM-dd HH:mm} UTC");
        foreach (var reading in risk?.ContributingReadings ?? new Dictionary<string, TelemetryValue>())
            lines.Add($"  {reading.Key}: {Convert.ToString(reading.Value.Value, CultureInfo.InvariantCulture)} {reading.Value.Unit}".TrimEnd());

        lines.Add("");
        lines.Add("Last serviced: " + (road.LastServiceUtc?.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture)
            ?? "No recorded service"));
        lines.Add("");
        lines.Add("Nearest vehicles");
        if (Selected!.NearestVehicles.Count == 0) lines.Add("  No current vehicle telemetry");
        lines.AddRange(Selected.NearestVehicles.Select(vehicle =>
            string.Create(CultureInfo.InvariantCulture, $"  {vehicle.Id} · {vehicle.Status} · {vehicle.DistanceKm:F2} km")));
        return string.Join(Environment.NewLine, lines);
    }

    private static string FriendlyName(string key) =>
        FriendlyNames.TryGetValue(key, out string? name) ? name
            : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(key.Replace('_', ' '));

    private static VehicleMarker? ToVehicle(TelemetryPacket packet)
    {
        if (!TryNumber(packet, "latitude", out double latitude) || !TryNumber(packet, "longitude", out double longitude))
            return null;

        string id = packet.Values.TryGetValue("vehicle_id", out var vehicleId) ? vehicleId.Value.ToString()! : packet.DeviceId;
        string status = packet.Values.TryGetValue("vehicle_status", out var vehicleStatus) ? vehicleStatus.Value.ToString()! : "UNKNOWN";
        return new VehicleMarker(id, new GeoPoint(longitude, latitude), status);
    }

    private static bool TryNumber(TelemetryPacket packet, string key, out double number)
    {
        number = packet.Values.TryGetValue(key, out TelemetryValue? value) && value.Value is IConvertible convertible
            ? Convert.ToDouble(convertible, CultureInfo.InvariantCulture)
            : double.NaN;
        return double.IsFinite(number);
    }

    private void Notify(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
