# Adilbhai device integration

This folder owns the road-friction sensor, road-condition sensor, and salt-spreader controller. `DeviceFactory` creates these devices with the other team devices from a scenario folder. The application owns polling, permissions, command routing, map updates, alarms, and event logging; device classes do not write directly to the database or UI.

## CSV contracts

All files have one header row followed by records. Numeric values use invariant decimal notation (`.`), with no thousands separators. Each file is read in order and loops to the first record at end of file.

| File | Header | Units | Valid values |
| --- | --- | --- | --- |
| `road-friction.csv` | `friction_coefficient` | dimensionless | finite number from 0 through 1, inclusive |
| `road-condition.csv` | `road_condition` | none | `DRY`, `WET`, `SNOW`, or `ICE`; input is case-insensitive and output is uppercase |
| `salt-spreader.csv` | `salt_rate_percent` | percent | whole number from 0 through 100 in steps of 5 |

Readings are published as `road_friction` (unit `""`), `road_condition` (unit `""`), and `salt_rate` (unit `%`). The sensor CSVs are authored with 50 data rows for scenario playback.

## Lifecycle and errors

Call `Initialize` before polling. A readable file with the expected exact header makes a device online. Missing files, access errors, or invalid headers leave the device faulted and emit a device event; initialization reports those failures rather than crashing the polling loop. Invalid individual rows are skipped with a device event. One pass through an all-invalid file ends in fault quality instead of spinning indefinitely. Call `Shutdown` when a scenario is replaced or the app exits. The device factory pre-validates every required scenario file and header before the app stops its active scenario.

Salt playback starts from the CSV baseline. `SetSaltRate` accepts only the controller's ID, a nonempty command ID and user, and a rate from 0–100 in steps of 5. Invalid commands are rejected and leave the last accepted rate unchanged. An accepted command overrides later CSV rows until `ResetScenario`; reset returns playback to its first row and clears the override. Shutdown returns the controller offline.

## Integration responsibilities

- `TelemetryManager` polls these devices, records history, and marks faulty or stale data so the dashboard and risk engine cannot treat it as healthy current telemetry.
- `OperatorControls` authorizes and routes salt commands; the controller validates device-level command shape and value limits as a second boundary.
- `AlarmManager` consumes snapshot health and risk results, and the application event bindings persist device, command, alarm, and audit events.
- Risk assessment requires current, good-quality values with the expected units. A device failure must not stop polling other devices.
