using Watershield.Core.Contracts;
using Watershield.Devices.Adilbhai;
using Watershield.Devices.Keshav;
using Watershield.Devices.Naitik;
using Watershield.Devices.Prisha;

namespace Watershield.Devices.Muhammad;

// one place that builds the whole team's device set (8 sensors + 5 controllers)
// from a scenario folder, so the app and the tests wire things up the same way
public static class DeviceFactory
{
    public static readonly string[] Routes = ["R-01", "R-02"];
    public static readonly string[] SignMessages = ["ICY ROAD AHEAD", "SLOW DOWN", "SNOW CLEARING IN PROGRESS"];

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
}
