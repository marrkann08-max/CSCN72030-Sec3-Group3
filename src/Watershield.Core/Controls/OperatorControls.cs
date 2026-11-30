using System.Globalization;
using Watershield.Core.Contracts;

namespace Watershield.Core.Controls;

public sealed record ControlRequest(IActuator Device, string Action, string? Parameter, string Effect);
public sealed record ControlFeedback(bool Cancelled, CommandResult? Result, string Message);

public sealed class OperatorControls
{
    private readonly Func<string, string, bool> canControl;
    private readonly TimeProvider clock;

    public OperatorControls(Func<string, string, bool> canControl, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(canControl);
        this.canControl = canControl;
        this.clock = clock ?? TimeProvider.System;
    }

    public event Action<ControlRequest, string, ControlFeedback>? Completed;

    public ControlFeedback Submit(ControlRequest request, string user, Func<string, bool> confirm)
    {
        ControlFeedback feedback = SubmitCore(request, user, confirm);
        Completed?.Invoke(request, user, feedback);
        return feedback;
    }

    private ControlFeedback SubmitCore(ControlRequest request, string user, Func<string, bool> confirm)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Device);
        ArgumentNullException.ThrowIfNull(confirm);

        var command = new ControlCommand(Guid.NewGuid(), request.Device.DeviceId,
            request.Action, request.Parameter, user, clock.GetUtcNow());
        string? rejection = Validate(request, user);
        if (rejection is not null) return Rejected(command, rejection);

        string prompt = $"Device: {request.Device.Name} ({request.Device.DeviceId})\n"
            + $"Action: {request.Action}\nValue: {request.Parameter ?? "—"}\nEffect: {request.Effect}\n\nSend this command?";
        if (!confirm(prompt)) return new ControlFeedback(true, null, "Command cancelled. Device unchanged.");

        rejection = Validate(request, user);
        if (rejection is not null) return Rejected(command, rejection);

        try
        {
            CommandResult result = request.Device.Execute(command with { TimestampUtc = clock.GetUtcNow() });
            return new ControlFeedback(false, result, $"{result.Outcome} · State: {result.NewState} · {result.Message}");
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException)
        {
            var result = new CommandResult(command.CommandId, CommandOutcome.Failed, "Unknown", exception.Message);
            return new ControlFeedback(false, result, $"Failed · {exception.Message}. Check device status and retry.");
        }
    }

    private string? Validate(ControlRequest request, string user)
    {
        if (string.IsNullOrWhiteSpace(user) || !canControl(user, request.Device.DeviceId))
            return "Your current session cannot control this device.";
        if (request.Device.Status != DeviceStatus.Online)
            return "Device is not online. Restore its connection before sending a command.";
        if (string.IsNullOrWhiteSpace(request.Action) || string.IsNullOrWhiteSpace(request.Effect))
            return "Select an action before sending a command.";
        if (request.Action == "SetBlade" && request.Parameter is not ("UP" or "DOWN"))
            return "Choose UP or DOWN for the blade.";
        if (request.Action == "SetSaltRate"
            && (!int.TryParse(request.Parameter, NumberStyles.Integer, CultureInfo.InvariantCulture, out int rate)
                || rate is < 0 or > 100 || rate % 5 != 0))
            return "Enter 0 to 100 % in steps of 5.";
        return null;
    }

    private static ControlFeedback Rejected(ControlCommand command, string reason) =>
        new(false, new CommandResult(command.CommandId, CommandOutcome.Rejected, "Unchanged", reason), $"Rejected · {reason}");
}
