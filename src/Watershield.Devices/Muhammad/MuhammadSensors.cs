using System.Globalization;
using Watershield.Core.Contracts;

namespace Watershield.Devices.Muhammad;

/// <summary>
/// Base class for sensors that replay a looped simulation CSV. It loads the file, skips invalid rows,
/// and builds telemetry packets; each sensor only declares its header and how to parse one row.
/// Also used by teammates' sensors (humidity, friction, road condition, vehicle telemetry).
/// </summary>
/// <remarks>
/// <para>Status: <see cref="DeviceStatus.Offline"/> until <see cref="Initialize"/>, <see cref="DeviceStatus.Online"/> after a
/// successful load or valid reading, <see cref="DeviceStatus.Fault"/> when the file can't be loaded or has no valid row.</para>
/// <para>Fault handling never throws to the caller once initialized:</para>
/// <list type="bullet">
/// <item><description>Missing file, unreadable file or wrong header: <see cref="Initialize"/> sets Fault and raises <see cref="EventRaised"/>.</description></item>
/// <item><description>Invalid row: skipped, an event is raised, and the next row is tried (at most one full pass of the file).</description></item>
/// <item><description>No valid row in the whole file: Status becomes Fault and the packet has <see cref="TelemetryQuality.Fault"/>
/// (the last valid values if there ever were any, otherwise no values).</description></item>
/// </list>
/// <para>Numbers are parsed with the invariant culture (a dot for decimals); NaN and infinity count as invalid.</para>
/// </remarks>
public abstract class CsvWeatherSensor : ISensor
{
    private readonly string csvPath;
    private readonly TimeProvider clock;
    private LoopedCsvDataSource? source;

    /// <summary>Creates the sensor. Nothing is loaded until <see cref="Initialize"/>.</summary>
    /// <param name="deviceId">Unique device ID, e.g. <c>road-temp</c>.</param>
    /// <param name="segmentId">Road segment the readings belong to.</param>
    /// <param name="csvPath">Path to the scenario CSV file.</param>
    /// <param name="clock">Optional clock for reading timestamps; defaults to the system clock.</param>
    /// <exception cref="ArgumentException">Any argument is blank.</exception>
    protected CsvWeatherSensor(string deviceId, string segmentId, string csvPath, TimeProvider? clock)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(segmentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(csvPath);
        DeviceId = deviceId;
        SegmentId = segmentId;
        this.csvPath = csvPath;
        this.clock = clock ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public string DeviceId { get; }

    /// <summary>The road segment this sensor reports for; copied into every packet.</summary>
    public string SegmentId { get; }

    /// <inheritdoc />
    public abstract string Name { get; }

    /// <inheritdoc />
    public DeviceStatus Status { get; private set; } = DeviceStatus.Offline;

    /// <summary>The most recent reading with <see cref="TelemetryQuality.Ok"/>, or <c>null</c> since the last <see cref="Initialize"/>.</summary>
    public TelemetryPacket? LastValidReading { get; private set; }

    /// <summary>Raised when a row is skipped as invalid or the simulation file can't be loaded.</summary>
    public event Action<DeviceEvent>? EventRaised;

    /// <summary>The exact CSV header columns this sensor expects, in order.</summary>
    protected abstract string[] CsvColumns { get; }

    /// <summary>
    /// Loads the CSV file and checks its header. On success the sensor goes Online and replays from the first row;
    /// on failure it goes to Fault and raises an event instead of throwing.
    /// </summary>
    public void Initialize()
    {
        source = null;
        LastValidReading = null;
        try
        {
            source = new LoopedCsvDataSource(csvPath, CsvColumns);
            Status = DeviceStatus.Online;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // missing file / wrong header etc - flag it instead of crashing the app
            Status = DeviceStatus.Fault;
            ReportEvent($"Cannot load simulation data: {ex.Message}");
        }
    }

    /// <summary>
    /// Returns the next valid row as a reading, skipping invalid rows and looping back to the top of the file.
    /// If a full pass finds nothing valid, returns a Fault-quality packet and sets Status to Fault.
    /// </summary>
    /// <exception cref="InvalidOperationException">Called before a successful <see cref="Initialize"/> (or after <see cref="Shutdown"/>).</exception>
    public TelemetryPacket ReadTelemetry()
    {
        if (source is null) throw new InvalidOperationException("Initialize a valid simulation file before polling.");
        // only go around the file once, otherwise a file full of junk would spin forever
        for (int row = 0; row < source.Count; row++)
        {
            var values = ParseRow(source.Next());
            if (values is not null)
            {
                Status = DeviceStatus.Online;
                var reading = CreatePacket(values, TelemetryQuality.Ok);
                LastValidReading = reading;
                return reading;
            }
            ReportEvent("Skipped an invalid simulation row.");
        }
        // nothing usable in the whole file - go to Fault, and hand back the last good
        // reading (marked Fault) if we ever had one so the HMI still has something to show
        Status = DeviceStatus.Fault;
        if (LastValidReading is { } last) return last with { Quality = TelemetryQuality.Fault };
        return CreatePacket(new Dictionary<string, TelemetryValue>(), TelemetryQuality.Fault);
    }

    /// <summary>Releases the file and sets Status to Offline. <see cref="Initialize"/> starts it again from the first row.</summary>
    public void Shutdown()
    {
        source = null;
        Status = DeviceStatus.Offline;
    }

    /// <summary>Turns one CSV row into telemetry values, or returns <c>null</c> if the row is invalid.</summary>
    protected abstract Dictionary<string, TelemetryValue>? ParseRow(string[] fields);

    /// <summary>Parses a finite number using the invariant culture (dot decimals). NaN and infinity return <c>false</c>.</summary>
    protected static bool TryNumber(string value, out double number) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number);

