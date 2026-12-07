using System.Text.Json;
using Watershield.Core.History;
using Watershield.Core.Mapping;

namespace Watershield.Core.Operations;

/// <summary>Restores real simulated service events from SQLite and exports only public-safe service times.</summary>
public sealed class RoadServiceLedger
{
    private readonly Dictionary<string, DateTimeOffset> times = new();
    private readonly EventLogger logger;
    private readonly string publicPath;
    public RoadServiceLedger(IEventRepository repository, EventLogger logger, string publicPath)
    {
        this.logger = logger; this.publicPath = publicPath;
        repository.Visit(new(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, Type: "Service"), item =>
        {
            if (!times.TryGetValue(item.Source, out var old) || item.TimestampUtc > old) times[item.Source] = item.TimestampUtc;
        });
    }
    public void Record(RoadService service)
    {
        times[service.SegmentId] = service.TimestampUtc;
        logger.Log(service.SegmentId, "Service", "Info", "Simulation", "Road treatment pass completed", service, service.TimestampUtc);
        string temporary = publicPath + ".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(publicPath))!);
        File.WriteAllText(temporary, JsonSerializer.Serialize(times));
        File.Move(temporary, publicPath, true);
    }
    public void Apply(RoadSegment[] roads) => ApplyTimes(roads, times);
    public static void ApplyPublicTimes(RoadSegment[] roads, string path)
    {
        if (!File.Exists(path)) return;
        var data = JsonSerializer.Deserialize<Dictionary<string, DateTimeOffset>>(File.ReadAllText(path))
            ?? throw new InvalidDataException("Service times are unavailable.");
        ApplyTimes(roads, data);
    }
    private static void ApplyTimes(RoadSegment[] roads, IReadOnlyDictionary<string, DateTimeOffset> data)
    {
        for (int i = 0; i < roads.Length; i++)
            if (data.TryGetValue(roads[i].Id, out var time)) roads[i] = roads[i] with { LastServiceUtc = time };
    }
}
