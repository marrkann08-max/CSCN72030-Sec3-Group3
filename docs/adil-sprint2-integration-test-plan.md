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
- `MainWindow` receives the authenticated username, control permission callback and acknowledgement permission callback from the login startup path.
- `MainWindow.AlarmChanged` forwards `AlarmManager.Changed` events for Naitik's persistent `EventLogger` integration.

The combined application now supplies authenticated permissions and logs alarm transitions through Naitik’s EventLogBindings and EventLogger to SQLite. Verify raise, acknowledgement and clear records after restart; the alarm list itself remains an in-memory view for the current session.
