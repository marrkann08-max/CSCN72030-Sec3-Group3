using System.IO;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Watershield.Core.Mapping;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;

namespace Watershield.App.Mapping;

/// <summary>
/// Reusable live map control (hosted in MainWindow's Map tab): a searchable road list, a zoomable and draggable
/// map with roads coloured by risk (unavailable roads dashed grey), sensor and plow markers, and a details card for
/// the selected road. All data comes from a <see cref="MapViewModel"/>.
/// </summary>
/// <remarks>
/// Call <see cref="Update"/> with each polling snapshot; it can be called from any thread. Keyboard: Ctrl+F search,
/// Esc clear search, + / − / 0 zoom, arrow keys in the road list.
/// </remarks>
public partial class LiveMapView : UserControl
{
    private const double MinZoom = 1, MaxZoom = 14, Edge = 36;

    private readonly MapViewModel model;
    private RoadSegment[] contextRoads = [];
    private Geometry? contextGeometry;
    private (double Width, double Height, double Zoom, Vector Pan) contextViewport;
    private readonly double minLon, maxLon, minLat, maxLat, lonScale;
    private double zoom = 1;
    private Vector pan;
    private Point? dragStart;
    private Vector panAtDragStart;
    private bool dragging, syncingList;

    public LiveMapView(MapViewModel model)
    {
        InitializeComponent();
        this.model = model;
        string contextFile = System.IO.Path.Combine(AppContext.BaseDirectory, "data", "map", "context-roads.geojson");
        try { if (File.Exists(contextFile)) contextRoads = RoadNetwork.Load(contextFile); }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            ContextCaption.Text = "Monitored segments only · surrounding street data unavailable";
        }

        GeoPoint[] points = model.Roads.SelectMany(road => road.Lines).SelectMany(line => line).ToArray();
        minLon = points.Min(p => p.Longitude);
        maxLon = points.Max(p => p.Longitude);
        minLat = points.Min(p => p.Latitude);
        maxLat = points.Max(p => p.Latitude);
        // a degree of longitude is shorter than a degree of latitude up here, so squash x to keep shapes true
        lonScale = Math.Cos((minLat + maxLat) / 2 * Math.PI / 180);

        model.PropertyChanged += OnModelChanged;
        SearchBox.TextChanged += (_, _) =>
        {
            model.RoadFilter = SearchBox.Text;
            bool empty = SearchBox.Text.Length == 0;
            SearchHint.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            ClearSearch.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        };
        ClearSearch.Click += (_, _) => { SearchBox.Clear(); SearchBox.Focus(); };
        RoadList.SelectionChanged += OnRoadListSelection;
        ZoomInButton.Click += (_, _) => ZoomAt(Centre(), 1.5);
        ZoomOutButton.Click += (_, _) => ZoomAt(Centre(), 1 / 1.5);
        FitButton.Click += (_, _) => ResetView();

        MapFrame.SizeChanged += (_, _) => Draw();
        MapFrame.MouseWheel += OnWheel;
        MapFrame.MouseLeftButtonDown += OnMouseDown;
        MapFrame.MouseMove += OnMouseMove;
        MapFrame.MouseLeftButtonUp += OnMouseUp;
        PreviewKeyDown += OnKey;

