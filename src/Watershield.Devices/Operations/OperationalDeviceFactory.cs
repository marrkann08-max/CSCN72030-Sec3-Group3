using System.Globalization;
using Watershield.Core.Contracts;
using Watershield.Core.Mapping;
using Watershield.Core.Operations;
using Watershield.Devices.Adilbhai;
using Watershield.Devices.Keshav;
using Watershield.Devices.Muhammad;
using Watershield.Devices.Naitik;
using Watershield.Devices.Prisha;

namespace Watershield.Devices.Operations;

public sealed record OperationalDeviceSet(ISensor[] Devices, FleetSimulation Fleet);

/// <summary>Expands the team's device classes into per-road observations and a shared six-vehicle simulation.</summary>
public static class OperationalDeviceFactory
{
    public static OperationalDeviceSet Create(string scenario, IReadOnlyList<RoadSegment> roads, string fleetCsv, TimeProvider? clock = null)
    {
        if (roads.Count == 0) throw new ArgumentException("Roads are required.");
        clock ??= TimeProvider.System;
        var seeds = LoadFleet(fleetCsv);
        var fleet = new FleetSimulation(seeds, roads, clock);
        var result = new List<ISensor>();
        string File(string name) => Path.Combine(scenario, name + ".csv");
        for (int i = 0; i < roads.Count; i++)
        {
            string segment = roads[i].Id;
            string Id(string name) => i == 0 ? name : name + "-" + segment;
            ISensor[] sensors = [new RoadTemperatureSensor(Id("road-temp"), segment, File("road-temperature"), clock),
                new SurfaceTemperatureSensor(Id("surface-temp"), segment, File("surface-temperature"), clock),
                new SnowDepthSensor(Id("snow-depth"), segment, File("snow-depth")),
                new HumiditySensor(Id("humidity"), segment, File("humidity")),
                new RoadFrictionSensor(Id("friction"), segment, File("road-friction")),
                new RoadConditionSensor(Id("condition"), segment, File("road-condition"))];
            result.AddRange(sensors.Select(s => (ISensor)new PhasedSensor(s, i)));
            result.Add(new VariableWarningSignController(FleetSimulation.SignId(segment, roads[0].Id), segment,
                File("warning-sign"), DeviceFactory.SignMessages, clock));
        }
        result.Add(new WeatherStation("weather", roads[0].Id, File("weather-station"), clock));
        foreach (var seed in seeds)
        {
            string vehicle = seed.VehicleId;
            result.Add(new FleetSensor(new VehicleTelemetryModule(FleetSimulation.VehicleDeviceId(vehicle), roads[0].Id,
                File("vehicle-telemetry"), clock), fleet, vehicle));
            IActuator[] actuators = [
                new SnowplowBladeController(FleetSimulation.ControllerId("blade", vehicle), roads[0].Id, File("blade")),
                new SaltSpreaderController(FleetSimulation.ControllerId("salt", vehicle), roads[0].Id, File("salt-spreader")),
                new SnowplowRouteController(FleetSimulation.ControllerId("route", vehicle), roads[0].Id, File("snowplow-route"), DeviceFactory.Routes),
                new DispatchController(FleetSimulation.ControllerId("dispatch", vehicle), File("dispatch"), DeviceFactory.Routes.Concat(roads.Select(r => r.Id)), clock)];
            result.AddRange(actuators.Select(a => (ISensor)new FleetActuator(a, fleet, vehicle)));
        }
        return new(result.ToArray(), fleet);
    }

    public static FleetSeed[] LoadFleet(string path)
    {
        var lines = System.IO.File.ReadAllLines(path);
        if (lines.Length < 2 || lines[0] != "vehicle_id,status,depot_longitude,depot_latitude")
            throw new InvalidDataException("Fleet CSV requires vehicle_id,status,depot_longitude,depot_latitude.");
        var seeds = lines.Skip(1).Where(l => !string.IsNullOrWhiteSpace(l)).Select(line =>
        {
            var f = line.Split(',');
            if (f.Length != 4 || string.IsNullOrWhiteSpace(f[0]) || f[1] is not ("AVAILABLE" or "OUT OF SERVICE")
                || !double.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double lon) || !double.IsFinite(lon) || lon is < -180 or > 180
                || !double.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out double lat) || !double.IsFinite(lat) || lat is < -90 or > 90)
                throw new InvalidDataException("Invalid vehicle configuration in fleet CSV.");
            return new FleetSeed(f[0], f[1], new(lon, lat));
        }).ToArray();
        if (seeds.Length < 6 || seeds.Select(s => s.VehicleId).Distinct().Count() != seeds.Length)
            throw new InvalidDataException("Configure at least six uniquely identified vehicles.");
        return seeds;
    }
}

