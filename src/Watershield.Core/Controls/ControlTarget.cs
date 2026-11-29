using Watershield.Core.Contracts;

namespace Watershield.Core.Controls;

public sealed record ControlAction(string Label, string Action, string? InitialValue, string Hint, string Effect,
    bool EditableValue = true);
public sealed record ControlTarget(IActuator Device, IReadOnlyList<ControlAction> Actions)
{
    public string Label => $"{Device.Name} ({Device.DeviceId})";
}
