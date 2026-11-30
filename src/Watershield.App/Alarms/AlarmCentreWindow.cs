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
    private readonly AlarmManager manager;
    private readonly IReadOnlyList<RoadSegment> roads;
    private readonly string user;
    private readonly DataGrid list = new() { IsReadOnly = true, AutoGenerateColumns = true, SelectionMode = DataGridSelectionMode.Single };
    private readonly TextBlock detail = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 12) };
    private readonly TextBlock result = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly CheckBox history = new() { Content = "Include cleared alarms", Margin = new Thickness(0, 8, 0, 8) };
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private SystemSnapshot? latest;

    public event Action<IReadOnlyList<Alarm>>? DashboardUpdated;

    public AlarmCentreWindow(AlarmManager manager, IReadOnlyList<RoadSegment> roads, string user)
    {
        this.manager = manager ?? throw new ArgumentNullException(nameof(manager));
        this.roads = roads ?? throw new ArgumentNullException(nameof(roads));
        this.user = user ?? throw new ArgumentNullException(nameof(user));
        Title = "WATERSHIELD · Alarm Centre";
        Width = 1100;
        Height = 650;
        MinWidth = 700;
        MinHeight = 420;
        FontSize = 15;

        var panel = new DockPanel { Margin = new Thickness(24) };
        var footer = new StackPanel();
        var acknowledge = new Button { Content = "Acknowledge selected", Padding = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Left };
        acknowledge.Click += (_, _) => Acknowledge();
        footer.Children.Add(detail);
        footer.Children.Add(acknowledge);
        footer.Children.Add(result);
        DockPanel.SetDock(footer, Dock.Bottom);
        panel.Children.Add(footer);
        DockPanel.SetDock(history, Dock.Top);
        panel.Children.Add(history);
        panel.Children.Add(list);
        Content = panel;

        list.SelectionChanged += (_, _) => Describe();
        history.Checked += (_, _) => Refresh();
        history.Unchecked += (_, _) => Refresh();
        timer.Tick += (_, _) => { manager.Tick(); Refresh(); };
        Loaded += (_, _) => timer.Start();
        Closed += (_, _) => timer.Stop();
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
            .OrderByDescending(alarm => alarm.Renotified)
            .ThenByDescending(alarm => alarm.Severity)
            .ThenBy(alarm => alarm.State).ToArray();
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
        detail.Text = $"{alarm.Source} · {alarm.Severity} · {alarm.State}\n"
            + $"Value: {alarm.Value} · Raised: {alarm.RaisedUtc:O}\n"
            + $"Acknowledged by: {alarm.AcknowledgedBy ?? "—"} at {alarm.AcknowledgedUtc?.ToString("O") ?? "—"}\n"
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
}
