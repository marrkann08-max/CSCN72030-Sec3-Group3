using System.ComponentModel;
using System.Globalization;
using Watershield.Core.Contracts;
using Watershield.Core.Telemetry;

namespace Watershield.Core.Mapping;

public sealed record VehicleMarker(string Id, GeoPoint Position, string Status);

// everything the map shows, without any WPF in it: where the plows are and the
// text for whichever road the operator clicked
public sealed class MapViewModel : INotifyPropertyChanged
{
    public const string Prompt = "Select a road segment to inspect its conditions.";

    private string? selectedId;

    public MapViewModel(RoadSegment[] roads)
    {
        ArgumentNullException.ThrowIfNull(roads);
        Roads = roads;
    }

    public RoadSegment[] Roads { get; }
    public SystemSnapshot? Snapshot { get; private set; }
    public VehicleMarker[] Vehicles { get; private set; } = [];
    public string Details { get; private set; } = Prompt;
    public IReadOnlyList<RoadRow> VisibleRoads { get; } = [];
    public string RoadFilter { get; set; } = "";
    public RoadDetails? Selected => null;

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Update(SystemSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Snapshot = snapshot;

        // only draw positions we trust right now - a stale GPS fix would put the plow in the wrong place
        Vehicles = snapshot.Devices
            .Where(device => device.Quality == TelemetryQuality.Ok && device.LatestPacket is not null)
            .Select(device => ToVehicle(device.LatestPacket!))
            .OfType<VehicleMarker>()
            .ToArray();

        Notify(nameof(Snapshot));
        Notify(nameof(Vehicles));
        RefreshDetails();
    }

    public void Select(string segmentId)
    {
        selectedId = segmentId;
        RefreshDetails();
    }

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

    private void RefreshDetails()
    {
        RoadSegment? road = Roads.FirstOrDefault(item => item.Id == selectedId);
        if (road is null) return; // nothing (valid) selected, keep whatever is showing

        var risk = Snapshot?.Risks.GetValueOrDefault(road.Id);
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
        if (Vehicles.Length == 0)
        {
            lines.Add("  No current vehicle telemetry");
        }
        else
        {
            // distance to the closest point of the road, not just its middle, so long roads work too
            GeoPoint[] roadPoints = road.Lines.SelectMany(line => line).ToArray();
            lines.AddRange(Vehicles
                .Select(vehicle => (vehicle, km: roadPoints.Min(point => RoadNetwork.DistanceKm(point, vehicle.Position))))
                .OrderBy(item => item.km)
                .Take(3)
                .Select(item => string.Create(CultureInfo.InvariantCulture,
                    $"  {item.vehicle.Id} · {item.vehicle.Status} · {item.km:F2} km")));
        }

        Details = string.Join(Environment.NewLine, lines);
        Notify(nameof(Details));
    }

    private void Notify(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
