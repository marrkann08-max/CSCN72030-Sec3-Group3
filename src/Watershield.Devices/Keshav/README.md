# Snow-depth sensor and snowplow blade

Owner: Keshav Markan. Sprint 3 task T55 documents the existing device behaviour; it introduces no runtime changes.

Both classes implement the shared contracts in `Watershield.Core.Contracts`. The application creates them through `DeviceFactory`, then uses the same instances for polling and operator commands. They simulate CSV data rather than connecting to physical equipment.

## Shared lifecycle

1. Construct the device with its device ID, road segment ID and CSV path.
2. Call `Initialize()`. A usable scenario makes the device Online. Handled file/data failures make it Fault and raise `EventRaised` with a UTC timestamp and message.
3. The shared telemetry manager calls `ReadTelemetry()` on its polling schedule. Neither class owns a timer. The current application polls every two seconds.
4. Call `Shutdown()` when ending or replacing the scenario. The device becomes Offline; a subsequent telemetry call returns an empty Fault-quality packet. Initialize again before normal use.

The parameterless constructors support the original direct CSV helpers. They have no configured scenario path, so calling `Initialize()` on those instances reports a fault. Prefer the configured constructors in the application.

Calls are not synchronized within either class. Use the existing shared polling/control dispatcher rather than concurrently polling and commanding separate instances.

## SnowDepthSensor

| Item | Behaviour |
| --- | --- |
| CSV file | `data/scenarios/<scenario>/snow-depth.csv` |
| Expected convention | First line `snow_depth_cm`; one depth per later line |
| Header handling | The implementation skips the first line without checking its text |
| Valid input | Finite numbers at least zero, parsed using invariant culture |
| Invalid input | Blank, malformed, negative, NaN and infinite rows are skipped |
| Playback | Valid rows repeat in file order, returning to the first after the last |
| Telemetry | Key `snow_depth`, unit `cm`, UTC timestamp, configured device/segment IDs |
| No valid rows | `ReadSnowDepthCm` throws `InvalidDataException`; initialization catches it and reports Fault |

Example CSV:

```csv
snow_depth_cm
12.4
bad
8.1
```

Successive direct reads return `12.4`, `8.1`, `12.4`. Online telemetry follows the same sequence. Initialization validates the file and resets the index so the first polling call still returns the first valid reading.

`ReadSnowDepthCm(path)` caches the file by its full path. Editing the same file does not automatically reload its values. Reinitializing a configured instance reloads it and restarts playback; passing a different path to the direct helper loads that file. The direct helper does not update lifecycle status.

## SnowplowBladeController

| Item | Behaviour |
| --- | --- |
| CSV file | `data/scenarios/<scenario>/blade.csv` |
| Header | Exact `blade_state` after trimming surrounding whitespace |
| Data | Exact uppercase `UP` or `DOWN`; invalid rows are skipped |
| Playback | Valid baseline positions loop in order |
| Telemetry | Key `blade_state`, value `UP` or `DOWN`, empty unit, UTC timestamp |
| Command | Action `SetBlade`; parameter exactly `UP` or `DOWN` |
| Validation | Online status, matching target ID, nonempty command GUID, nonblank issuer and valid action/parameter |
| Accepted command | Returns Success and the new position; accepted position overrides later CSV feedback |
| Rejected command | Returns Rejected and preserves the existing position |
| Reset | Clears the override and restores the first baseline position |

Example CSV:

```csv
blade_state
UP
DOWN
```

Without commands, successive `PollFeedback()` calls return UP, DOWN, UP. After an accepted DOWN command, feedback remains DOWN until `ResetScenario()`, `LoadScenario(...)` or a successful reinitialization clears the override. Shutdown marks the device Offline but does not itself clear playback or position.

`LoadScenario()` and `ResetScenario()` do not change lifecycle status. `TrySetPosition()` is a low-level helper that bypasses lifecycle and command-envelope checks. Normal application operations must use the authorized Controls workflow, which confirms the action before calling `Execute()`. A nonblank issuer in the device command is not an authentication check. Cancellation in the Controls workflow sends no command.

## Integration and limitations

- The risk engine consumes the snow-depth telemetry alongside other environmental readings; the sensor does not calculate risk.
- The dashboard, device details and Field Crew view consume shared telemetry rather than manufacturing separate values.
- Blade commands change controller state. They do not change the environmental scenario or prove that snow conditions improved.
- These classes do not implement authentication, confirmation dialogs, command audit logging, dispatch or field-crew assignment. Those are application/core responsibilities.
- Snow-depth playback caches valid values in memory. Neither class watches files for live edits.

## Existing verification

Relevant tests are `SnowDepthSensorTests`, `SnowplowBladeControllerTests` and `SharedDeviceContractTests` in `tests/Watershield.DeviceTests/Keshav`. Controls cancellation/authorization are covered separately by `OperatorControlsTests`.

From the repository root:

```powershell
dotnet test .\tests\Watershield.DeviceTests\Watershield.DeviceTests.csproj -c Release --filter "FullyQualifiedName~SnowDepthSensorTests|FullyQualifiedName~SnowplowBladeControllerTests|FullyQualifiedName~SharedDeviceContractTests"
```

A test-runner connection failure is an execution-environment problem, not a passing test result. Record actual completed results when preparing the final Test Report.
