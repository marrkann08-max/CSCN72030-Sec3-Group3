# Adil Sprint 2 integration test plan (T43)

Run these checks against the combined application after the team's modules are connected.

| Check | Action | Acceptance evidence |
| --- | --- | --- |
| Risk to alarm | Poll readings that produce High or Critical risk | Correct alarm appears by the next two-second polling cycle |
| Persistent condition | Poll the same hazardous condition repeatedly | One active alarm exists for that road |
| Acknowledgement | Authorized user acknowledges an alarm | State, username, and timestamp update |
| Access control | Viewer attempts acknowledgement | Request is rejected and alarm is unchanged |
| Recovery | Supply valid readings below High risk | Alarm clears and remains in history |
| Missing data | Remove required readings during an active alarm | Alarm stays active and reports unavailable evidence |
| Critical reminder | Leave a Critical alarm unacknowledged for 60 seconds | Reminder appears in the Alarm Centre |
| Recommendations | Supply available and busy vehicle positions | Nearest available vehicle is suggested; no command executes |
| Persistent logging | Raise, acknowledge, clear, then restart | Stored events retain all transitions |

## Connection points

- `SystemManager.CycleCompleted` is connected to `AlarmCentreWindow.Update` for every two-second snapshot.
- `MainWindow(string user, Func<string, bool> canAcknowledge)` accepts the authenticated identity and permission check. The default preview constructor denies acknowledgements.
- `MainWindow.AlarmChanged` forwards `AlarmManager.Changed` events for Naitik's persistent `EventLogger` integration.

The current application does not have an authenticated login/session provider or persistent alarm event logger. The default preview path therefore denies acknowledgement, and restart persistence remains dependent on the logger integration. These are team connection tasks; the alarm module retains transitions in memory for the running session.
