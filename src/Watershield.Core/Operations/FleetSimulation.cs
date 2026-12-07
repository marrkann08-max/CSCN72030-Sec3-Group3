using Watershield.Core.Mapping;

namespace Watershield.Core.Operations;

public sealed record FleetSeed(string VehicleId, string Status, GeoPoint Depot);
public sealed record FleetStatus(string VehicleId, string Status, string RouteId, string Destination,
    GeoPoint Position, string Blade, int SaltRate, double Speed = 0);
public sealed record RoadService(string SegmentId, string VehicleId, DateTimeOffset TimestampUtc);

/// <summary>One authoritative simulated vehicle state shared by dispatch, equipment and GPS.</summary>
public sealed class FleetSimulation
{
    private sealed class Vehicle(FleetSeed seed)
    {
        public FleetStatus State = new(seed.VehicleId, seed.Status, "R-01", "", seed.Depot, "UP", 0);
        public GeoPoint Depot = seed.Depot;
        public GeoPoint[] Path = [];
        public DateTimeOffset Started;
        public bool Serviced;
        public bool TreatmentObserved;
        public bool HasMotionCommand;
        public HashSet<string> Commanded = new();
        public FleetSeed Seed = seed;
    }
    private readonly Dictionary<string, Vehicle> vehicles;
    private readonly Dictionary<string, RoadSegment> roads;
    private readonly TimeProvider clock;
    public static string ControllerId(string kind, string vehicle) => vehicle == "PLOW-04" ? kind : kind + "-" + vehicle;
    public static string VehicleDeviceId(string vehicle) => vehicle == "PLOW-04" ? "vehicle" : "vehicle-" + vehicle;
    public static string SignId(string segment, string firstSegment) => segment == firstSegment ? "sign" : "sign-" + segment;
    public FleetSimulation(IEnumerable<FleetSeed> seeds, IEnumerable<RoadSegment> roads, TimeProvider? clock = null)
    {
        this.clock = clock ?? TimeProvider.System;
        this.roads = roads.ToDictionary(r => r.Id);
        vehicles = seeds.ToDictionary(s => s.VehicleId, s => new Vehicle(s));
        if (vehicles.Count == 0 || this.roads.Count == 0 || vehicles.Values.Any(v => v.State.Status is not ("AVAILABLE" or "OUT OF SERVICE")))
            throw new ArgumentException("Configure vehicles with Available or Out of Service status and valid roads.");
    }
    public event Action<RoadService>? Serviced;
    public void Reset(string id)
    {
        var v = vehicles[id];
        v.State = new(id, v.Seed.Status, "R-01", "", v.Depot, "UP", 0);
        v.Path = []; v.Serviced = false; v.TreatmentObserved = false; v.HasMotionCommand = false; v.Commanded.Clear();
    }
    public void ObserveGps(string id, double offsetLongitude, double offsetLatitude, double speed)
    {
        var v = vehicles[id];
        if (v.HasMotionCommand || v.State.Status == "OUT OF SERVICE") return;
        var point = new GeoPoint(v.Depot.Longitude + offsetLongitude, v.Depot.Latitude + offsetLatitude);
        if (double.IsFinite(point.Longitude) && double.IsFinite(point.Latitude) && point.Longitude is >= -180 and <= 180 && point.Latitude is >= -90 and <= 90)
            v.State = v.State with { Position = point, Speed = speed };
    }
    public void ObserveEquipment(string id, string kind, object value)
    {
        var v = vehicles[id];
        if (kind == "blade_state" && !v.Commanded.Contains("SetBlade") && value is string blade && blade is "UP" or "DOWN")
            v.State = v.State with { Blade = blade };
        if (kind == "salt_rate" && !v.Commanded.Contains("SetSaltRate") && value is int rate && rate is >= 0 and <= 100)
            v.State = v.State with { SaltRate = rate };
        if (kind == "route_id" && !v.Commanded.Contains("AssignRoute") && value is string route && route is "R-01" or "R-02")
            v.State = v.State with { RouteId = route };
    }
    public IReadOnlyList<FleetStatus> Vehicles => vehicles.Keys.Select(Get).ToArray();
    public string[] RouteSegments(string route) => roads.Keys.Where((_, i) => (i % 2 == 0) == (route == "R-01")).ToArray();
    public FleetStatus Get(string id)
    {
        var v = vehicles[id];
        if (v.State.Status is not ("DISPATCHED" or "RETURNING") || v.Path.Length == 0) return v.State;
        double progress = Math.Clamp((clock.GetUtcNow() - v.Started).TotalSeconds / 20, 0, 1);
        double index = progress * (v.Path.Length - 1);
        int left = Math.Min((int)index, v.Path.Length - 1), right = Math.Min(left + 1, v.Path.Length - 1);
        double fraction = index - left;
        var position = new GeoPoint(v.Path[left].Longitude + (v.Path[right].Longitude - v.Path[left].Longitude) * fraction,
            v.Path[left].Latitude + (v.Path[right].Latitude - v.Path[left].Latitude) * fraction);
        if (v.State.Status == "DISPATCHED" && index >= 1 && progress < 1 && (v.State.Blade == "DOWN" || v.State.SaltRate > 0))
            v.TreatmentObserved = true;
        double speed = progress >= 1 ? 0 : v.Path.Zip(v.Path.Skip(1), RoadNetwork.DistanceKm).Sum() * 180;
        v.State = v.State with { Position = position, Speed = speed };
        if (progress >= 1 && v.State.Status == "RETURNING")
            v.State = v.State with { Status = "AVAILABLE", Destination = "", Position = v.Depot, Speed = 0 };
        else if (progress >= 1 && !v.Serviced && v.TreatmentObserved)
        {
            v.Serviced = true;
            Serviced?.Invoke(new(v.State.Destination, id, clock.GetUtcNow()));
        }
        return v.State;
    }
    public bool TryCommand(string id, string action, string? value, out string message)
    {
        var v = vehicles[id]; Get(id);
        message = "Command rejected.";
        if (v.State.Status == "OUT OF SERVICE") { message = "Vehicle is Out of Service."; return false; }
        switch (action)
        {
            case "Dispatch":
                if (v.State.Status != "AVAILABLE") { message = "Vehicle must be Available."; return false; }
                string? destination = value is "R-01" or "R-02" ? RouteSegments(value).FirstOrDefault() : value;
                if (destination is null || !roads.TryGetValue(destination, out var road)) { message = "Select a known road or route."; return false; }
                string route = RouteSegments("R-01").Contains(destination) ? "R-01" : "R-02";
                v.Path = new[] { v.State.Position }.Concat(road.Lines.SelectMany(l => l)).ToArray();
                v.Started = clock.GetUtcNow(); v.Serviced = false; v.TreatmentObserved = false; v.HasMotionCommand = true; v.Commanded.Add("AssignRoute");
                v.State = v.State with { Status = "DISPATCHED", RouteId = route, Destination = destination };
                break;
            case "Recall":
                if (v.State.Status != "DISPATCHED") { message = "Recall requires a Dispatched vehicle."; return false; }
                v.Path = [v.State.Position, v.Depot]; v.Started = clock.GetUtcNow();
                v.State = v.State with { Status = "RETURNING" };
                break;
            case "AssignRoute":
                if (value is not ("R-01" or "R-02")) { message = "Choose R-01 or R-02."; return false; }
                if (v.State.Status != "AVAILABLE") { message = "Recall the vehicle before changing its route."; return false; }
                v.State = v.State with { RouteId = value }; break;
            case "SetBlade":
                if (value is not ("UP" or "DOWN")) return false;
                v.State = v.State with { Blade = value }; break;
            case "SetSaltRate":
                if (!int.TryParse(value, out int rate) || rate < 0 || rate > 100 || rate % 5 != 0) return false;
                v.State = v.State with { SaltRate = rate }; break;
            default: return false;
        }
        v.Commanded.Add(action);
        message = "Vehicle state updated."; return true;
    }
}