    private TelemetryPacket CreatePacket(IReadOnlyDictionary<string, TelemetryValue> values, TelemetryQuality quality) =>
        new(DeviceId, GetType().Name, SegmentId, clock.GetUtcNow(), values, quality);

    private void ReportEvent(string message) => EventRaised?.Invoke(new DeviceEvent(DeviceId, clock.GetUtcNow(), message));
}

/// <summary>
/// Road temperature sensor. CSV header <c>road_temperature_c</c>; reports <c>road_temperature</c> in °C.
/// Any finite number is valid, including negatives.
/// </summary>
public sealed class RoadTemperatureSensor : CsvWeatherSensor
{
    /// <summary>Creates the sensor for <c>road-temperature.csv</c>.</summary>
    public RoadTemperatureSensor(string deviceId, string segmentId, string csvPath, TimeProvider? clock = null)
        : base(deviceId, segmentId, csvPath, clock) { }

    /// <inheritdoc />
    public override string Name => "Road temperature sensor";

    /// <inheritdoc />
    protected override string[] CsvColumns => ["road_temperature_c"];

    /// <inheritdoc />
    protected override Dictionary<string, TelemetryValue>? ParseRow(string[] fields) =>
        fields.Length != 1 || !TryNumber(fields[0], out double t)
            ? null
            : new() { ["road_temperature"] = new(t, "°C") };
}

/// <summary>
/// Surface (top-layer) temperature sensor. CSV header <c>surface_temperature_c</c>; reports
/// <c>surface_temperature</c> in °C. Any finite number is valid; NaN rows are skipped.
/// </summary>
public sealed class SurfaceTemperatureSensor : CsvWeatherSensor
{
    /// <summary>Creates the sensor for <c>surface-temperature.csv</c>.</summary>
    public SurfaceTemperatureSensor(string deviceId, string segmentId, string csvPath, TimeProvider? clock = null)
        : base(deviceId, segmentId, csvPath, clock) { }

    /// <inheritdoc />
    public override string Name => "Surface temperature sensor";

    /// <inheritdoc />
    protected override string[] CsvColumns => ["surface_temperature_c"];

    /// <inheritdoc />
    protected override Dictionary<string, TelemetryValue>? ParseRow(string[] fields) =>
        fields.Length != 1 || !TryNumber(fields[0], out double t)
            ? null
            : new() { ["surface_temperature"] = new(t, "°C") };
}

/// <summary>
/// Weather station. CSV header <c>air_temperature_c,wind_speed_kmh,precipitation</c>; reports
/// <c>air_temperature</c> (°C), <c>wind_speed</c> (km/h) and <c>precipitation</c> (text).
/// </summary>
/// <remarks>
/// A row is invalid if it doesn't have exactly three fields, the wind speed is negative, or precipitation is not one of
/// <c>none</c>, <c>rain</c>, <c>snow</c> or <c>freezing rain</c> (case-insensitive; reported in lower case).
/// </remarks>
public sealed class WeatherStation : CsvWeatherSensor
{
    /// <summary>Creates the station for <c>weather-station.csv</c>.</summary>
    public WeatherStation(string deviceId, string segmentId, string csvPath, TimeProvider? clock = null)
        : base(deviceId, segmentId, csvPath, clock) { }

    /// <inheritdoc />
    public override string Name => "Weather station";

    /// <inheritdoc />
    protected override string[] CsvColumns => ["air_temperature_c", "wind_speed_kmh", "precipitation"];

    /// <inheritdoc />
    protected override Dictionary<string, TelemetryValue>? ParseRow(string[] fields)
    {
        // wind can't be negative, so treat that as a broken reading
        if (fields.Length != 3 || !TryNumber(fields[0], out double air) || !TryNumber(fields[1], out double wind) || wind < 0)
            return null;

        string precip = fields[2].ToLowerInvariant();
        if (precip is not ("none" or "rain" or "snow" or "freezing rain"))
            return null;

        return new()
        {
            ["air_temperature"] = new(air, "°C"),
            ["wind_speed"] = new(wind, "km/h"),
            ["precipitation"] = new(precip, ""),
        };
    }
}
