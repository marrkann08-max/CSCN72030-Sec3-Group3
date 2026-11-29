# Prisha Sprint 2 interface design

T35 defines the proposed interface for a winter operations dispatcher. T36 will implement and test it. These wireframes use illustrative data. Live alarm, map, telemetry and session behavior depends on the shared team modules.

Open [the screen wireframes](prisha-sprint2-design/wireframes.svg) in a browser. Each panel represents a screen within the same application shell.

## Shared shell and navigation

The navy header contains WATERSHIELD, the visible label “Simulated data — prototype”, the authenticated username and last telemetry cycle time. Before authentication, show “Preview viewer”. A missing timestamp displays an em dash.

The left navigation contains Dashboard, Devices, Map and Controls in that order. Highlight the current destination with teal and a visible selection marker. The bottom status bar reports connection or startup errors and the current device-health summary. Controls are available only when the authenticated permission callback allows access. Recheck permission when sending commands.

## Dashboard

Place an alarm banner first, followed by four summary cards for device health, highest current road risk, vehicle availability and weather. Below them, place a road-risk table and active-alarm list. Include segment, score, level and any separately labelled historical assessment in the risk table.

Order active alarms by severity, acknowledgement state and newest raised time. Cleared alarms disappear from the active list. Critical alarms remain labelled Critical in addition to their red treatment. Until the alarm integration is connected, show “Alarm feed not connected”. After connection, an empty feed shows “No active alarms”.

Display unavailable current risk as “Unavailable”, with no current numerical score. Label old risk explicitly as historical. Show a meaningful empty state when there are no current weather or vehicle readings.

## Device panel

The device list contains name, device ID, status, values with units and age in seconds. Keep the selected device selected across telemetry updates while it still exists. If it disappears, select the first available device. An empty list displays “No devices available”.

The details area contains the selected device name and ID, last valid local timestamp, latest error, numeric metric selector, trend and up to 20 previous readings. History columns contain local time, values with units and quality. Status labels are ONLINE, STALE, FAULT and OFFLINE. Show the last valid time for stale data.

Plot only finite numeric values from usable readings. Keep units visible in the trend label and expose the same readings in the history table for people who cannot interpret the chart. A constant series is a horizontal line. Missing numeric history shows explanatory text.

## Map

Reserve the content area for Hassnain's reusable map component. Show a legend with text labels for risk levels and unavailable data. Selecting a road exposes its ID, current risk score and level, update time and supporting information from the map component. Use “Map unavailable” and a useful error when its data cannot load. Historical information must remain visibly labelled.

## Controls

Host Keshav's OperatorControlsPanel. It selects a device and action, accepts a parameter, asks for confirmation describing device/action/effect, and displays outcome and returned state. Cancelling confirmation sends no command.

Examples include blade UP/DOWN, salt output 0–100 in steps of five, a predefined route, approved warning messages, and dispatch actions. Source actual actions and allowed values from the shared integration. The design must allow an invalid route to be submitted for validation feedback. The controller remains responsible for validating commands.

Permission changes remove access to Controls and return the user to Dashboard. UI access restriction complements the command layer's permission checks.

## Visual specification

| Element | Specification |
| --- | --- |
| Font | Segoe UI |
| Body and table content | 16 WPF device-independent units |
| Section headings | 20, semibold |
| Application heading | 24, bold |
| Header and navigation | Navy #112B42 |
| Selected navigation and primary action | Teal #006C78 |
| Background | #F3F6FA |
| Cards | White, #DCE5EE border, 8-unit corner radius |
| Main text | #142C44 |
| Secondary text | #3B5067 |
| Critical | #B42318 with an explicit Critical label |
| High or stale | #8A4B00 with a text label |
| Fault, offline or unavailable | #596579 with a text label |
| Spacing | 8-unit spacing increments; 16–24-unit content padding |
| Tables | 36-unit minimum row and header height; allow row expansion for wrapped values |
| Focus | Visible contrasting outline on navigation and input controls |

## Responsive behavior and accessibility

Target 1366×768 and 1920×1080. Support a 900×600 minimum window with scrolling. The wireframe illustrates a two-column wide layout. At smaller sizes, stack summary cards and details so values and action buttons remain accessible. Device tables support horizontal scrolling when necessary, and long values can wrap in the details panel.

Tab follows header controls, navigation, page content and actions. Arrow keys move within navigation and tables. Enter activates a focused action. Confirmation dialogs support keyboard confirmation and cancellation. Give inputs and trend selectors visible labels and accessible names. Preserve keyboard focus when telemetry updates. Use labels alongside colour and show timestamps and units consistently.

## T36 acceptance checks

- Applying a snapshot updates summaries and readings while preserving a valid device selection.
- Stale devices show STALE and their last valid reading time.
- Selecting a device shows at most 20 readings and a usable numeric trend or an explanatory empty state.
- Critical active alarms appear before lower severity alarms, and cleared alarms leave the active list.
- A session without control permission cannot open Controls. Revoking permission closes that page.
- A failed startup shows an actionable message without presenting placeholder readings as live data.
- At both target resolutions, navigation, tables and actions remain reachable by keyboard and scrolling.

## Integration ownership

| Dependency | Owner and connection |
| --- | --- |
| Telemetry snapshots and polling | Hassnain supplies TelemetryManager, SystemManager and DeviceFactory |
| Road map | Hassnain supplies the reusable component and map data |
| Risk assessment | Keshav supplies RiskEngine and configured thresholds |
| Operator controls | Keshav supplies OperatorControlsPanel and shared action/session types |
| Alarm feed | Adil supplies real alarms through ApplyAlarms |
| Authentication | Naitik supplies authenticated identity and permission callbacks |

T35 delivers layouts and design rules. Runtime acceptance checks belong to T36. T44 will specify real participant sessions, task metrics and SUS collection. Visual checks at target resolutions, keyboard checks, alarm integration and authenticated access must be recorded after implementation. They have not been completed by producing these wireframes.
