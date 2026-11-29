using System.IO;
using System.Windows;
using Watershield.App.Controls;
using Watershield.App.Mapping;
using Watershield.Core.Controls;
using Watershield.Devices.Adilbhai;
using Watershield.Devices.Keshav;
using Watershield.Devices.Naitik;
using Watershield.Devices.Prisha;

namespace Watershield.App;

public partial class MainWindow : Window
{
    private LiveMapWindow? liveMap;

    // T38 live map lives in its own window until the shell has a map area
    private void OpenLiveMap_Click(object sender, RoutedEventArgs e)
    {
        if (liveMap is { IsLoaded: true })
        {
            liveMap.Activate();
            return;
        }

        liveMap = new LiveMapWindow { Owner = this };
        liveMap.Show();
    }

    public MainWindow()
    {
        InitializeComponent();
        string scenario = Path.Combine(AppContext.BaseDirectory, "data", "scenarios", "light-snow");
        string[] routes = ["R-01", "R-02"];
        string[] messages = ["ICY ROAD AHEAD", "SLOW DOWN", "SNOW CLEARING IN PROGRESS"];
        ControlTarget[] targets =
        [
            new(new SnowplowBladeController("PLOW-02-blade", "R-01", Path.Combine(scenario, "blade.csv")),
            [new("Raise blade", "SetBlade", "UP", "The blade will move to UP.", "Raise the snowplow blade", false),
             new("Lower blade", "SetBlade", "DOWN", "The blade will move to DOWN.", "Lower the snowplow blade", false)]),
            new(new SaltSpreaderController("PLOW-02-salt", "R-01", Path.Combine(scenario, "salt-spreader.csv")),
            [new("Set salt output", "SetSaltRate", "60", "Enter 0 to 100 % in steps of 5.", "Change salt spreader output")]),
            new(new SnowplowRouteController("PLOW-02-route", "R-01", Path.Combine(scenario, "snowplow-route.csv"), routes),
            [new("Assign route", "AssignRoute", "R-02", "Available routes: R-01, R-02.", "Assign the selected route to the plow")]),
            new(new VariableWarningSignController("SIGN-01", "R-01", Path.Combine(scenario, "warning-sign.csv"), messages),
            [new("Activate warning", "SetMessage", "ICY ROAD AHEAD", string.Join(" / ", messages), "Display the selected warning message"),
             new("Clear warning", "Deactivate", null, "The warning sign will be cleared.", "Deactivate the warning sign")]),
            new(new DispatchController("PLOW-04", Path.Combine(scenario, "dispatch.csv"), routes),
            [new("Dispatch plow", "Dispatch", "R-01", "Destination: R-01 or R-02. The plow must be available.", "Dispatch the plow to the destination"),
             new("Recall plow", "Recall", null, "The plow must be dispatched.", "Recall the plow toward its depot")])
        ];

        foreach (ControlTarget target in targets)
        {
            target.Device.Initialize();
            if (target.Device.Status == Watershield.Core.Contracts.DeviceStatus.Online)
                target.Device.ReadTelemetry();
        }
        Closed += (_, _) =>
        {
            foreach (ControlTarget target in targets) target.Device.Shutdown();
        };

        // The login module supplies the current identity and permission callback when integrated.
        string operatorName = Environment.UserName;
        var controls = new OperatorControls((user, deviceId) =>
            user == operatorName && targets.Any(target => target.Device.DeviceId == deviceId));
        OperatorPanel.Configure(controls, operatorName, targets);
    }
}
