using Watershield.Core.Contracts;
using Watershield.Devices.Adilbhai;
using Watershield.Devices.Keshav;
using Watershield.Devices.Naitik;
using Watershield.Devices.Prisha;

namespace Watershield.Devices.Muhammad;

/// <summary>
/// Builds the whole team's device set (8 monitored sensors and 5 controllers) from one scenario folder,
/// so the app and the tests wire devices up the same way.
/// </summary>
/// <remarks>
/// The devices are created but not started: <c>SystemManager.StartAsync</c> calls <c>Initialize()</c> on each one,
/// which loads its CSV file. A missing or malformed file puts only that device into Fault; the rest still start.
/// </remarks>
public static class DeviceFactory
{
    private static readonly string[] RequiredFiles =
    [
        "road-temperature.csv", "surface-temperature.csv", "weather-station.csv", "snow-depth.csv",
        "humidity.csv", "road-friction.csv", "road-condition.csv", "vehicle-telemetry.csv",
        "blade.csv", "salt-spreader.csv", "snowplow-route.csv", "warning-sign.csv", "dispatch.csv"
    ];
    private static readonly IReadOnlyDictionary<string, string> ScenarioFilesByDevice = new Dictionary<string, string>
    {
        ["road-temp"] = "road-temperature.csv", ["surface-temp"] = "surface-temperature.csv",
        ["weather"] = "weather-station.csv", ["snow-depth"] = "snow-depth.csv",
        ["humidity"] = "humidity.csv", ["friction"] = "road-friction.csv",
        ["condition"] = "road-condition.csv", ["vehicle"] = "vehicle-telemetry.csv",
        ["blade"] = "blade.csv", ["salt"] = "salt-spreader.csv",
        ["route"] = "snowplow-route.csv", ["sign"] = "warning-sign.csv",
        ["dispatch"] = "dispatch.csv"
    };

    /// <summary>The predefined plow routes accepted by the route controller (and offered as dispatch destinations).</summary>
    public static readonly string[] Routes = ["R-01", "R-02"];

    /// <summary>The approved preset messages for the variable warning sign.</summary>
    public static readonly string[] SignMessages = ["ICY ROAD AHEAD", "SLOW DOWN", "SNOW CLEARING IN PROGRESS"];

    /// <summary>Creates all 13 devices, each reading its own CSV file from <paramref name="scenarioFolder"/>.</summary>
    /// <param name="scenarioFolder">Folder holding the scenario CSVs, e.g. <c>data/scenarios/light-snow</c>.</param>
    /// <param name="segmentId">Road segment the simulated sensors and controllers report for. The app uses the first road in the map file.</param>
    /// <param name="dispatchDestinations">Extra segment IDs the dispatch controller may send a plow to. <see cref="Routes"/> are always allowed; defaults to <paramref name="segmentId"/>.</param>
    /// <returns>
    /// In order: road-temp, surface-temp, weather, snow-depth, humidity, friction, condition, vehicle (sensors),
    /// then blade, salt, route, sign, dispatch (controllers, which implement <c>IActuator</c>).
    /// </returns>
    /// <exception cref="ArgumentException">The folder or segment ID is blank.</exception>
    public static ISensor[] Create(string scenarioFolder, string segmentId, IEnumerable<string>? dispatchDestinations = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scenarioFolder);
        ArgumentException.ThrowIfNullOrWhiteSpace(segmentId);

        string File(string name) => Path.Combine(scenarioFolder, name);
        string[] destinations = Routes.Concat(dispatchDestinations ?? [segmentId]).Distinct().ToArray();

        return
        [
            // monitored devices
            new RoadTemperatureSensor("road-temp", segmentId, File("road-temperature.csv")),
            new SurfaceTemperatureSensor("surface-temp", segmentId, File("surface-temperature.csv")),
            new WeatherStation("weather", segmentId, File("weather-station.csv")),
            new SnowDepthSensor("snow-depth", segmentId, File("snow-depth.csv")),
            new HumiditySensor("humidity", segmentId, File("humidity.csv")),
            new RoadFrictionSensor("friction", segmentId, File("road-friction.csv")),
            new RoadConditionSensor("condition", segmentId, File("road-condition.csv")),
            new VehicleTelemetryModule("vehicle", segmentId, File("vehicle-telemetry.csv")),

            // controllers
            new SnowplowBladeController("blade", segmentId, File("blade.csv")),
            new SaltSpreaderController("salt", segmentId, File("salt-spreader.csv")),
            new SnowplowRouteController("route", segmentId, File("snowplow-route.csv"), Routes),
            new VariableWarningSignController("sign", segmentId, File("warning-sign.csv"), SignMessages),
            new DispatchController("dispatch", File("dispatch.csv"), destinations),
        ];
    }

    /// <summary>Verifies that every required scenario file and CSV header can initialize before switching active devices.</summary>
    public static void ValidateScenario(string scenarioFolder, string segmentId, IEnumerable<string>? dispatchDestinations = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scenarioFolder);
        foreach (string filename in RequiredFiles)
        {
            string path = Path.Combine(scenarioFolder, filename);
            if (!File.Exists(path)) throw new FileNotFoundException($"Required scenario file is missing: {path}", path);
        }

        ISensor[] devices = Create(scenarioFolder, segmentId, dispatchDestinations);
        var problems = new Dictionary<string, List<string>>();
        try
        {
            foreach (ISensor device in devices)
            {
                device.EventRaised += item =>
                {
                    if (!problems.TryGetValue(device.DeviceId, out List<string>? messages))
                        problems[device.DeviceId] = messages = [];
                    messages.Add(item.Message);
                };
                device.Initialize();
            }
            if (devices.Any(device => device.Status == DeviceStatus.Fault))
            {
                string[] details = devices.Where(device => device.Status == DeviceStatus.Fault)
                    .Select(device => $"{Path.Combine(scenarioFolder, ScenarioFilesByDevice[device.DeviceId])}: "
                        + (problems.TryGetValue(device.DeviceId, out List<string>? messages)
                            ? string.Join("; ", messages) : "device could not initialize"))
                    .ToArray();
                throw new InvalidDataException(string.Join(Environment.NewLine, details));
            }
        }
        finally
        {
            foreach (ISensor device in devices) device.Shutdown();
        }
    }
}
