using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Watershield.Core.Mapping;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;

namespace Watershield.App.Mapping;

// reusable map control: roads coloured by risk, a dot where sensors report for a road,
// plow labels at their GPS position, and a details panel for the clicked road.
// Prisha's shell can drop this straight into its map area.
public sealed class LiveMapView : Grid
{
    private const double CanvasWidth = 900, CanvasHeight = 500, Edge = 30;

    private static readonly (string Label, Brush Colour)[] Legend =
    [
        ("Normal", Brushes.ForestGreen), ("Elevated", Brushes.DarkGoldenrod), ("High", Brushes.DarkOrange),
        ("Critical", Brushes.Firebrick), ("Unavailable", Brushes.Gray),
    ];

    private readonly Canvas canvas = new()
    {
        Width = CanvasWidth, Height = CanvasHeight, Background = Brushes.WhiteSmoke, ClipToBounds = true,
    };

    private readonly MapViewModel model;
    private readonly double minLon, maxLon, minLat, maxLat;

    public LiveMapView(MapViewModel model)
    {
        this.model = model;
        DataContext = model;

        // work the scale out from the roads once, so the map doesn't jump around as plows move
        GeoPoint[] points = model.Roads.SelectMany(road => road.Lines).SelectMany(line => line).ToArray();
        minLon = points.Min(p => p.Longitude);
        maxLon = points.Max(p => p.Longitude);
        minLat = points.Min(p => p.Latitude);
        maxLat = points.Max(p => p.Latitude);

        ColumnDefinitions.Add(new ColumnDefinition());
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition());

        var legend = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8) };
        foreach (var (label, colour) in Legend)
            legend.Children.Add(new TextBlock { Text = "● " + label, Foreground = colour, Margin = new Thickness(8), FontWeight = FontWeights.SemiBold });
        Children.Add(legend);
        SetColumnSpan(legend, 2);

        var map = new Viewbox { Child = canvas, Stretch = Stretch.Uniform };
        Children.Add(map);
        SetRow(map, 1);

        var details = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16), FontSize = 14 };
        details.SetBinding(TextBlock.TextProperty, new Binding(nameof(MapViewModel.Details)));
        var scroll = new ScrollViewer { Content = details, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Children.Add(scroll);
        SetRow(scroll, 1);
        SetColumn(scroll, 1);

        Draw();
    }

    // safe to call from any thread, the drawing always happens on the UI thread
    public void Update(SystemSnapshot snapshot)
    {
        if (Dispatcher.HasShutdownStarted) return;
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => Update(snapshot));
            return;
        }

        model.Update(snapshot);
        Draw();
    }

    private Point Project(GeoPoint point) => new(
        Edge + (point.Longitude - minLon) / Math.Max(maxLon - minLon, 0.00001) * (CanvasWidth - 2 * Edge),
        CanvasHeight - Edge - (point.Latitude - minLat) / Math.Max(maxLat - minLat, 0.00001) * (CanvasHeight - 2 * Edge));

    private void Draw()
    {
        canvas.Children.Clear();

        foreach (RoadSegment road in model.Roads)
        {
            RiskAssessment? risk = model.Snapshot?.Risks.GetValueOrDefault(road.Id);
            Brush colour = risk?.Level switch
            {
                RiskLevel.Normal => Brushes.ForestGreen,
                RiskLevel.Elevated => Brushes.DarkGoldenrod,
                RiskLevel.High => Brushes.DarkOrange,
                RiskLevel.Critical => Brushes.Firebrick,
                _ => Brushes.Gray,
            };

            foreach (GeoPoint[] line in road.Lines)
            {
                var shape = new Polyline
                {
                    Stroke = colour,
                    StrokeThickness = 6,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Points = new PointCollection(line.Select(Project)),
                    Cursor = Cursors.Hand,
                    ToolTip = $"{road.Name} · {risk?.Message ?? "Risk unavailable"}",
                };
                shape.MouseLeftButtonUp += (_, _) => model.Select(road.Id);
                canvas.Children.Add(shape);
            }

            DrawSensorMarker(road);
        }

        foreach (VehicleMarker vehicle in model.Vehicles)
        {
            Point position = Project(vehicle.Position);
            var label = new Border
            {
                Background = Brushes.MidnightBlue,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 3, 6, 3),
                ToolTip = $"{vehicle.Id} · {vehicle.Status}",
                Child = new TextBlock { Text = vehicle.Id, Foreground = Brushes.White, FontSize = 12 },
            };
            Canvas.SetLeft(label, position.X);
            Canvas.SetTop(label, position.Y);
            canvas.Children.Add(label);
        }
    }

    // white dot in the middle of a road if any environmental sensor reports for it
    private void DrawSensorMarker(RoadSegment road)
    {
        string[] sensors = model.Snapshot?.Devices
            .Where(device => device.LatestPacket?.SegmentId == road.Id && device.LatestPacket.Values.Keys.Any(IsSensorValue))
            .Select(device => device.Name)
            .ToArray() ?? [];
        if (sensors.Length == 0) return;

        GeoPoint[] firstLine = road.Lines[0];
        Point centre = Project(firstLine[firstLine.Length / 2]);
        var marker = new Ellipse
        {
            Width = 13,
            Height = 13,
            Fill = Brushes.White,
            Stroke = Brushes.SteelBlue,
            StrokeThickness = 3,
            ToolTip = "Sensors on this segment:\n" + string.Join("\n", sensors),
        };
        Canvas.SetLeft(marker, centre.X - 6.5);
        Canvas.SetTop(marker, centre.Y - 6.5);
        canvas.Children.Add(marker);
    }

    private static bool IsSensorValue(string key) => key is
        "road_temperature" or "surface_temperature" or "air_temperature" or "snow_depth"
        or "relative_humidity" or "road_friction" or "road_condition";
}
