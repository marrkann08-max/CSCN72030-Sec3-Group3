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
    private readonly AlarmManager manager;
    private readonly IReadOnlyList<RoadSegment> roads;
    private readonly string user;
    private readonly DataGrid list = new() { IsReadOnly = true, AutoGenerateColumns = true, SelectionMode = DataGridSelectionMode.Single };
    private readonly TextBlock detail = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 12) };
    private readonly TextBlock result = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly CheckBox history = new() { Content = "Include cleared alarms", Margin = new Thickness(0, 8, 0, 8) };
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private SystemSnapshot? latest;
    private readonly StackPanel decisionPanel = new() { Visibility = Visibility.Collapsed };
    private readonly TextBox reason = new() { MinHeight = 30, MaxLength = 1000 };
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
        Title = "WATERSHIELD · Alarm Centre";
        Width = 1100;
        Height = 800;
        MinWidth = 700;
        MinHeight = 420;
        FontSize = 15;

        var panel = new DockPanel { Margin = new Thickness(24) };
        var footer = new StackPanel();
        var acknowledge = new Button { Content = "Acknowledge selected", Padding = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Left };
        acknowledge.Click += (_, _) => Acknowledge();
        footer.Children.Add(detail);
        footer.Children.Add(acknowledge);
        var approve = new Button { Content = "Approve recommendation…", Padding = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Left };
        approve.Click += (_, _) => Decide(false);
        var change = new Button { Content = "Confirm override…", Padding = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Left };
        change.Click += (_, _) => Decide(true);
        decisionPanel.Children.Add(approve);
        decisionPanel.Children.Add(new TextBlock { Text = "Override action", Margin = new Thickness(0, 8, 0, 4) });
        decisionPanel.Children.Add(chosenAction);
        decisionPanel.Children.Add(new TextBlock { Text = "Override reason (required)", Margin = new Thickness(0, 8, 0, 4) });
        decisionPanel.Children.Add(reason); decisionPanel.Children.Add(change);
        footer.Children.Add(decisionPanel);
        footer.Children.Add(result);
        DockPanel.SetDock(footer, Dock.Bottom);
        panel.Children.Add(footer);
        DockPanel.SetDock(history, Dock.Top);
        panel.Children.Add(history);
        panel.Children.Add(list);
        Content = panel;

        list.AutoGeneratingColumn += (_, e) =>
        {
            if (e.PropertyName.EndsWith("Utc", StringComparison.Ordinal) && e.Column is DataGridBoundColumn column)
                column.Binding = new Binding(e.PropertyName) { Converter = new EasternTimestampConverter() };
        };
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
            .OrderByDescending(alarm => alarm.Severity)
            .ThenBy(alarm => alarm.RaisedUtc).ToArray();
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
            + $"Value: {alarm.Value} · Raised: {HistoryDisplay.FormatTimestamp(alarm.RaisedUtc)}\n"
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
