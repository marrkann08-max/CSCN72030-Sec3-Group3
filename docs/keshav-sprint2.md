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

## T40 implementation and integration

The WPF app now hosts the reusable operator Controls panel using the existing five controller classes and light-snow scenario files. The panel reviews the device, action, value and effect before confirmation. Cancellation sends no command; invalid values, unavailable devices and unauthorized sessions are rejected. The returned outcome and state are displayed after execution.

The standalone prototype uses the Windows username as its simulated operator identity and an injected permission callback. It does not authenticate a login. During team integration, Naitik's login module supplies the current identity and authorization policy, while the shared telemetry manager supplies the controller instances. Each controller is initialized and sampled once at startup so state-dependent commands, including dispatch, have current feedback.

To demonstrate the panel, run Watershield.App. Cancel a Lower blade command, then confirm it to see DOWN. Set salt to 60 to see success, and try 130 to see rejection. Route, warning-sign and dispatch actions use the existing controllers' own validation. Scenario CSV files and risk configuration are copied into build and publish output.

Verification for this step: the 14 committed operator-control test cases pass unchanged. All 152 solution tests pass, including the 26 risk cases. The WPF app builds, and a separate startup check verified all five loaded controllers, blade cancellation and confirmation, salt acceptance and rejection, route assignment, warning-sign activation and initial dispatch. This check exercised the configured control session without clicking through the confirmation dialog.


## Shared polling and map integration

MainWindow now contains Live road map and Operator controls tabs backed by one DeviceFactory device set and Hassnain’s SystemManager. OperatorTargetFactory builds control targets from those existing instances. Polling, risk evaluation, map updates and controls use the WPF dispatcher; the confirmation dialog still revalidates a command before sending it. The controls tab displays the latest polled feedback separately from command results.

Change the scenario in the header to replace both views’ devices together. Commands are unavailable until the first reading. Closing the window waits for scenario changes and shuts down the shared devices. The previous separate live-map window has been removed.

Verification: Release build succeeds; all 203 solution tests pass. Three new integration cases check the real device set for light snow, heavy snow and freezing rain: shared controller identity, blade/salt commands surviving polling, and cancelled/invalid commands leaving feedback unchanged. A separate WPF smoke check confirmed live blade feedback, scenario replacement and clean window shutdown.

Login authorization, alarms/logging and Prisha’s shell remain separate team integration tasks. This still uses a simulated Windows-user session and the existing two-second polling interval.
