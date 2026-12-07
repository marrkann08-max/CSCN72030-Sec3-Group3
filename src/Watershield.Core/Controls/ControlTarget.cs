using Watershield.Core.Contracts;

namespace Watershield.Core.Controls;

public sealed record ControlAction(string Label, string Action, string? InitialValue, string Hint, string Effect,
    bool EditableValue = true);
public sealed record ControlTarget(IActuator Device, IReadOnlyList<ControlAction> Actions)
{
    public bool IsSelectable => Device is not IOperationalAvailability available || available.CanSelect;
    public string AvailabilityReason => Device is IOperationalAvailability available ? available.AvailabilityReason : "";
    public string Label => $"{Device.Name} ({Device.DeviceId})";
}
