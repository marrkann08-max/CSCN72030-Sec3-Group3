using Watershield.Core.Controls;
using Watershield.Core.Contracts;
using Watershield.Devices.Adilbhai;
using Watershield.Devices.Keshav;
using Watershield.Devices.Naitik;
using Watershield.Devices.Prisha;

namespace Watershield.Devices.Muhammad;

/// <summary>
/// Picks the five controllers out of a <see cref="DeviceFactory"/> device set and describes the actions the
/// Controls panel offers for each (added by Keshav during Sprint 2 integration).
/// </summary>
/// <remarks>
/// It reuses the same instances that <c>SystemManager</c> polls, so a confirmed command shows up in the
/// telemetry on the next cycle instead of changing a separate copy of the device.
/// </remarks>
public static class OperatorTargetFactory
{
    /// <summary>Builds the control targets (blade, salt, route, sign, dispatch) from an existing device set.</summary>
    /// <param name="devices">A device set that contains exactly one of each controller, e.g. from <see cref="DeviceFactory.Create"/>.</param>
    public static ControlTarget[] Create(IReadOnlyList<ISensor> devices)
    {
        string[] messages = DeviceFactory.SignMessages;
        return
        [
            new(devices.OfType<SnowplowBladeController>().Single(),
            [new("Raise blade", "SetBlade", "UP", "The blade will move to UP.", "Raise the snowplow blade", false),
             new("Lower blade", "SetBlade", "DOWN", "The blade will move to DOWN.", "Lower the snowplow blade", false)]),
            new(devices.OfType<SaltSpreaderController>().Single(),
            [new("Set salt output", "SetSaltRate", "60", "Enter 0 to 100 % in steps of 5.", "Change salt spreader output")]),
            new(devices.OfType<SnowplowRouteController>().Single(),
            [new("Assign route", "AssignRoute", "R-02", "Available routes: R-01, R-02.", "Assign the selected route to the plow")]),
            new(devices.OfType<VariableWarningSignController>().Single(),
            [new("Activate warning", "SetMessage", "ICY ROAD AHEAD", string.Join(" / ", messages), "Display the selected warning message"),
             new("Clear warning", "Deactivate", null, "The warning sign will be cleared.", "Deactivate the warning sign")]),
            new(devices.OfType<DispatchController>().Single(),
            [new("Dispatch plow", "Dispatch", "R-01", "Destination: R-01 or R-02. The plow must be available.", "Dispatch the plow to the destination"),
             new("Recall plow", "Recall", null, "The plow must be dispatched.", "Recall the plow toward its depot")])
        ];
    }
}
