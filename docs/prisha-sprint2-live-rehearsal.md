# Sprint 2 live release rehearsal

Date: 29 November 2026 (America/Toronto).
Build: published Release application from code revision 66c8913; subsequent commits contained documentation only. User signed in manually with a demo account. This is an agent-operated rehearsal, not a participant session or SUS result.

## Observed results

| Check | Observed result |
| --- | --- |
| Direct executable launch and manual sign-in | Signed-in WATERSHIELD window opened from the published output folder. |
| Live telemetry | All 13 devices reporting; reading timestamps and values advanced. |
| Humidity selection | Selected Humidity sensor; selection remained while readings refreshed. Status ONLINE, percentage value/unit, age, last-valid time and no-current-error text displayed. |
| Recent history and trend | Numeric humidity metric showed 20 readings; scrolling/keyboard traversal exposed the plotted trend and history table. |
| Keyboard shortcuts | Alt+N focused the numeric metric selector; Tab brought the history area into view. Alt+M opened Map; Alt+C opened Controls. Focus outlines were visible. |
| Map integration | 20 road segments; current risk/conditions shown for the reporting road, unavailable labels for roads without readings, and a vehicle marker. |
| Command cancellation | Reviewed route R-02 then chose No. Feedback: Command cancelled. Device unchanged. |
| Unknown route | Entered R-99, reviewed and confirmed. Feedback: Rejected; Route assignment rejected. Telemetry continued reporting an allowed route. |
| Allowed route | Entered R-02, reviewed and confirmed. Feedback: Success; State R-02; Route assigned. |
| Scenario switching | Heavy snow and Freezing rain switched without a reported startup error; both showed all 13 devices reporting. |
| Alarm Centre | Opened active alarm details and recommendations. Acknowledge selected updated state to Acknowledged and displayed the demo account and acknowledgement time. |

## Limits and follow-up

The simulation's unassigned route can change with CSV polling, so a pre-assignment telemetry change is not evidence of a command being sent. Cancellation was verified using explicit cancellation feedback. The accepted route command produced explicit success and assigned-state feedback.

View-only permissions and permission revocation are covered by automated tests, but a second view-only account was not manually signed in during this rehearsal. Full keyboard-only completion of every shared-component workflow has not been established by the shortcut checks above. Rehearse the exact presentation sequence and display scaling before the demo.

Five independent participant sessions, task metrics/SUS and teammate review are still required. Do not count this rehearsal as one of the five participants. Review was requested on PR #26: https://github.com/marrkann08-max/CSCN72030-Sec3-Group3/pull/26 .
