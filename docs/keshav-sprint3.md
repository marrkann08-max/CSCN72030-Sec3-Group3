# Keshav Sprint 3 delivery

## Change 1: T46 public road conditions (US-18)

The public screen shows only road name, a plain-language current condition, recorded service time, and an approved active road warning. It does not expose device identifiers, operator names, telemetry packets, or command controls. Missing or stale condition evidence is unavailable rather than clear. A historical risk score cannot make current conditions appear valid.

Open the built app without credentials:

```powershell
& ".\src\Watershield.App\bin\Release\net8.0-windows\Watershield.App.exe" --public
```

Public mode does not initialize the authentication database. It replays the light-snow simulation and polls automatically every two seconds. This is a separate local simulation, not a network feed from another running process.

For a shared-session demonstration, sign in normally and select **Public view**. This window uses the operator session's existing polling snapshots, including changes to the warning sign. Activate an approved warning sign, observe its public message, then deactivate it and observe its removal. Neither window needs a second device set in this mode.

The current scenario monitors the first mapped road; other roads stay unavailable. Roads without a recorded service time display **No recorded service**. Live service-event integration is still a team dependency; this change does not invent service timestamps or claim the whole US-18 story complete.

### Verification

- Release WPF application build passed with no warnings or errors.
- Nine acceptance cases passed using the committed MSTest methods directly: four condition translations, historical-only risk, stale condition, sign activation/clearing, restricted public fields and warning text, and isolation of unmonitored roads.
- A WPF construction check confirmed four explicit read-only columns and disabled automatic column generation.
- The standard test-runner invocation hung in this environment after discovery. The direct assertion check is not a substitute for a completed solution-wide Test Explorer run.

## Remaining Keshav work

- T46 / US-17: authenticated field-crew view, explicit user/vehicle/route assignment, route alarms and no-assignment handling.
- T50: record full light-snow, heavy-snow and freezing-rain system-test results against the final integrated build.
- T55: finish snow-depth and blade class documentation.
- T62: final group demo script and rehearsal after integration.

Keep each delivery as a separate reviewable commit. Do not mark UX sessions, system runs, or rehearsals complete until they have actually taken place.
