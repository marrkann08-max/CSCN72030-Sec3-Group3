using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Watershield.Core.Risk;
using Watershield.Core.Settings;

namespace Watershield.App;

/// <summary>Administrator dialog for polling cadence and risk-level boundaries.</summary>
public sealed class SettingsWindow : Window
{
    private readonly SystemSettingsService service;
    private readonly string username;
    private readonly Action<SystemSettings> apply;
    private readonly TextBox polling = Input();
    private readonly TextBox response = Input();
    private readonly TextBox elevated = Input();
    private readonly TextBox high = Input();
    private readonly TextBox critical = Input();
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 8) };

    /// <summary>Creates a settings dialog that submits changes through the authorized service.</summary>
    public SettingsWindow(SystemSettingsService service, string username, Action<SystemSettings> apply)
    {
        this.service = service ?? throw new ArgumentNullException(nameof(service));
        this.username = username ?? throw new ArgumentNullException(nameof(username));
        this.apply = apply ?? throw new ArgumentNullException(nameof(apply));
        Watershield.App.Presentation.WindowAppearance.Apply(this);
        Title = "WATERSHIELD · Administrator settings";
        Width = 520;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        MinWidth = 480;

        SystemSettings settings = service.Load();
        response.Text = settings.ResponseWindowSeconds.ToString(CultureInfo.InvariantCulture);
        polling.Text = settings.PollingIntervalSeconds.ToString(CultureInfo.InvariantCulture);
        elevated.Text = settings.Risk.ElevatedMinimum.ToString(CultureInfo.InvariantCulture);
        high.Text = settings.Risk.HighMinimum.ToString(CultureInfo.InvariantCulture);
        critical.Text = settings.Risk.CriticalMinimum.ToString(CultureInfo.InvariantCulture);

        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock { Text = "Administrator settings", FontSize = 24, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 16) });
        AddField(panel, "Polling interval (seconds; 1–60)", polling);
        AddField(panel, "Elevated risk threshold (1–99)", elevated);
        AddField(panel, "High risk threshold (above Elevated)", high);
        AddField(panel, "Critical risk threshold (above High; up to 100)", critical);
        AddField(panel, "Response observation period (seconds; 10–3600)", response);
        panel.Children.Add(feedback);
        var save = new Button { Content = "Save settings", Padding = new Thickness(14, 8, 14, 8), HorizontalAlignment = HorizontalAlignment.Left };
        save.Click += (_, _) => Save();
        panel.Children.Add(save);
        Content = panel;
    }

    private void Save()
    {
        if (!TryInteger(polling.Text, out int seconds) || seconds is < 1 or > 60)
        { feedback.Text = "Polling interval must be a whole number from 1 to 60 seconds."; return; }
        if (!TryInteger(elevated.Text, out int elevatedValue)
            || !TryInteger(high.Text, out int highValue)
            || !TryInteger(critical.Text, out int criticalValue))
        { feedback.Text = "Risk thresholds must be whole numbers."; return; }

        if (!TryInteger(response.Text, out int responseSeconds) || responseSeconds is < 10 or > 3600)
        { feedback.Text = "Response observation period must be 10 to 3600 seconds."; return; }
        SystemSettings current = service.Load();
        var replacement = new SystemSettings(seconds, current.Risk with
        {
            ElevatedMinimum = elevatedValue,
            HighMinimum = highValue,
            CriticalMinimum = criticalValue
        }) { ResponseWindowSeconds = responseSeconds };
        if (!service.TrySave(username, replacement, out string message))
        { feedback.Text = message; return; }

        feedback.Text = message;
        apply(replacement);
        DialogResult = true;
    }

    private static bool TryInteger(string value, out int result) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);

    private static TextBox Input() => new() { Width = 120, MinHeight = 32 };

    private static void AddField(Panel panel, string label, TextBox input)
    {
        panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 8, 0, 4) });
        panel.Children.Add(input);
    }
}
