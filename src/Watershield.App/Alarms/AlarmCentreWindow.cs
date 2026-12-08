using System.Globalization;
using System.Windows.Media;
using Watershield.App.Presentation;
using System.Windows.Data;
using Watershield.App.History;
using Watershield.App.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Watershield.Core.Alarms;
using Watershield.Core.Mapping;
using Watershield.Core.Recommendations;
using Watershield.Core.Telemetry;

namespace Watershield.App.Alarms;

public sealed class AlarmCentreWindow : Window
{
    private readonly Button acknowledge = new() { Content = "Acknowledge selected", HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 20) };
    private readonly AlarmManager manager;
    private readonly IReadOnlyList<RoadSegment> roads;
    private readonly string user;
    private readonly DataGrid list = new() { IsReadOnly = true, AutoGenerateColumns = false, SelectionMode = DataGridSelectionMode.Single };
    private readonly TextBlock detail = new() { TextWrapping = TextWrapping.Wrap, LineHeight = 23, Margin = new Thickness(0, 4, 0, 16) };
    private readonly TextBlock result = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly CheckBox history = new() { Content = "Include cleared alarms", Margin = new Thickness(0, 8, 0, 8) };
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private SystemSnapshot? latest;
    private readonly StackPanel decisionPanel = new() { Visibility = Visibility.Collapsed };
    private readonly TextBox reason = new() { MinHeight = 80, MaxLength = 1000, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly TextBlock summary = new() { Foreground = WindowAppearance.Brush("#526B7C"), FontSize = 14 };
    private readonly ComboBox chosenAction = new() { ItemsSource = new[] { "Recommended vehicle treatment", "Warning sign only" }, SelectedIndex = 1 };
    private Func<Alarm, bool, string, bool, DecisionResult>? decide;
    private Func<bool> mayDecide = () => false;
    public void ConfigureDecisions(Func<Alarm, bool, string, bool, DecisionResult> handler, Func<bool> allowed)
    { decide = handler; mayDecide = allowed; decisionPanel.Visibility = allowed() ? Visibility.Visible : Visibility.Collapsed; }
    private void Decide(bool overriding)
    {
        if (list.SelectedItem is not Alarm alarm || decide is null) return;
        if (!mayDecide()) { result.Text = "Decision permission required."; return; }
        result.Text = decide(alarm, overriding, reason.Text, overriding && chosenAction.SelectedIndex == 1).Message;
        Refresh();
    }

    public event Action<IReadOnlyList<Alarm>>? DashboardUpdated;

    public AlarmCentreWindow(AlarmManager manager, IReadOnlyList<RoadSegment> roads, string user)
    {
        this.manager = manager ?? throw new ArgumentNullException(nameof(manager));
        this.roads = roads ?? throw new ArgumentNullException(nameof(roads));
        this.user = user ?? throw new ArgumentNullException(nameof(user));
        WindowAppearance.Apply(this);
        Title = "WATERSHIELD · Alarm Centre";
        Width = 1280; Height = 780; MinWidth = 960; MinHeight = 560;

        var root = new DockPanel { Margin = new Thickness(24) };
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 20) };
        DockPanel.SetDock(history, Dock.Right); header.Children.Add(history);
        var headings = new StackPanel(); headings.Children.Add(WindowAppearance.Heading("Alarm Centre", 28));
        headings.Children.Add(summary); header.Children.Add(headings);
        DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);

        var layout = new Grid();
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360) });
        var listCard = WindowAppearance.Card(list, new Thickness(0)); listCard.Margin = new Thickness(0, 0, 18, 0);
        layout.Children.Add(listCard);
        list.BorderThickness = new Thickness(0); list.Margin = new Thickness(0);
        list.CanUserAddRows = false; list.CanUserDeleteRows = false; list.RowHeaderWidth = 0;
        list.HeadersVisibility = DataGridHeadersVisibility.Column;
        list.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        var wrap = new Style(typeof(TextBlock));
        wrap.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap));
        wrap.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center));
        void Column(string label, string property, double width, IValueConverter? converter = null)
        {
            list.Columns.Add(new DataGridTextColumn { Header = label,
                Binding = new Binding(property) { Converter = converter }, ElementStyle = wrap,
                Width = new DataGridLength(width, DataGridLengthUnitType.Star),
                CanUserSort = true });
        }
        Column("Priority", nameof(Alarm.Severity), 0.85);
        Column("Road / device", nameof(Alarm.Source), 1.4, new AlarmTextConverter(roads, false));
        Column("Situation", nameof(Alarm.Description), 2);
        Column("Status", nameof(Alarm.State), 1.5, new AlarmTextConverter(roads, true));
        Column("Raised (Eastern)", nameof(Alarm.RaisedUtc), 1, new AlarmTimeConverter());
        var severityStyle = new Style(typeof(DataGridCell), (Style)FindResource(typeof(DataGridCell)));
        severityStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
        foreach (var (level, colour, tint) in new[] {
            (AlarmSeverity.Critical, "#B42318", "#FDECE9"),
            (AlarmSeverity.High, "#8A4B00", "#FFF1DC"),
            (AlarmSeverity.Warning, "#805C13", "#FFF8DB") })
        {
            var trigger = new DataTrigger { Binding = new Binding(nameof(Alarm.Severity)), Value = level };
            trigger.Setters.Add(new Setter(Control.ForegroundProperty, WindowAppearance.Brush(colour)));
            trigger.Setters.Add(new Setter(Control.BackgroundProperty, WindowAppearance.Brush(tint)));
            severityStyle.Triggers.Add(trigger);
        }
        list.Columns[0].CellStyle = severityStyle;

        var actions = new StackPanel();
        actions.Children.Add(WindowAppearance.Heading("Selected situation")); actions.Children.Add(detail);
        acknowledge.Click += (_, _) => Acknowledge(); actions.Children.Add(acknowledge);
        decisionPanel.Children.Add(new Border { Height = 1, Background = WindowAppearance.Brush("#DCE5EE"), Margin = new Thickness(0, 0, 0, 18) });
        decisionPanel.Children.Add(WindowAppearance.Heading("Response decision", 18));
        decisionPanel.Children.Add(new TextBlock { Text = "Review the recommendation or provide a reason for a different response. Commands still require confirmation.",
            TextWrapping = TextWrapping.Wrap, Foreground = WindowAppearance.Brush("#526B7C"), Margin = new Thickness(0, 0, 0, 14) });
        var approve = new Button { Content = "Review recommendation…", Style = (Style)FindResource("PrimaryButton"), Margin = new Thickness(0, 0, 0, 20) };
        approve.Click += (_, _) => Decide(false); decisionPanel.Children.Add(approve);
        decisionPanel.Children.Add(new TextBlock { Text = "Alternative response", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
        decisionPanel.Children.Add(chosenAction);
        decisionPanel.Children.Add(new TextBlock { Text = "Override reason · required", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 6) });
        decisionPanel.Children.Add(reason);
        var change = new Button { Content = "Review override…", Margin = new Thickness(0, 12, 0, 0) };
        change.Click += (_, _) => Decide(true); decisionPanel.Children.Add(change);
        actions.Children.Add(decisionPanel);
        result.Foreground = WindowAppearance.Brush("#3B5067"); actions.Children.Add(result);
        var detailsCard = WindowAppearance.Card(new ScrollViewer { Content = actions, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        Grid.SetColumn(detailsCard, 1); layout.Children.Add(detailsCard);
        root.Children.Add(layout); Content = root;

        list.SelectionChanged += (_, _) => Describe();
        history.Checked += (_, _) => Refresh();
        history.Unchecked += (_, _) => Refresh();
        timer.Tick += (_, _) => { manager.Tick(); Refresh(); };
        Loaded += (_, _) => timer.Start();
        Closed += (_, _) => { timer.Stop(); manager.Changed -= OnAlarmChanged; };
        manager.Changed += OnAlarmChanged;
    }

    public void Update(SystemSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!Dispatcher.CheckAccess()) { Dispatcher.Invoke(() => Update(snapshot)); return; }
        latest = snapshot;
        manager.Update(snapshot);
        Refresh();
    }

    private void OnAlarmChanged(AlarmChange _) => Dispatcher.BeginInvoke(new Action(Refresh));

    private void Refresh()
    {
        var selectedId = (list.SelectedItem as Alarm)?.Id;
        var all = manager.GetAll();
        var visible = all.Where(alarm => history.IsChecked == true || alarm.State != AlarmState.Cleared)
            .OrderByDescending(alarm => alarm.Severity)
            .ThenBy(alarm => alarm.RaisedUtc).ToArray();
        summary.Text = $"{all.Count(a => a.State != AlarmState.Cleared)} active · {all.Count(a => a.State == AlarmState.ActiveUnacknowledged)} awaiting acknowledgement · highest priority first";
        list.ItemsSource = visible;
        list.SelectedItem = visible.FirstOrDefault(alarm => alarm.Id == selectedId) ?? visible.FirstOrDefault();
        DashboardUpdated?.Invoke(all);
        Describe();
    }

    private void Describe()
    {
        if (list.SelectedItem is not Alarm alarm) { detail.Text = "No alarms selected."; return; }
        var recommendation = alarm.State == AlarmState.Cleared ? "Condition recovered."
            : latest is null ? "Waiting for readings."
            : new RecommendationService().Recommend(alarm, latest, roads).Description;
        detail.Text = $"{roads.FirstOrDefault(r => r.Id == alarm.Source)?.Name ?? alarm.Source}\n{alarm.Severity} priority · {AlarmTextConverter.StateLabel(alarm.State)}\n"
            + $"Value: {alarm.Value} · Raised: {HistoryDisplay.FormatTimestamp(alarm.RaisedUtc)}\n"
            + $"Acknowledged by: {alarm.AcknowledgedBy ?? "—"} at {(alarm.AcknowledgedUtc is { } acknowledged ? HistoryDisplay.FormatTimestamp(acknowledged) : null) ?? "—"}\n"
            + (alarm.Renotified ? "CRITICAL REMINDER: acknowledgement overdue.\n" : "")
            + (!alarm.EvidenceAvailable ? "Current risk evidence unavailable. Alarm remains active.\n" : "")
            + recommendation;
    }

    private void Acknowledge()
    {
        if (list.SelectedItem is not Alarm alarm) return;
        try { result.Text = manager.Acknowledge(alarm.Id, user) ? "Acknowledgement recorded." : "Alarm already acknowledged or cleared."; }
        catch (UnauthorizedAccessException exception) { result.Text = exception.Message; }
        Refresh();
    }
    private sealed class AlarmTimeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is DateTimeOffset timestamp ? HistoryDisplay.FormatTimestamp(timestamp).Substring(11, 8) : "—";
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    private sealed class AlarmTextConverter(IReadOnlyList<RoadSegment> network, bool state) : IValueConverter
    {
        public static string StateLabel(AlarmState value) => value switch {
            AlarmState.ActiveUnacknowledged => "Unacknowledged",
            AlarmState.Acknowledged => "Acknowledged", AlarmState.Cleared => "Cleared", _ => "Unknown" };
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            state && value is AlarmState status ? StateLabel(status)
            : network.FirstOrDefault(r => r.Id == value?.ToString())?.Name ?? value?.ToString() ?? "—";
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

}
