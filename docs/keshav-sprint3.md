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

## Change 2: T46 field-crew view (US-17)

Field Crew users get a read-only **My route** window automatically after sign-in, with a button to reopen it. It shows their explicitly assigned route roads on a map, the assigned vehicle's trusted status/position, blade and salt state, and active road-risk alarms filtered to those route roads. Critical alarms are shown first. Cleared alarms and alarms for other roads are excluded.

No assignment shows **No active assignment**. Missing/stale equipment readings show **Unavailable**. A different vehicle ID cannot supply another vehicle's status or position. If the route controller reports a different route from the saved assignment, the screen keeps the assigned route and clearly asks the crew member to confirm the mismatch with the dispatcher. It does not silently replace the assignment using baseline CSV playback.

### Set up and demonstrate

1. Sign in as Administrator and use **Manage users** to create a Field Crew account with a password of at least 12 characters.
2. Wait for the first polling cycle, then open **Assign crew**. Enter that exact crew username, select the vehicle and its route/blade/salt controllers, choose R-01 or R-02, and select the mapped roads that make up its route. Save the assignment.
3. Sign out and reopen the built application. Sign in with the Field Crew account. **My route** opens automatically and shows the saved assignment. Use a route containing the monitored road to demonstrate its road-risk alarm when the scenario raises one.
4. Sign in using a different, unassigned Field Crew account to demonstrate **No active assignment**.
5. An Administrator can remove an assignment using **Assign crew**. A running crew view clears the assignment on the next polling cycle.

Assignments persist in the user's local WATERSHIELD application-data folder as `crew-assignments.json`, separate from credentials. No accounts or assignments are pre-created by this change. Administrator changes are submitted to the existing audit logger. File updates use a temporary file and replacement; invalid updates preserve the existing assignment. The crew view has no equipment command or alarm-acknowledgement buttons, and only Administrators can manage assignments.

This prototype requires an explicit equipment binding because the existing GPS, blade, salt, and route controllers do not share vehicle-ownership metadata. The assignment records which road segments belong to the chosen route. Automatic synchronization with a complete dispatcher workflow is a separate team integration task, not claimed by this change.

### Verification

- Thirteen new acceptance cases cover assignment display/isolation, three unauthorized roles, route-alarm filtering, stale readings, vehicle identity, differing route feedback, missing roads, persistence/removal, administrator-only updates, and corrupt assignment files.
- All 22 Public/Field Crew acceptance cases passed using their MSTest methods directly. The standard test runner's earlier local connection failure remains unresolved; this is not a completed solution-wide Test Explorer run.
- A real light-snow CSV snapshot supplied vehicle, route, blade/salt and route alarms to the WPF crew screen; its rendered layout was inspected. The view contains only read-only data and no command buttons.

## Change 3: T55 snow-depth and blade documentation

Added XML documentation to the public device APIs and expanded the device-folder README with CSV formats, lifecycle, telemetry keys/units, command validation, looping/override/reset behaviour and integration responsibilities. Documentation explicitly describes the snow-depth header/cache limitations and low-level helpers that do not perform application authorization. No executable behaviour changed.

## Change 4: T50 automated scenario checks

Added six real-data system checks across all three scenarios. They exercise the polling cycle, risk/map/public projection, accepted/cancelled/rejected commands, alarms, asynchronous SQLite persistence, full-file replay and fault isolation. Actual results and the remaining final built-app checklist are recorded in `keshav-sprint3-system-tests.md`.

## Remaining Keshav work

- T50: complete and record the final built-app rehearsal after team integration. The current automated scenario checks are complete, but they do not establish final GUI acceptance.
- T62: final group demo script and rehearsal after integration.

Keep each delivery as a separate reviewable commit. Do not mark UX sessions, system runs, or rehearsals complete until they have actually taken place.