internal sealed class PhasedSensor(ISensor inner, int phase) : ISensor
{
    public string DeviceId => inner.DeviceId;
    public string Name => inner.Name;
    public DeviceStatus Status => inner.Status;
    public event Action<DeviceEvent>? EventRaised { add => inner.EventRaised += value; remove => inner.EventRaised -= value; }
    public void Initialize()
    {
        inner.Initialize();
        if (inner.Status == DeviceStatus.Online) for (int i = 0; i < phase; i++) inner.ReadTelemetry();
    }
    public void Shutdown() => inner.Shutdown();
    public TelemetryPacket ReadTelemetry() => inner.ReadTelemetry();
}

internal class FleetSensor(ISensor inner, FleetSimulation fleet, string vehicle) : ISensor
{
    protected ISensor Inner = inner;
    protected FleetSimulation Fleet = fleet;
    protected string Vehicle = vehicle;
    public string DeviceId => Inner.DeviceId;
    public string Name => Inner.Name + " · " + Vehicle;
    public DeviceStatus Status => Inner.Status;
    public event Action<DeviceEvent>? EventRaised { add => Inner.EventRaised += value; remove => Inner.EventRaised -= value; }
    private GeoPoint? firstGps;
    public void Initialize()
    {
        Inner.Initialize(); firstGps = null;
        if (Inner is VehicleTelemetryModule) Fleet.Reset(Vehicle);
    }
    public void Shutdown() => Inner.Shutdown();
    public TelemetryPacket ReadTelemetry()
    {
        var packet = Inner.ReadTelemetry();
        if (packet.Quality != TelemetryQuality.Ok) return packet;
        var values = packet.Values.ToDictionary(p => p.Key, p => p.Value);
        if (values.GetValueOrDefault("latitude")?.Value is double latitude && values.GetValueOrDefault("longitude")?.Value is double longitude)
        {
            firstGps ??= new(longitude, latitude);
            Fleet.ObserveGps(Vehicle, longitude - firstGps.Longitude, latitude - firstGps.Latitude,
                values.GetValueOrDefault("speed")?.Value is double speed ? speed : 0);
        }
        foreach (string key in new[] { "blade_state", "salt_rate", "route_id" })
            if (values.TryGetValue(key, out var observed)) Fleet.ObserveEquipment(Vehicle, key, observed.Value);
        var state = Fleet.Get(Vehicle);
        values["vehicle_id"] = new(Vehicle, "");
        if (values.ContainsKey("latitude"))
        {
            values["latitude"] = new(state.Position.Latitude, "°"); values["longitude"] = new(state.Position.Longitude, "°");
            values["vehicle_status"] = new(state.Status, ""); values["speed"] = new(state.Speed, "km/h");
        }
        if (values.ContainsKey("blade_state")) values["blade_state"] = new(state.Blade, "");
        if (values.ContainsKey("salt_rate")) values["salt_rate"] = new(state.SaltRate, "%");
        if (values.ContainsKey("route_id")) values["route_id"] = new(state.RouteId, "");
        if (values.ContainsKey("destination_segment"))
        { values["destination_segment"] = new(state.Destination, ""); values["vehicle_status"] = new(state.Status, ""); }
        return packet with { SegmentId = state.Destination, Values = values };
    }
}

internal sealed class FleetActuator(IActuator inner, FleetSimulation fleet, string vehicle) : FleetSensor(inner, fleet, vehicle), IActuator, IOperationalAvailability
{
    public bool CanSelect => Fleet.Get(Vehicle).Status != "OUT OF SERVICE";
    public string AvailabilityReason => CanSelect ? "" : "Out of Service — this vehicle cannot receive commands.";
    public CommandResult Execute(ControlCommand command)
    {
        if (Status != DeviceStatus.Online || command.TargetDeviceId != DeviceId || command.CommandId == Guid.Empty || string.IsNullOrWhiteSpace(command.IssuedBy))
            return new(command.CommandId, CommandOutcome.Rejected, Fleet.Get(Vehicle).Status, "Device must be online and the command must have a valid target and user.");
        string[] allowed = inner switch
        {
            SnowplowBladeController => ["SetBlade"], SaltSpreaderController => ["SetSaltRate"],
            SnowplowRouteController => ["AssignRoute"], DispatchController => ["Dispatch", "Recall"], _ => []
        };
        if (!allowed.Contains(command.Action))
            return new(command.CommandId, CommandOutcome.Rejected, "Unchanged", "This device does not support the selected action.");
        // Validate every action against authoritative shared state before touching any controller.
        bool accepted = Fleet.TryCommand(Vehicle, command.Action, command.Parameter, out string message);
        return new(command.CommandId, accepted ? CommandOutcome.Success : CommandOutcome.Rejected,
            command.Action switch { "SetBlade" => Fleet.Get(Vehicle).Blade, "SetSaltRate" => Fleet.Get(Vehicle).SaltRate.ToString(CultureInfo.InvariantCulture), "AssignRoute" => Fleet.Get(Vehicle).RouteId, _ => Fleet.Get(Vehicle).Status }, message);
    }
}
