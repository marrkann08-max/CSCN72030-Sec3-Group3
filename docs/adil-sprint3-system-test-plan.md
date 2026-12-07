# Adil Sprint 3 system-test plan

## Setup

1. Build `WATERSHIELD.sln` in Release on Windows with the .NET 8 SDK.
2. Launch `src/Watershield.App/bin/Release/net8.0-windows/Watershield.App.exe` and sign in with an Administrator account. Keep the Alarm Centre open during alarm checks.
3. Confirm the status bar reports 13 devices reporting and the active-scenario label agrees with the selected scenario.
4. For each scenario below, select its pill once, wait for a completed poll, and record the displayed device health, road readings, road-risk score/level, alarm transitions, and active scenario.
5. For controller feedback, use Controls: select each device, submit one valid command, then one invalid command. Confirm the result text identifies acceptance/rejection and the telemetry reflects only accepted commands.

## Scenario cases

| Scenario | Expected first-cycle readings | Expected risk | Expected operator response |
| --- | --- | --- | --- |
| Light snow | Friction 0.55; road WET; snow 2.0 cm; surface −5.7 °C | High | High-risk alarm is raised; no device is faulted |
| Heavy snow | Friction 0.38; road SNOW; snow 8.5 cm; surface −10.7 °C | Critical | Critical-risk alarm is raised; acknowledgement identifies the signed-in user |
| Freezing rain | Friction 0.35; road WET; snow 0.5 cm; surface −2.7 °C | High | High-risk alarm is raised; road condition can progress to ICE on later rows |

For every scenario, repeat the selection after another scenario has run. Playback should restart at row 1. Confirm the map, device list, risk dashboard, alarms, and controls all reflect the same scenario device set. Leave playback running past the 50th row and confirm it returns to row 1.

## Invalid-data and controller cases

- Temporarily rename a required scenario file, select that scenario, and confirm the message names the missing file, the former scenario remains active, and its selector pill remains selected. Restore the file.
- Temporarily change a required CSV header, attempt the switch, confirm it fails with the affected file named and preserves the former scenario and its polling, then restore the header.
- In a disposable copy of a sensor CSV, insert a malformed data row between valid rows. Confirm the app remains responsive, reports the invalid row/device event, and healthy devices continue polling.
- Exercise each controller with one accepted and one rejected command. Confirm the controller supplies result feedback, invalid commands preserve the last accepted setting, and no second polling loop appears after repeated scenario changes.

## Settings cases

- As Administrator, open Settings, change polling from 2 to 5 seconds, and confirm the next scheduled cycle follows the new interval without restarting the app.
- Enter 0 and save. Confirm a clear 1–60 validation message and that the previous interval remains active.
- Change risk boundaries to valid ordered values and confirm the next risk cycle uses them.
- Enter unordered thresholds and confirm rejection without changing the previous working settings.
- Restart the app and confirm accepted values persist.
- Inspect History > Audit for one entry per accepted setting change with the signed-in username, UTC timestamp, setting name, old value, and new value.
- Sign in as a non-administrator, confirm Settings is unavailable, and verify a direct service save attempt is rejected.

## Result recording

Record each check in `docs/adil-sprint3-system-test-results.md` with the date, build identifier, tester, observed values, pass/fail, and evidence. An automated test result does not substitute for the built-app walkthrough above.
