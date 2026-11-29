using System.ComponentModel;
using Watershield.Core.Telemetry;

namespace Watershield.Core.Mapping;

public sealed record VehicleMarker(string Id, GeoPoint Position, string Status);

public sealed class MapViewModel : INotifyPropertyChanged
{
    public MapViewModel(RoadSegment[] roads)
    {
        Roads = roads;
    }

    public RoadSegment[] Roads { get; }
    public SystemSnapshot? Snapshot { get; private set; }
    public VehicleMarker[] Vehicles { get; private set; } = [];
    public string Details { get; private set; } = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Update(SystemSnapshot snapshot) => throw new NotImplementedException();

    public void Select(string segmentId) => throw new NotImplementedException();
}
