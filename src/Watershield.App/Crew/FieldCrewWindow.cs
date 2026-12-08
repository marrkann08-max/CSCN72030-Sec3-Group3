using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using Watershield.Core.Crew;

namespace Watershield.App.Crew;

/// <summary>Read-only route and equipment display; no command or alarm-acknowledgement actions.</summary>
public sealed class FieldCrewWindow : Window
{
    private readonly TextBlock heading = new() { FontSize = 28, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock summary = new() { FontSize = 18, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 16) };
    private readonly TextBlock routeLabel = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8) };
    private readonly TextBlock alarmSummary = new() { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 8) };
    private readonly Canvas map = new() { Height = 240, Background = Brushes.White, ClipToBounds = true };
    private readonly DataGrid alarms = new() { IsReadOnly = true, AutoGenerateColumns = false,
        CanUserAddRows = false, CanUserDeleteRows = false, HeadersVisibility = DataGridHeadersVisibility.Column,
        MaxHeight = 180 };
    private FieldCrewStatus? latest;

    public FieldCrewWindow()
    {
        Watershield.App.Presentation.WindowAppearance.Apply(this);
        Title = "WATERSHIELD — My route"; Width = 1000; Height = 760; MinWidth = 720; MinHeight = 520;
        FontSize = 16; Background = new SolidColorBrush(Color.FromRgb(243, 246, 250));
        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock { Text = "WATERSHIELD · Field Crew", FontWeight = FontWeights.Bold });
        panel.Children.Add(new TextBlock { Text = "Simulated data — prototype. Read-only assignment view.", Margin = new Thickness(0, 6, 0, 16) });
        panel.Children.Add(heading); panel.Children.Add(summary);
        panel.Children.Add(new TextBlock { Text = "Alarms along your route", FontSize = 20, FontWeight = FontWeights.SemiBold });
        panel.Children.Add(alarmSummary);
        foreach (var (label, property) in new[] { ("Road", "Road"), ("Severity", "Severity"), ("Message", "Message") })
            alarms.Columns.Add(new DataGridTextColumn { Header = label, Binding = new Binding(property),
                Width = new DataGridLength(property == "Message" ? 3 : 1, DataGridLengthUnitType.Star) });
        panel.Children.Add(alarms);
        panel.Children.Add(new TextBlock { Text = "Assigned route map", FontSize = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 16, 0, 0) });
        panel.Children.Add(routeLabel); panel.Children.Add(map);
        panel.Children.Add(new TextBlock { Text = "Blue lines: assigned roads. Green dot: current trusted vehicle position when inside the map.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        map.SizeChanged += (_, _) => DrawRoute();
        Unavailable("No active assignment");
    }

    public void Update(FieldCrewStatus status)
    {
        latest = status;
        heading.Text = status.Message;
        summary.Text = status.Roads.Count == 0 ? "Contact your dispatcher for an assignment."
            : $"Vehicle {status.Vehicle} · Route {status.Route}\nStatus: {status.VehicleStatus} · Blade: {status.Blade} · Salt: {status.Salt}";
        alarms.ItemsSource = status.Alarms;
        alarmSummary.Text = status.Roads.Count == 0 ? "No assigned route to check."
            : status.Alarms.Count == 0 ? "No active road alarms on your route."
            : status.Alarms[0].Severity + ": " + status.Alarms[0].Road + " — " + status.Alarms[0].Message;
        routeLabel.Text = string.Join(", ", status.Roads.Select(r => r.Name));
        DrawRoute();
    }

    public void Unavailable(string message)
    {
        latest = null; heading.Text = message;
        summary.Text = message == "No active assignment" ? "Contact your dispatcher for an assignment."
            : "Waiting for current assignment and equipment readings.";
        alarms.ItemsSource = null; alarmSummary.Text = "Route alarms unavailable."; routeLabel.Text = ""; map.Children.Clear();
    }

    private void DrawRoute()
    {
        map.Children.Clear();
        var points = latest?.Roads.SelectMany(r => r.Lines).SelectMany(line => line).ToArray();
        if (points is null || points.Length == 0 || map.ActualWidth <= 0) return;
        double minX = points.Min(p => p.Longitude), maxX = points.Max(p => p.Longitude);
        double minY = points.Min(p => p.Latitude), maxY = points.Max(p => p.Latitude);
        double latitudeScale = Math.Cos((minY + maxY) * Math.PI / 360);
        double width = Math.Max((maxX - minX) * latitudeScale, 0.00001), height = Math.Max(maxY - minY, 0.00001);
        double scale = Math.Min((map.ActualWidth - 40) / width, (map.Height - 40) / height);
        Point Convert(double lon, double lat) => new(20 + (map.ActualWidth - 40 - width * scale) / 2 + (lon - minX) * latitudeScale * scale,
            20 + (map.Height - 40 - height * scale) / 2 + (maxY - lat) * scale);
        foreach (var line in latest!.Roads.SelectMany(r => r.Lines))
            map.Children.Add(new Polyline { Points = new PointCollection(line.Select(p => Convert(p.Longitude, p.Latitude))),
                Stroke = Brushes.SteelBlue, StrokeThickness = 5 });
        if (latest.Position is { } position && position.Longitude >= minX && position.Longitude <= maxX
            && position.Latitude >= minY && position.Latitude <= maxY)
        {
            var point = Convert(position.Longitude, position.Latitude);
            var dot = new Ellipse { Width = 12, Height = 12, Fill = Brushes.SeaGreen, Stroke = Brushes.White, StrokeThickness = 2 };
            Canvas.SetLeft(dot, point.X - 6); Canvas.SetTop(dot, point.Y - 6); map.Children.Add(dot);
        }
    }
}
