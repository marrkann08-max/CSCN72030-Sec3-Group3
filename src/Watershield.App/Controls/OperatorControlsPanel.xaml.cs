using System.Globalization;
using Watershield.Core.Telemetry;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Watershield.Core.Contracts;
using Watershield.Core.Controls;

namespace Watershield.App.Controls;

public partial class OperatorControlsPanel : UserControl
{
    private OperatorControls? controls;
    private string user = "";
    private SystemSnapshot? latest;

    public void RefreshTelemetry(SystemSnapshot snapshot)
    {
        latest = snapshot;
        ShowTelemetry();
    }

    private void ShowTelemetry()
    {
        if (DeviceSelector.SelectedItem is not ControlTarget target) return;
        var reading = latest?.Devices.FirstOrDefault(device => device.DeviceId == target.Device.DeviceId);
        DeviceStatusText.Text = target.Device.Status.ToString();
        LiveTelemetry.Text = reading?.LatestPacket is { } packet
            ? $"Latest telemetry ({reading.Quality}): " + string.Join(" · ", packet.Values.Select(item =>
                $"{item.Key}: {Convert.ToString(item.Value.Value, CultureInfo.InvariantCulture)} {item.Value.Unit}"))
            : "Waiting for the first live reading…";
    }

    public OperatorControlsPanel() => InitializeComponent();

    public void Configure(OperatorControls controlSession, string currentUser, IReadOnlyList<ControlTarget> targets)
    {
        ArgumentNullException.ThrowIfNull(controlSession);
        controls = controlSession;
        user = currentUser;
        latest = null;
        DeviceSelector.ItemsSource = targets;
        DeviceSelector.SelectedIndex = targets.Count > 0 ? 0 : -1;
    }

    private void DeviceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DeviceSelector.SelectedItem is not ControlTarget target) return;
        SelectedDeviceName.Text = target.Device.Name;
        SelectedDeviceId.Text = target.Device.DeviceId;
        DeviceStatusText.Text = target.Device.Status.ToString();
        Feedback.Text = "No command sent for this device.";
        FeedbackPanel.Background = new SolidColorBrush(Color.FromRgb(234, 240, 247));
        ShowTelemetry();
        ActionSelector.ItemsSource = target.Actions;
        ActionSelector.SelectedIndex = target.Actions.Count > 0 ? 0 : -1;
    }

    private void ActionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ActionSelector.SelectedItem is not ControlAction action) return;
        ParameterInput.Text = action.InitialValue ?? "";
        ParameterInput.IsEnabled = action.InitialValue is not null;
        ParameterInput.IsReadOnly = !action.EditableValue;
        ValueHint.Text = action.Hint;
        SendButton.IsEnabled = controls is not null;
    }

    private void SendCommand(object sender, RoutedEventArgs e)
    {
        if (controls is null || DeviceSelector.SelectedItem is not ControlTarget target
            || ActionSelector.SelectedItem is not ControlAction action) return;

        SendButton.IsEnabled = false;
        try
        {
            string? parameter = action.InitialValue;
            if (parameter is not null && action.EditableValue) parameter = ParameterInput.Text.Trim();
            var request = new ControlRequest(target.Device, action.Action, parameter, action.Effect);
            ControlFeedback feedback = controls.Submit(request, user, message =>
                MessageBox.Show(Window.GetWindow(this), message, "Confirm command",
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes);
            Feedback.Text = feedback.Message;
            DeviceStatusText.Text = target.Device.Status.ToString();
            FeedbackPanel.Background = new SolidColorBrush(feedback.Result?.Outcome switch
            {
                CommandOutcome.Success => Color.FromRgb(231, 245, 238),
                CommandOutcome.Rejected or CommandOutcome.Failed => Color.FromRgb(255, 241, 225),
                _ => Color.FromRgb(234, 240, 247)
            });
            FeedbackPanel.BringIntoView();
        }
        finally { SendButton.IsEnabled = true; }
    }
}
