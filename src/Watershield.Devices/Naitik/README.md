# Warning sign and dispatch controllers

Both controllers implement the shared CSV device lifecycle. Initialization validates the scenario file and starts at its first data row. Polling skips malformed rows and wraps to the first row at the end. A missing or unusable file, or a file with no valid samples, produces a device fault. A command requires a matching target, a command ID and an acting user, plus an initialized controller with a valid sample. The application checks role permissions before forwarding a command.

An accepted command changes in-memory state and is reflected in subsequent polls. Reset, shutdown and scenario reinitialization clear command overrides. The [event logger](../../Watershield.Core/History/README.md) persists command outcomes and telemetry in the application.

## Variable warning sign

The scenario header is `active,message`. The first field is a boolean. An active row requires a supported preset, whereas an inactive row is reported with an empty message. Supported presets are `ICY ROAD AHEAD`, `SLOW DOWN` and `SNOW CLEARING IN PROGRESS`.

| Command | Validation and feedback |
| --- | --- |
| `SetMessage` | Accepts a supported preset after trimming its surrounding whitespace. Activates the sign and reports the preset in subsequent polls. |
| `Deactivate` | Takes no required parameter. Reports an inactive sign and an empty message. |

## Dispatch controller

The scenario header is `vehicle_status,destination_segment`. Status is normalized to uppercase. `AVAILABLE` and `OUT OF SERVICE` require an empty destination. `DISPATCHED` and `RETURNING` require a recognized segment ID.

| Command | Validation and feedback |
| --- | --- |
| `Dispatch` | Requires `AVAILABLE` state and a recognized destination segment. Changes state to `DISPATCHED` for that segment. |
| `Recall` | Requires `DISPATCHED` state. Changes state to `RETURNING` for the same segment. A later valid `AVAILABLE` replay row completes the recall and clears the destination. |

Dispatch feedback identifies the controller through `vehicle_id`, and reports `vehicle_status` and `destination_segment`. End-to-end dispatch still requires a verified mapping among the commanded vehicle, assigned route and moving map marker. Recommendation approval, override and decision logging are tracked as remaining work.

See the [Sprint 1 handoff and TDD evidence](../../../docs/naitik-sprint1.md).
