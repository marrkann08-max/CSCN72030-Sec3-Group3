# Keshav's Sprint 2 work

## T32 and T33 — US-5 risk calculation

Use the prototype formula in the SRS, printed page 10, and US-5 acceptance criteria on printed pages 29–30.

| Rule | Default calculation |
| --- | --- |
| Friction | `50 × (1 − road_friction)` |
| Snow accumulation | `30 × min(snow_depth / 15, 1)` |
| Ice formation | 35 when surface temperature is at most 0°C, road temperature is at most 0°C or humidity is at least 80%, and condition is WET, SNOW or ICE |

Sum the contributions, cap at 100, and round to the nearest integer. Midpoints round away from zero. Normal starts at 0, Elevated at 40, High at 60 and Critical at 80. Keep weights, ice thresholds and level boundaries in `data/config/risk.json`. Reload explicitly so a malformed replacement file cannot replace a working configuration.

Acceptance examples must produce 94/Critical and 22/Normal. Test the boundaries 39/40, 59/60 and 79/80. All six required inputs must be present, online, fresh and valid. An unavailable current assessment has no current score. Preserve the last valid assessment separately as historical. Consumers can use `IsAvailable` to render a grey map segment.

The engine consumes existing `TelemetryPacket` objects for one segment. `IRiskRule` provides the Strategy extension point. Supply device status alongside each packet. The freshness limit is three polling intervals, matching REQ-FUN-007. Integration with the polling manager and map is owned by their respective modules.

## T40 — US-9 operator Controls panel

Provide a reusable WPF panel that selects a device and action, collects its value, asks for confirmation with device/action/effect, and displays both outcome and returned state. Blade positions are UP/DOWN. Salt output is 0–100 in steps of 5. Cancellation sends nothing. Reject unavailable devices and unauthorized users before execution. Recheck access and device state after confirmation.

Keep the control session testable through the existing `IActuator` contract. The application host supplies current operator identity and a permission callback so the login module can enforce its current role policy. Device classes continue to validate their own commands. This task does not implement login, SQLite logging, alarms, the live map, or the public/field-crew views.

## Delivery sequence

Commit risk acceptance tests in a failing state, then commit the implementation after they pass. Repeat for operator control behavior. Run the combined solution tests and build the WPF app before delivery.
