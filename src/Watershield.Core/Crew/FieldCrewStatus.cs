using System.Globalization;
using Watershield.Core.Alarms;
using Watershield.Core.Contracts;
using Watershield.Core.Mapping;
using Watershield.Core.Security;
using Watershield.Core.Telemetry;

namespace Watershield.Core.Crew;

public sealed record CrewAlarm(string Road, string Severity, string Message);
public sealed record FieldCrewStatus(string Message, string Vehicle, string Route, string VehicleStatus,
    string Blade, string Salt, IReadOnlyList<RoadSegment> Roads, IReadOnlyList<CrewAlarm> Alarms, GeoPoint? Position);

/// <summary>Projects only the signed-in crew member's explicit assignment and current trusted readings.</summary>
public static class FieldCrewStatusMapper
{
    public static FieldCrewStatus Map(UserSession session, CrewAssignment? assignment, SystemSnapshot snapshot,
        IReadOnlyList<RoadSegment> roads, IEnumerable<Alarm> alarms)
    {
        if (session.Role != UserRole.FieldCrew) throw new UnauthorizedAccessException("A Field Crew session is required.");
        FieldCrewStatus Empty(string message) => new(message, "—", "—", "Unavailable", "Unavailable", "Unavailable", [], [], null);
        if (assignment is null || assignment.Username != session.Username) return Empty("No active assignment");
        var selectedRoads = roads.Where(r => assignment.SegmentIds.Contains(r.Id, StringComparer.Ordinal)).ToArray();
        if (selectedRoads.Length != assignment.SegmentIds.Length) return Empty("Assignment unavailable. Ask your dispatcher to review the route.");

        TelemetryPacket? Packet(string id) => snapshot.Devices.FirstOrDefault(d => d.DeviceId == id
            && d.Status == DeviceStatus.Online && d.Quality == TelemetryQuality.Ok
            && d.LatestPacket?.Quality == TelemetryQuality.Ok)?.LatestPacket;
        object? Value(string id, string key) => Packet(id)?.Values.GetValueOrDefault(key)?.Value;
        var observedRoute = Value(assignment.RouteDeviceId, "route_id") as string;
        bool vehicleMatches = Value(assignment.VehicleDeviceId, "vehicle_id") as string == assignment.VehicleId;
        string state = vehicleMatches ? Value(assignment.VehicleDeviceId, "vehicle_status") as string ?? "Unavailable" : "Unavailable";
        string blade = Value(assignment.BladeDeviceId, "blade_state") as string is "UP" ? "UP"
            : Value(assignment.BladeDeviceId, "blade_state") as string is "DOWN" ? "DOWN" : "Unavailable";
        string salt = Value(assignment.SaltDeviceId, "salt_rate") is int rate && rate is >= 0 and <= 100
            ? rate.ToString(CultureInfo.InvariantCulture) + " %" : "Unavailable";
        GeoPoint? position = vehicleMatches
            && Value(assignment.VehicleDeviceId, "latitude") is double lat && double.IsFinite(lat) && lat is >= -90 and <= 90
            && Value(assignment.VehicleDeviceId, "longitude") is double lon && double.IsFinite(lon) && lon is >= -180 and <= 180
            ? new GeoPoint(lon, lat) : null;
        var routeAlarms = alarms.Where(a => a.Kind == AlarmKind.RoadRisk && a.State != AlarmState.Cleared
            && assignment.SegmentIds.Contains(a.Source, StringComparer.Ordinal))
            .OrderByDescending(a => a.Severity).ThenByDescending(a => a.RaisedUtc)
            .Select(a => new CrewAlarm(selectedRoads.Single(r => r.Id == a.Source).Name, a.Severity.ToString(), a.Description)).ToArray();
        string message = observedRoute is null ? "Assigned route; current route feedback unavailable"
            : observedRoute != assignment.RouteId ? "Assigned route; vehicle route feedback differs. Confirm with your dispatcher."
            : "Active assignment";
        return new(message,
            assignment.VehicleId, assignment.RouteId, state, blade, salt, selectedRoads, routeAlarms, position);
    }
}
