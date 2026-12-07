using System.Globalization;

using Watershield.Core.Contracts;

namespace Watershield.Devices.Keshav;

/// <summary>Replays finite, non-negative snow-depth readings from a CSV scenario in centimetres.</summary>
/// <remarks>Polling is driven by the shared telemetry manager; this device has no timer or physical sensor connection.</remarks>
public sealed class SnowDepthSensor : ISensor
{

    private readonly string? scenarioPath;

    /// <summary>Creates a helper for direct CSV reads. Shared-contract initialization requires a configured scenario path.</summary>
    public SnowDepthSensor() { }

    /// <summary>Creates a simulated sensor for the specified device, road segment and scenario file.</summary>
    /// <param name="deviceId">Nonblank device identifier used in telemetry packets.</param>
    /// <param name="segmentId">Nonblank road segment identifier used by risk evaluation.</param>
    /// <param name="csvPath">CSV path whose first line is skipped and remaining lines contain depths in centimetres.</param>
    /// <exception cref="ArgumentException">An identifier or path is blank.</exception>
    public SnowDepthSensor(string deviceId, string segmentId, string csvPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(segmentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(csvPath);

        DeviceId = deviceId;
        SegmentId = segmentId;
        scenarioPath = csvPath;
    }

    /// <summary>Gets the telemetry device identifier.</summary>
    public string DeviceId { get; } = "snow-depth";
    /// <summary>Gets the road segment associated with this sensor.</summary>
    public string SegmentId { get; } = "";
    /// <summary>Gets the display name.</summary>
    public string Name => "Snow depth sensor";
    /// <summary>Gets the lifecycle status; initialization faults are reported as Fault.</summary>
    public DeviceStatus Status { get; private set; } = DeviceStatus.Offline;

    /// <summary>Reports initialization failures with a UTC timestamp and diagnostic message.</summary>
    public event Action<DeviceEvent>? EventRaised;

    /// <summary>Reloads the configured scenario, resets playback to its first valid row and marks the sensor Online.</summary>
    /// <remarks>Missing/unreadable data or a scenario with no valid readings marks the sensor Fault and raises an event.</remarks>
    public void Initialize()
    {
        if (scenarioPath is null)
        {
            ReportFault("A scenario path is required.");
            return;
        }

        try
        {
            loadedPath = null;
            ReadSnowDepthCm(scenarioPath!);
            nextReadingIndex = 0;
            Status = DeviceStatus.Online;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ReportFault(exception.Message);
        }
    }

    /// <summary>Marks the device Offline without changing its cached playback data.</summary>
    public void Shutdown() => Status = DeviceStatus.Offline;

    /// <summary>Reads the next depth as snow_depth with unit cm, or returns an empty Fault-quality packet when not Online.</summary>
    /// <returns>A packet timestamped in UTC with this device and road segment identifiers.</returns>
    public TelemetryPacket ReadTelemetry()
    {
        var values = new Dictionary<string, TelemetryValue>();
        bool online = Status == DeviceStatus.Online;
        if (online)
        {
            values["snow_depth"] = new(ReadSnowDepthCm(scenarioPath!), "cm");
        }

        return new TelemetryPacket(
            DeviceId, nameof(SnowDepthSensor), SegmentId, DateTimeOffset.UtcNow, values,
            online ? TelemetryQuality.Ok : TelemetryQuality.Fault);
    }

    private void ReportFault(string message)
    {
        Status = DeviceStatus.Fault;
        EventRaised?.Invoke(new DeviceEvent(DeviceId, DateTimeOffset.UtcNow, message));
    }

    private string? loadedPath;
    private List<double> readings = [];
    private int nextReadingIndex;

    /// <summary>Returns the next valid depth, looping to the start after the final valid row.</summary>
    /// <param name="csvPath">CSV file to cache and replay; numeric parsing uses invariant culture.</param>
    /// <returns>A finite, non-negative depth in centimetres.</returns>
    /// <remarks>The first line is skipped without validating its text. Blank, malformed, negative, NaN and infinite values are skipped.
    /// The same full path reuses cached values; initialize again to reload edits at that path. This helper does not change device status.</remarks>
    /// <exception cref="InvalidDataException">No usable data rows remain.</exception>
    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be accessed.</exception>
    public double ReadSnowDepthCm(string csvPath)
    {
        string fullPath = Path.GetFullPath(csvPath);

        if (loadedPath != fullPath)
        {
            var validReadings = new List<double>();

            int rowNumber = 1;
            foreach (string row in File.ReadLines(fullPath).Skip(1))
            {
                rowNumber++;
                if (double.TryParse(row, NumberStyles.Float, CultureInfo.InvariantCulture, out double depth)
                    && double.IsFinite(depth)
                    && depth >= 0)
                {
                    validReadings.Add(depth);
                }
                else EventRaised?.Invoke(new DeviceEvent(DeviceId, DateTimeOffset.UtcNow, $"Skipped invalid snow-depth row {rowNumber}."));
            }

            if (validReadings.Count == 0)
            {
                throw new InvalidDataException("The snow-depth CSV contains no usable readings.");
            }

            readings = validReadings;
            loadedPath = fullPath;
            nextReadingIndex = 0;
        }

        double nextReading = readings[nextReadingIndex];
        nextReadingIndex = (nextReadingIndex + 1) % readings.Count;
        return nextReading;
    }
}
