using Watershield.Core.Operations;
using System.Windows;
using System.Windows.Controls;
using Watershield.Core.Contracts;
using Watershield.Core.Crew;
using Watershield.Core.History;
using Watershield.Core.Mapping;
using Watershield.Core.Security;
using Watershield.Core.Telemetry;

namespace Watershield.App.Crew;

/// <summary>Administrator setup for explicit crew/equipment bindings for the configured vehicle fleet.</summary>
public sealed class CrewAssignmentWindow : Window
{
    public CrewAssignmentWindow(AuthService auth, IEventRepository repository, EventLogger logger,
        CrewAssignmentStore store, IReadOnlyList<RoadSegment> network, Func<SystemSnapshot?> getSnapshot, FleetSimulation? fleet = null)
    {
        auth.Require(Permission.ManageUsers);
        Watershield.App.Presentation.WindowAppearance.Apply(this);
        Title = "WATERSHIELD — Assign field crew"; Width = 650; Height = 780; MinWidth = 520; MinHeight = 500; FontSize = 16;
        var form = new StackPanel { Margin = new Thickness(24) };
        form.Children.Add(new TextBlock { Text = "Assign field crew", FontSize = 26, FontWeight = FontWeights.SemiBold });
        form.Children.Add(new TextBlock { Text = "Choose an existing Field Crew account, current vehicle/equipment and the roads that form this route.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 12) });
        var username = new TextBox(); Add("Crew username", username);
        var snapshot = getSnapshot();
        var trusted = snapshot?.Devices.Where(Trusted).ToArray() ?? [];
        ComboBox Select(string label, string key)
        {
            var select = new ComboBox { ItemsSource = trusted.Where(d => d.LatestPacket!.Values.ContainsKey(key) && (key != "vehicle_id" || d.LatestPacket.Values.ContainsKey("latitude"))).ToArray(),
                DisplayMemberPath = "Name", SelectedIndex = 0, MinHeight = 30 };
            Add(label, select); return select;
        }
        var vehicle = Select("Vehicle", "vehicle_id");
        var route = Select("Route controller", "route_id");
        var assignedRoute = new ComboBox { ItemsSource = Watershield.Devices.Muhammad.DeviceFactory.Routes, SelectedIndex = 0, MinHeight = 30 };
        Add("Assigned route", assignedRoute);
        var blade = Select("Blade controller for this vehicle", "blade_state");
        var salt = Select("Salt controller for this vehicle", "salt_rate");
        var routeDescription = new TextBlock { TextWrapping = TextWrapping.Wrap };
        Add("Current controller feedback (may differ from the assignment)", routeDescription);
        void DescribeRoute() => routeDescription.Text = (route.SelectedItem as DeviceSnapshot)?.LatestPacket?.Values
            .GetValueOrDefault("route_id")?.Value.ToString() ?? "Current route unavailable";
        route.SelectionChanged += (_, _) => DescribeRoute(); DescribeRoute();
        var roads = new ListBox { ItemsSource = network, DisplayMemberPath = "Name", SelectionMode = SelectionMode.Multiple, Height = 160 };
        Add(fleet is null ? "Route roads (select one or more)" : "Predefined route roads", roads);
        if (fleet is not null)
        {
            void SelectRoads()
            {
                roads.SelectedItems.Clear();
                foreach (var road in network.Where(r => fleet.RouteSegments((string)assignedRoute.SelectedItem).Contains(r.Id))) roads.SelectedItems.Add(road);
            }
            assignedRoute.SelectionChanged += (_, _) => SelectRoads(); SelectRoads();
            roads.IsHitTestVisible = false; roads.Focusable = false;
        }
        void MatchEquipment()
        {
            string? selectedId = (vehicle.SelectedItem as DeviceSnapshot)?.LatestPacket?.Values.GetValueOrDefault("vehicle_id")?.Value.ToString();
            foreach (var picker in new[] { route, blade, salt })
                picker.SelectedItem = picker.Items.OfType<DeviceSnapshot>().FirstOrDefault(d => d.LatestPacket?.Values.GetValueOrDefault("vehicle_id")?.Value.ToString() == selectedId);
        }
        vehicle.SelectionChanged += (_, _) => MatchEquipment(); MatchEquipment();
        var feedback = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 8) };
        var save = new Button { Content = "Save assignment", Padding = new Thickness(12, 8, 12, 8) };
        var remove = new Button { Content = "Remove this crew member’s assignment", Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 8, 0, 0) };
        form.Children.Add(feedback); form.Children.Add(save); form.Children.Add(remove);
        Content = new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        save.Click += (_, _) =>
        {
            try
            {
                auth.Require(Permission.ManageUsers);
                string crew = username.Text.Trim();
                if (repository.FindUser(crew)?.Role != UserRole.FieldCrew.ToString())
                    throw new ArgumentException("Create or choose an existing Field Crew account first.");
                var current = getSnapshot() ?? throw new InvalidOperationException("Wait for current readings.");
                DeviceSnapshot Current(ComboBox selected)
                {
                    string? id = (selected.SelectedItem as DeviceSnapshot)?.DeviceId;
                    return current.Devices.SingleOrDefault(d => d.DeviceId == id && Trusted(d))
                        ?? throw new InvalidOperationException("Selected equipment is unavailable. Wait for valid readings.");
                }
                var v = Current(vehicle); var r = Current(route); var b = Current(blade); var s = Current(salt);
                string Text(DeviceSnapshot d, string key) => d.LatestPacket!.Values.GetValueOrDefault(key)?.Value.ToString()
                    ?? throw new InvalidOperationException("Selected equipment has no current value.");
                string chosenVehicle = Text(v, "vehicle_id");
                foreach (var equipment in new[] { r, b, s })
                    if (equipment.LatestPacket!.Values.TryGetValue("vehicle_id", out var equipmentVehicle) && equipmentVehicle.Value.ToString() != chosenVehicle)
                        throw new ArgumentException("Choose route, blade and salt equipment belonging to the selected vehicle.");
                var assignment = new CrewAssignment(crew, Text(v, "vehicle_id"), v.DeviceId, (string)assignedRoute.SelectedItem,
                    r.DeviceId, b.DeviceId, s.DeviceId, roads.SelectedItems.Cast<RoadSegment>().Select(road => road.Id).ToArray());
                store.Save(auth.Current!, assignment, network.Select(road => road.Id));
                bool logged = logger.Log("Crew assignments", "Audit", "Info", auth.Current!.Username, "Field crew assignment saved", assignment);
                feedback.Text = logged ? "Assignment saved. It will appear for this crew member on the next reading."
                    : "Assignment saved, but the audit queue did not accept the event. Check logging status.";
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException or System.IO.IOException or UnauthorizedAccessException)
            { feedback.Text = error.Message; }
        };
        remove.Click += (_, _) =>
        {
            try
            {
                auth.Require(Permission.ManageUsers);
                string crew = username.Text.Trim();
                if (string.IsNullOrWhiteSpace(crew)) throw new ArgumentException("Enter the crew username.");
                store.Remove(auth.Current!, crew);
                bool logged = logger.Log("Crew assignments", "Audit", "Info", auth.Current!.Username, "Field crew assignment removed", new { Username = crew });
                feedback.Text = logged ? "Assignment removed." : "Assignment removed, but audit logging is unavailable.";
            }
            catch (Exception error) when (error is ArgumentException or System.IO.IOException or UnauthorizedAccessException)
            { feedback.Text = error.Message; }
        };

        void Add(string label, UIElement control)
        {
            form.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 8, 0, 4) }); form.Children.Add(control);
        }
    }

    private static bool Trusted(DeviceSnapshot device) => device.Status == DeviceStatus.Online
        && device.Quality == TelemetryQuality.Ok && device.LatestPacket?.Quality == TelemetryQuality.Ok;
}
