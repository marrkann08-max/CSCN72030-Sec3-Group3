# Sprint 3 GUI reference and verification (T57 / T53)

Baseline: main 2666eff; working branch prisha/sprint3. This documents the currently integrated operator shell. Keshav's separate sprint3 branch has not been merged into main; Public/Field Crew screen documentation and checks remain pending integration. Do not replace those screens with this shell.

## Screens and navigation

| Screen | Delivered behaviour | Source |
| --- | --- | --- |
| Sign in | User signs in manually; authenticated permissions determine available navigation/actions. | App.xaml.cs, Security/NaitikWindows.cs, AuthService |
| Dashboard | Device health, current risk, vehicle availability, weather, prioritized active alarm headline, road assessments and alarms. Missing feeds/readings are labelled. Critical banner has warning icon, accessible name and red border. | DashboardViewModel, MainWindow.xaml |
| Devices | Read-only device grid with name/ID/status/values/units/age; selected device last-valid time/error; numeric metric selector, latest-20 trend and history table. | DeviceRow and DashboardViewModel |
| Map | Hosts Hassnain's reusable map; roads, risk availability, vehicle locations and selected-road details. | MapHost and Mapping components |
| Controls | Hosts Keshav's existing shared panel; device/action/value, review/confirmation, result feedback. Service permissions remain authoritative. | OperatorControlsPanel and OperatorControls |
| Alarm Centre | Opens shared active alarms/recommendations and permitted acknowledgement. | AlarmCentreWindow, AlarmManager |
| History / Manage users / Sign out | Added according to permission by ConfigureServices; history uses persistent records; sign-out ends the session. | NaitikIntegration.cs |

## Wireframe matching the operator shell

```text
+------------------------------------------------------------------+
| WATERSHIELD | Light snow / Heavy snow / Freezing rain | Last update |
|                                      User | permitted actions     |
+------------+-----------------------------------------------------+
| Dashboard  | [warning symbol if Critical] Severity/source/message |
| Devices    | Device health | Highest current risk | Vehicles      |
| Map        | Current weather                                    |
| Controls*  | Road risk table                                    |
|            | Active alarms table                                |
+------------+-----------------------------------------------------+
| Reporting/error status                         Polling interval   |
+------------------------------------------------------------------+
* Controls hidden without control permission.
```

```text
Devices: [name | ID | status | values with units | age]
         Selected device name
         Last valid reading / current error
         Numeric metric selector
         Trend and numeric range with units
         Latest 20 readings: local time | values/units | quality
```

Screenshots must be labelled with build and scenario and captured from the actual delivered app after final integration. Offscreen test fixtures are not participant or live-telemetry screenshots. Existing Sprint 2 wireframes express design intent; this reference describes the currently shipped navigation.

## Data flow and freshness

SystemManager owns the shared device set and two-second polling cycle. TelemetryManager supplies immutable DeviceSnapshot entries with quality, latest packet, history, age and errors. MainWindow applies SystemSnapshot on the UI dispatcher; DashboardViewModel updates existing DeviceRow instances to preserve selection. DeviceRow formats invariant values and units and derives last-valid time from valid history. TelemetryManager uses three intervals as the freshness limit; the UI displays the core-provided status and age instead of inventing freshness independently.

DashboardViewModel summarizes trusted current readings/risk. Unavailable assessments are distinct from historical scores. ApplyAlarms filters cleared alarms and orders Critical before High and lower severity, then acknowledgement/time. HasCritical controls the warning symbol. AlarmManager remains responsible for lifecycle and acknowledgement, not the shell.

## Class responsibilities

- MainWindow: composed shell, UI-thread updates, scenario lifecycle, hosted map/controls and session callbacks. Never implements a separate command dispatcher.
- DashboardViewModel: observable page/selection/summaries/alarms/history/metric state. SetSession prevents unauthorized Controls navigation and returns to Dashboard when access is revoked.
- DeviceRow: per-device display projection with change notification, name, status, value/units, age, error and last-valid time. Update rejects a snapshot with a different device ID.
- ReadingRow / RiskRow / AlarmRow: display records, not independent sources of operational truth.
- NaitikIntegration: connects shared authentication, event logging, history and authorized account actions.

## Keyboard and role behaviour

Navigation access keys: Alt+D Dashboard, Alt+M Map, Alt+C Controls (when authorized); Alt+N focuses numeric metric. Devices and Dashboard share D as an access key, so use Tab/arrow navigation to select Devices unambiguously. Tab/Shift+Tab traverse controls; arrows navigate lists; confirmation supports standard dialog keys. Inspect visible focus in the final live build; automated binding tests are not a full keyboard usability session.

Controls visibility is bound directly to CanAccessControls before first render. The role service independently validates command/acknowledgement permission. History and user-management buttons are permission-dependent. Do not grant access merely for visual testing.

## Defect register

| Issue | Evidence/reproduction | Impact | Change and retest | Status |
| --- | --- | --- | --- | --- |
| #27 https://github.com/marrkann08-max/CSCN72030-Sec3-Group3/issues/27 | Active Critical alarm on main renders text/border without warning symbol. | Missing redundant visual cue required by US-2. | Named warning symbol bound to HasCritical. Regression verifies initial hidden, Critical visible with accessible name, High hidden and cleared hidden. Banner inspected at 1366x768 and 1920x1080 with a synthetic Critical alarm. | Fixed on branch; teammate/live final-build review pending. |

The Critical regression failed before implementation and passed afterward. All 37 Prisha GUI tests passed in Release, including existing target-resolution, selection and permission tests. Synthetic offscreen banner inspection establishes icon fit only; it does not establish complete final-build layout or participant success. Full suite/build and live session evidence should be recorded at final delivery.

## Human work still pending

T51 pilot and instruction revision; T60 hosted session, required attendance and every-member external-project participation; US-22 five participants/SUS or an agreed requirement change; observations/summary/fix retests; final integrated Public/Field Crew checks; real screenshots for Keshav; verified results for Naitik. No PR or final completion claim until these limitations are disclosed and the built affected flows have been verified.

Release verification on 5 December 2026: all six suites passed, 287 total tests (108 + 14 + 37 + 50 + 41 + 37), zero failures. Release publish succeeded. Live sign-in and final built-app rehearsal are pending user assistance. This is engineering evidence only, not pilot/session data.