        SyncRoadList();
        RenderLegend();
        RenderDetails();
    }

    /// <summary>Applies a polling snapshot and redraws. Safe to call from any thread; drawing always happens on the UI thread.</summary>
    public void Update(SystemSnapshot snapshot)
    {
        if (Dispatcher.HasShutdownStarted) return;
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => Update(snapshot));
            return;
        }

        MapOverlay.Visibility = Visibility.Collapsed;
        model.Update(snapshot);
        RenderLegend();
        Draw();
    }

    /// <summary>Shows a message over the map (e.g. while waiting for the first readings).</summary>
    public void ShowMessage(string message)
    {
        MapOverlayText.Text = message;
        MapOverlay.Visibility = Visibility.Visible;
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MapViewModel.VisibleRoads)) SyncRoadList();
        if (e.PropertyName == nameof(MapViewModel.Selected))
        {
            RenderDetails();
            SelectInList(model.Selected?.Road.Id);
            Draw();
        }
    }

    // ---------- road list ----------

    private void SyncRoadList()
    {
        // only swap the list when something actually changed, so scrolling and focus survive each poll
        var current = RoadList.ItemsSource as IReadOnlyList<RoadRow>;
        if (current is null || !current.SequenceEqual(model.VisibleRoads))
        {
            syncingList = true;
            RoadList.ItemsSource = model.VisibleRoads;
            syncingList = false;
            SelectInList(model.Selected?.Road.Id);
        }

        NoRoads.Visibility = model.VisibleRoads.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        RoadCount.Text = model.VisibleRoads.Count == model.Roads.Length
            ? $"{model.Roads.Length} segments"
            : $"{model.VisibleRoads.Count} of {model.Roads.Length}";
    }

    private void SelectInList(string? id)
    {
        syncingList = true;
        RoadList.SelectedItem = model.VisibleRoads.FirstOrDefault(row => row.Id == id);
        if (RoadList.SelectedItem is not null) RoadList.ScrollIntoView(RoadList.SelectedItem);
        syncingList = false;
    }

    private void OnRoadListSelection(object sender, SelectionChangedEventArgs e)
    {
        if (syncingList || RoadList.SelectedItem is not RoadRow row) return;
        model.Select(row.Id);
        CentreOn(model.Roads.First(road => road.Id == row.Id));
    }

    // ---------- legend ----------

    private void RenderLegend()
    {
        Legend.Children.Clear();
        var levels = new RiskLevel?[] { RiskLevel.Critical, RiskLevel.High, RiskLevel.Elevated, RiskLevel.Normal, null };
        foreach (RiskLevel? level in levels)
        {
            int count = model.Roads.Count(road => model.RiskFor(road.Id)?.Level == level);
            var chip = new Border
            {
                Background = RiskColours.Tint(level),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 3, 10, 3),
                Margin = new Thickness(0, 2, 6, 2),
                Opacity = count == 0 ? 0.55 : 1,
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        new Ellipse { Width = 8, Height = 8, Fill = RiskColours.For(level), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center },
                        new TextBlock { Text = $"{level?.ToString() ?? "Unavailable"} {count}", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = RiskColours.For(level) },
                    },
                },
            };
            Legend.Children.Add(chip);
        }
    }

    // ---------- details card ----------

    private void RenderDetails()
    {
        DetailsPanel.Children.Clear();
        RoadDetails? details = model.Selected;
        if (details is null)
        {
            DetailsPanel.Children.Add(new TextBlock { Text = "", FontFamily = (FontFamily)FindResource("IconFont"), FontSize = 32, Foreground = (Brush)FindResource("Teal"), Margin = new Thickness(0, 8, 0, 12) });
            DetailsPanel.Children.Add(new TextBlock { Text = "No road selected", Style = (Style)FindResource("SectionHeading") });
            DetailsPanel.Children.Add(Paragraph("Click a road on the map or pick one from the list to see its risk, conditions and the closest plows."));
            return;
        }

        RoadSegment road = details.Road;
        DetailsPanel.Children.Add(new TextBlock { Text = road.Name, Style = (Style)FindResource("SectionHeading"), TextWrapping = TextWrapping.Wrap });
        DetailsPanel.Children.Add(new TextBlock { Text = $"Segment {road.Id}", Style = (Style)FindResource("Caption"), Margin = new Thickness(0, 2, 0, 16) });

        // risk badge + bar
        Brush colour = RiskColours.For(details.Level);
        var badge = new Border
        {
            Background = RiskColours.Tint(details.Level),
            BorderBrush = colour,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 10, 14, 12),
        };
        var badgeContent = new StackPanel();
        badgeContent.Children.Add(new TextBlock { Text = "ROAD RISK", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = colour });
        badgeContent.Children.Add(new TextBlock { Text = details.RiskText, FontSize = 24, FontWeight = FontWeights.Bold, Foreground = colour, Margin = new Thickness(0, 2, 0, 8) });
        var track = new Grid { Height = 8 };
        track.Children.Add(new Border { Background = Brushes.White, CornerRadius = new CornerRadius(4) });
        track.Children.Add(new Border
        {
            Background = colour,
            CornerRadius = new CornerRadius(4),
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = 0,
            Tag = (details.Score ?? 0) / 100.0,
        });
        track.SizeChanged += (_, e) => ((Border)track.Children[1]).Width = e.NewSize.Width * (double)((Border)track.Children[1]).Tag;
        badgeContent.Children.Add(track);
        badge.Child = badgeContent;
        DetailsPanel.Children.Add(badge);

        if (details.HistoricalText is not null)
            DetailsPanel.Children.Add(new TextBlock { Text = details.HistoricalText, Style = (Style)FindResource("Caption"), Margin = new Thickness(2, 8, 0, 0) });

        // conditions table
        DetailsPanel.Children.Add(SubHeading("Conditions"));
        if (details.Readings.Count == 0)
        {
            DetailsPanel.Children.Add(Paragraph("No current sensor readings for this road, so its risk can't be scored."));
        }
        else
        {
            foreach (ReadingRow reading in details.Readings)
            {
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 2), MinHeight = 34 };
                row.Children.Add(new TextBlock
                {
                    Text = (reading.Value + " " + reading.Unit).Trim(),
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center,
                });
                DockPanel.SetDock(row.Children[0], Dock.Right);
                row.Children.Add(new TextBlock { Text = reading.Label, Foreground = (Brush)FindResource("SecondaryText"), VerticalAlignment = VerticalAlignment.Center });
                DetailsPanel.Children.Add(new Border { BorderBrush = (Brush)FindResource("CardBorder"), BorderThickness = new Thickness(0, 0, 0, 1), Child = row });
            }
        }

        DetailsPanel.Children.Add(SubHeading("Last serviced"));
        DetailsPanel.Children.Add(new TextBlock { Text = details.LastServiceText });

        DetailsPanel.Children.Add(SubHeading("Observed risk trend"));
        if (model.SelectedTrend is { } trend)
        {
            DetailsPanel.Children.Add(Paragraph(trend.Assessment));
            var chart = new Canvas { Height = 120, Background = Brushes.White, Margin = new Thickness(0, 8, 0, 8), ClipToBounds = true };
            void DrawTrend()
            {
                chart.Children.Clear();
                var points = trend.Samples;
                if (points.Count < 2 || chart.ActualWidth <= 0) return;
                var start = points[0].TimestampUtc;
                double seconds = Math.Max((points[^1].TimestampUtc - start).TotalSeconds, 1);
                double X(DateTimeOffset time) => 8 + (time - start).TotalSeconds / seconds * (chart.ActualWidth - 16);
                for (int i = 1; i < points.Count; i++)
                    if (points[i - 1].Score is int before && points[i].Score is int after)
                        chart.Children.Add(new Line { X1 = X(points[i - 1].TimestampUtc), X2 = X(points[i].TimestampUtc),
                            Y1 = 110 - before, Y2 = 110 - after, Stroke = Brushes.SteelBlue, StrokeThickness = 2 });
                foreach (var marker in trend.Responses.Where(m => m.TimestampUtc >= start && m.TimestampUtc <= points[^1].TimestampUtc))
                    chart.Children.Add(new Line { X1 = X(marker.TimestampUtc), X2 = X(marker.TimestampUtc), Y1 = 8, Y2 = 112,
                        Stroke = Brushes.DarkOrange, StrokeThickness = 2, ToolTip = marker.Action + " at " + marker.TimestampUtc.ToLocalTime().ToString("HH:mm:ss") });
            }
            chart.SizeChanged += (_, _) => DrawTrend();
            DetailsPanel.Children.Add(chart);
            DetailsPanel.Children.Add(Paragraph("Risk 0–100 · blue: observed risk · orange: response time. Gaps mean unavailable readings. Observed changes do not prove the response caused them."));
            foreach (var marker in trend.Responses.TakeLast(3))
                DetailsPanel.Children.Add(Paragraph($"{marker.TimestampUtc.ToLocalTime():HH:mm:ss} · {marker.Action} · before {marker.BeforeScore}"));
        }

        // nearest plows
        DetailsPanel.Children.Add(SubHeading("Nearest plows"));
        if (details.NearestVehicles.Count == 0)
            DetailsPanel.Children.Add(Paragraph("No current vehicle positions."));
        foreach (NearbyVehicle vehicle in details.NearestVehicles)
        {
            var card = new Border
            {
                Background = (Brush)FindResource("HoverBackground"),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 6),
            };
            var line = new DockPanel();
            var distance = new TextBlock
            {
                Text = vehicle.DistanceKm.ToString(vehicle.DistanceKm < 10 ? "0.00" : "0.0", CultureInfo.InvariantCulture) + " km",
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
            };
            DockPanel.SetDock(distance, Dock.Right);
            line.Children.Add(distance);
            var who = new StackPanel();
            who.Children.Add(new TextBlock { Text = vehicle.Id, FontWeight = FontWeights.SemiBold });
            who.Children.Add(new TextBlock { Text = vehicle.Status, FontSize = 12, Foreground = RiskColours.ForVehicle(vehicle.Status) });
            line.Children.Add(who);
            card.Child = line;
            DetailsPanel.Children.Add(card);
        }
    }

    private TextBlock SubHeading(string text) =>
        new() { Text = text, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 20, 0, 8) };

    private TextBlock Paragraph(string text) =>
        new() { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)FindResource("SecondaryText"), Margin = new Thickness(0, 6, 0, 0) };

    // ---------- drawing ----------

    private double BaseScale()
    {
        double width = Math.Max(MapFrame.ActualWidth - 2 * Edge, 50), height = Math.Max(MapFrame.ActualHeight - 2 * Edge, 50);
        return Math.Min(width / Math.Max((maxLon - minLon) * lonScale, 1e-6), height / Math.Max(maxLat - minLat, 1e-6));
    }

    private Point Project(GeoPoint point)
    {
        double contentWidth = (maxLon - minLon) * lonScale * BaseScale(), contentHeight = (maxLat - minLat) * BaseScale();
        double originX = (MapFrame.ActualWidth - contentWidth) / 2, originY = (MapFrame.ActualHeight - contentHeight) / 2;
        Point centre = Centre();
        // project at zoom 1, then zoom around the centre of the frame and apply the pan
        double x = originX + (point.Longitude - minLon) * lonScale * BaseScale();
        double y = originY + (maxLat - point.Latitude) * BaseScale();
        return new Point(centre.X + (x - centre.X) * zoom + pan.X, centre.Y + (y - centre.Y) * zoom + pan.Y);
    }

    private Point Centre() => new(MapFrame.ActualWidth / 2, MapFrame.ActualHeight / 2);

    private void Draw()
    {
        MapCanvas.Children.Clear();
        if (MapFrame.ActualWidth < 10) return;
        DrawContextRoads();
        string? selectedId = model.Selected?.Road.Id;

        foreach (RoadSegment road in model.Roads)
        {
            RiskAssessment? risk = model.RiskFor(road.Id);
            Brush colour = RiskColours.For(risk?.Level);
            bool selected = road.Id == selectedId;
            string tip = $"{road.Name}\nSegment {road.Id}\nRisk: {(risk is { IsAvailable: true } ? $"{risk.Score} · {risk.Level}" : "Unavailable")}";

            foreach (GeoPoint[] line in road.Lines)
            {
                var projected = line.Select(Project).ToArray();
                double left = projected.Min(p => p.X) - 10, top = projected.Min(p => p.Y) - 10;
                var points = new PointCollection(projected.Select(p => new Point(p.X - left, p.Y - top)));
                double width = projected.Max(p => p.X) - left + 10, height = projected.Max(p => p.Y) - top + 10;
                if (selected)
                {
                    // dark halo underneath so the selected road stands out
                    MapCanvas.Children.Add(new Polyline
                    {
                        Points = new PointCollection(projected), Stroke = (Brush)FindResource("MainText"), Opacity = 0.35, StrokeThickness = 16,
                        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                        IsHitTestVisible = false,
                    });
                }

                var shape = new Polyline
                {
                    Points = points, Width = width, Height = height, Stretch = Stretch.None,
                    Stroke = colour,
                    StrokeThickness = selected ? 8 : 6,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round,
                    // dashed when there's no current score, so it isn't told apart by colour alone
                    StrokeDashArray = risk is { IsAvailable: true } ? null : new DoubleCollection { 1.6, 1.1 },
                    Cursor = Cursors.Hand,
                    ToolTip = tip,
                    Tag = road.Id,
                };
                Canvas.SetLeft(shape, left);
                Canvas.SetTop(shape, top);
                ToolTipService.SetInitialShowDelay(shape, 150);
                shape.MouseEnter += (_, _) => shape.StrokeThickness = selected ? 11 : 10;
                shape.MouseLeave += (_, _) => shape.StrokeThickness = selected ? 8 : 6;
                MapCanvas.Children.Add(shape);
            }

            // Risk-coloured road geometry is primary; sensors appear on the selected segment.
            if (selected) DrawSensorMarker(road);
            if (selected) DrawRoadLabel(road);
        }

        foreach (VehicleMarker vehicle in model.Vehicles) DrawVehicle(vehicle);
    }

    private void DrawContextRoads()
    {
        var viewport = (MapFrame.ActualWidth, MapFrame.ActualHeight, zoom, pan);
        if (contextGeometry is null || contextViewport != viewport)
        {
            var geometry = new StreamGeometry();
            using (var drawing = geometry.Open())
                foreach (var road in contextRoads)
                    foreach (var line in road.Lines)
                    {
                        drawing.BeginFigure(Project(line[0]), false, false);
                        drawing.PolyLineTo(line.Skip(1).Select(Project).ToArray(), true, false);
                    }
            geometry.Freeze(); contextGeometry = geometry; contextViewport = viewport;
        }
        // One cached geometry keeps thousands of contextual streets out of the telemetry and hit-test trees.
        MapCanvas.Children.Add(new System.Windows.Shapes.Path { Data = contextGeometry,
            Stroke = new SolidColorBrush(Color.FromRgb(192, 207, 211)), StrokeThickness = 2.6,
            IsHitTestVisible = false });
        MapCanvas.Children.Add(new System.Windows.Shapes.Path { Data = contextGeometry,
            Stroke = Brushes.White, StrokeThickness = 1.2, IsHitTestVisible = false });
    }

    private void DrawSensorMarker(RoadSegment road)
    {
        string[] sensors = model.Snapshot?.Devices
            .Where(device => device.LatestPacket?.SegmentId == road.Id && device.LatestPacket.Values.Keys.Any(IsSensorValue))
            .Select(device => device.Name)
            .ToArray() ?? [];
        if (sensors.Length == 0) return;

        Point centre = Project(Middle(road));
        var marker = new Grid { Width = 22, Height = 22, Cursor = Cursors.Hand, Tag = road.Id, ToolTip = $"{sensors.Length} sensors on {road.Name}:\n• " + string.Join("\n• ", sensors) };
        marker.Children.Add(new Ellipse { Fill = Brushes.White, Stroke = (Brush)FindResource("Teal"), StrokeThickness = 2.5 });
        marker.Children.Add(new TextBlock { Text = "", FontFamily = (FontFamily)FindResource("IconFont"), FontSize = 11, Foreground = (Brush)FindResource("Teal"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false });
        ToolTipService.SetInitialShowDelay(marker, 150);
        Canvas.SetLeft(marker, centre.X - 11);
        Canvas.SetTop(marker, centre.Y - 11);
        MapCanvas.Children.Add(marker);
    }

    private void DrawRoadLabel(RoadSegment road)
    {
        Point centre = Project(Middle(road));
        var label = new Border
        {
            Background = (Brush)FindResource("MainText"),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 3, 8, 4),
            IsHitTestVisible = false,
            Child = new TextBlock { Text = road.Name, Foreground = Brushes.White, FontSize = 12, FontWeight = FontWeights.SemiBold },
        };
        Canvas.SetLeft(label, centre.X + 14);
        Canvas.SetTop(label, centre.Y - 30);
        MapCanvas.Children.Add(label);
    }

    private void DrawVehicle(VehicleMarker vehicle)
    {
        Point position = Project(vehicle.Position);
        Brush status = RiskColours.ForVehicle(vehicle.Status);
        var pill = new Border
        {
            Background = (Brush)FindResource("Navy"),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(4, 4, 10, 4),
            ToolTip = $"{vehicle.Id}\nStatus: {vehicle.Status}",
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 8, ShadowDepth = 1, Opacity = 0.3 },
        };
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        var icon = new Grid { Width = 20, Height = 20, Margin = new Thickness(0, 0, 6, 0) };
        icon.Children.Add(new Ellipse { Fill = status });
        icon.Children.Add(new TextBlock { Text = "", FontFamily = (FontFamily)FindResource("IconFont"), FontSize = 11, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        content.Children.Add(icon);
        content.Children.Add(new TextBlock { Text = vehicle.Id, Foreground = Brushes.White, FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        pill.Child = content;
        ToolTipService.SetInitialShowDelay(pill, 150);
        Canvas.SetLeft(pill, position.X - 14);
        Canvas.SetTop(pill, position.Y - 14);
        MapCanvas.Children.Add(pill);
    }

    private static GeoPoint Middle(RoadSegment road) => road.Lines[0][road.Lines[0].Length / 2];

    private static bool IsSensorValue(string key) => key is
        "road_temperature" or "surface_temperature" or "air_temperature" or "snow_depth"
        or "relative_humidity" or "road_friction" or "road_condition";

    // ---------- zoom, pan, click ----------

    private void ZoomAt(Point anchor, double factor)
    {
        double newZoom = Math.Clamp(zoom * factor, MinZoom, MaxZoom);
        factor = newZoom / zoom;
        // keep whatever is under the anchor (mouse or centre) in the same spot
        Point centre = Centre();
        pan = new Vector(
            (anchor.X - centre.X) - ((anchor.X - centre.X) - pan.X) * factor,
            (anchor.Y - centre.Y) - ((anchor.Y - centre.Y) - pan.Y) * factor);
        zoom = newZoom;
        if (zoom == MinZoom) pan = default;
        Draw();
    }

    private void ResetView()
    {
        zoom = 1;
        pan = default;
        Draw();
    }

    private void CentreOn(RoadSegment road)
    {
        if (zoom < 3) zoom = 3;
        Point target = Project(Middle(road));
        pan += Centre() - target;
        Draw();
    }

    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        ZoomAt(e.GetPosition(MapFrame), e.Delta > 0 ? 1.25 : 1 / 1.25);
        e.Handled = true;
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        dragStart = e.GetPosition(MapFrame);
        panAtDragStart = pan;
        dragging = false;
        Focus();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (dragStart is not { } start || e.LeftButton != MouseButtonState.Pressed) return;
        Vector moved = e.GetPosition(MapFrame) - start;
        if (!dragging && moved.Length < 4) return; // small wobble still counts as a click

        if (!dragging)
        {
            dragging = true;
            MapFrame.CaptureMouse();
        }

        pan = panAtDragStart + moved;
        Draw();
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!dragging && RoadIdAt(e.OriginalSource as DependencyObject) is { } roadId)
            model.Select(roadId);

        if (dragging) MapFrame.ReleaseMouseCapture();
        dragStart = null;
        dragging = false;
    }

    // roads and sensor markers carry their road id in Tag; the click may land on a child element
    private string? RoadIdAt(DependencyObject? element)
    {
        while (element is not null && element != MapCanvas)
        {
            if (element is FrameworkElement { Tag: string id }) return id;
            element = VisualTreeHelper.GetParent(element);
        }

        return null;
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        bool typing = SearchBox.IsKeyboardFocusWithin;
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SearchBox.Text.Length > 0)
        {
            SearchBox.Clear();
            e.Handled = true;
        }
        else if (!typing && e.Key is Key.OemPlus or Key.Add)
        {
            ZoomAt(Centre(), 1.5);
            e.Handled = true;
        }
        else if (!typing && e.Key is Key.OemMinus or Key.Subtract)
        {
            ZoomAt(Centre(), 1 / 1.5);
            e.Handled = true;
        }
        else if (!typing && e.Key is Key.D0 or Key.NumPad0)
        {
            ResetView();
            e.Handled = true;
        }
    }
}
