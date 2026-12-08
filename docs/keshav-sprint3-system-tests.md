# Sprint 3 system checks (T50)

Owner: Keshav Markan. Baseline: `4cd2bd4`, plus the test/data-packaging changes in this commit.

## Automated coverage

`Sprint3ScenarioTests` adds six cases: two checks for each of light snow, heavy snow and freezing rain. It uses the real 13-device factory, scenario CSV files, road map, risk configuration, polling manager, controls, alarm manager and temporary SQLite databases. It does not alter the user's application database or accounts.

### Timed integration check

For each scenario, start the real polling manager at a two-second interval and observe at least three completed cycles. Verify:

- All 13 devices report Online/Ok, with current risk between 0 and 100 for the monitored road. Other roads remain unavailable rather than receiving invented readings.
- The map model uses the same risk result and the Public projection can interpret the monitored road.
- High/Critical risk has an active road alarm.
- A confirmed blade DOWN command and salt 60 command succeed on the polled instances and remain visible on later cycles.
- Cancelling blade UP, rejecting salt 130, and rejecting an unauthorized caller preserve the accepted settings.
- Alarm acknowledgement is submitted through the permitted test operator.
- Telemetry, risk, command and alarm events survive logger shutdown and database reopening.
- Stopping the manager makes all devices Offline.

The test injects an operator permission callback; it does not exercise the login dialog or substitute for role checks with real accounts.

### Full-file replay and fault isolation

Read beyond the longest scenario file using accelerated direct polls (currently 61 cycles per scenario). Check all devices remain healthy and snow depths match the CSV sequence, including wraparound. Then shut down humidity: the other 12 devices must continue reporting, current risk must become unavailable, and the humidity fault must raise a device-health alarm.

Accelerated replay exercises file contents and looping; it is not a two-minute wall-clock stability run or a performance measurement.

## Recorded results

Run date: 2026-12-05. Configuration: .NET 8 Release, Windows. These results are for the current local Sprint 3 baseline, not a future final release.

| Scenario | Three timed polling cycles and SQLite reopening | Accelerated full-file replay and fault isolation |
| --- | --- | --- |
| Light snow | Passed; 108 persisted event records observed | Passed; 61 cycles |
| Heavy snow | Passed; 108 persisted event records observed | Passed; 61 cycles |
| Freezing rain | Passed; 108 persisted event records observed | Passed; 61 cycles |

Execution method: the six committed MSTest methods were invoked directly from a temporary verification runner. All assertions completed. The standard VSTest runner previously timed out while connecting to its test host in this environment; these results are not a successful Test Explorer or solution-wide run.

Run through the normal test adapter on a working development machine:

```powershell
dotnet test .\tests\Watershield.DeviceTests\Watershield.DeviceTests.csproj -c Release --filter "FullyQualifiedName~Sprint3ScenarioTests"
```

## Integrated adapter verification — 7 December 2026

The six scenario cases were rerun successfully through the normal MSTest adapter as part of the integrated solution run: 329 tests passed. Three additional live WPF role-view regression cases also passed, bringing the verified total to 332. This supersedes the earlier environment limitation for this run; it does not complete the manual published-app rehearsal below. See [integration verification](sprint3-integration-verification.md).

## Built-app rehearsal still required

Complete this against the final integrated release candidate after teammate changes are merged. Launch the published executable directly, without Visual Studio. Record the release commit, laptop, date, result and any issue for each check.

| Check | Expected outcome | Final release result |
| --- | --- | --- |
| Start and sign in | Valid account opens the permitted screens; wrong credentials give no access | Not run |
| Three scenarios | Each selected scenario is shown and readings update automatically | Not run |
| Device evidence | Snow depth shows cm, current status/age and recent readings | Not run |
| Controls | Confirm salt 60; cancel blade change; reject salt 130; verify feedback | Not run |
| Alarms | Locate an actual road-risk alarm, acknowledge it with an allowed account and inspect history | Not run |
| Public view | No-login public launch works; shared-session sign activation/clearing appears without internal fields | Not run |
| Field Crew | Assigned user sees the correct route and state; unassigned user sees No active assignment | Not run |
| History and restart | Find the test events, export matching rows, restart and confirm persistence | Not run |
| Shutdown | Close the app cleanly and confirm no polling/app process remains | Not run |

Use observed values rather than promising a particular CSV risk at an arbitrary time. Current gaps, including service-time integration and the complete dispatcher workflow, remain team dependencies. Add discovered defects to GitHub with reproduction steps; do not mark this rehearsal passed from automated model tests alone.

The later [completion status](project-completion-status.md) records linked dispatch, service records, approval/override and response trends. Earlier tables above are historical.
