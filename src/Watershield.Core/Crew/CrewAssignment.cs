using System.Text.Json;
using Watershield.Core.Security;

namespace Watershield.Core.Crew;

/// <summary>Explicitly associates a crew account with one vehicle, its equipment, and route roads.</summary>
public sealed record CrewAssignment(string Username, string VehicleId, string VehicleDeviceId,
    string RouteId, string RouteDeviceId, string BladeDeviceId, string SaltDeviceId, string[] SegmentIds);

/// <summary>Persists crew assignments separately from credentials using an atomic file replacement.</summary>
public sealed class CrewAssignmentStore(string path)
{
    public CrewAssignment? Find(string username) => Load().SingleOrDefault(a => a.Username == username);

    public void Save(UserSession actor, CrewAssignment assignment, IEnumerable<string> knownSegments)
    {
        if (actor.Role != UserRole.Administrator) throw new UnauthorizedAccessException("Only Administrators can assign field crew.");
        Validate(assignment);
        var known = knownSegments.ToHashSet(StringComparer.Ordinal);
        if (assignment.SegmentIds.Any(id => !known.Contains(id)))
            throw new ArgumentException("Select roads from the current map.");
        var all = Load().Where(a => a.Username != assignment.Username).Append(assignment).ToArray();
        string destination = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, destination, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public void Remove(UserSession actor, string username)
    {
        if (actor.Role != UserRole.Administrator) throw new UnauthorizedAccessException("Only Administrators can assign field crew.");
        var assignment = Find(username);
        if (assignment is null) return;
        string destination = Path.GetFullPath(path);
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(Load().Where(a => a.Username != username).ToArray()));
            File.Move(temporary, destination, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private CrewAssignment[] Load()
    {
        if (!File.Exists(path)) return [];
        try
        {
            var all = JsonSerializer.Deserialize<CrewAssignment[]>(File.ReadAllText(path))
                ?? throw new InvalidDataException("Crew assignments are empty or invalid.");
            foreach (var assignment in all) Validate(assignment);
            if (all.Select(a => a.Username).Distinct(StringComparer.Ordinal).Count() != all.Length)
                throw new InvalidDataException("Crew accounts must have unique assignments.");
            return all;
        }
        catch (Exception error) when (error is JsonException or ArgumentException)
        { throw new InvalidDataException("Crew assignments could not be read. Ask an Administrator to check them.", error); }
    }

    private static void Validate(CrewAssignment? a)
    {
        if (a is null || new[] { a.Username, a.VehicleId, a.VehicleDeviceId, a.RouteId,
            a.RouteDeviceId, a.BladeDeviceId, a.SaltDeviceId }.Any(string.IsNullOrWhiteSpace)
            || a.SegmentIds is null || a.SegmentIds.Length == 0 || a.SegmentIds.Any(string.IsNullOrWhiteSpace)
            || a.SegmentIds.Distinct(StringComparer.Ordinal).Count() != a.SegmentIds.Length
            || new[] { a.VehicleDeviceId, a.RouteDeviceId, a.BladeDeviceId, a.SaltDeviceId }.Distinct().Count() != 4)
            throw new ArgumentException("Choose a crew member, vehicle, route, distinct equipment, and at least one road.");
    }
}
