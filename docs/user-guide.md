# WATERSHIELD user guide

WATERSHIELD watches simulated winter road conditions around Kitchener, scores each road's risk, raises alarms, and
lets authorized staff send commands to simulated equipment (plow blade, salt spreader, route, warning sign, dispatch).

> **Simulated data — prototype.** This label is shown in the header at all times. Every reading comes from scenario
> files, not real sensors, and no command reaches real equipment. The app is a course prototype, not for real road
> operations.

This guide describes the features in the current local completion candidate. Features that aren't delivered yet are listed under
[Remaining verification and approval](#remaining-verification-and-approval).

To install or build the app, see the [build guide](build-guide.md).

*Screenshots: build `7877809` (main after PR #30), heavy-snow scenario unless noted. Captured from the real app windows using demo
accounts `admin.demo` and `crew.demo` on a throwaway database.*

---

## 1. First-time setup and signing in

![Sign-in window on first start](user-guide/01-sign-in.png)

**First start on a PC:** the window says *"First start: choose the initial Administrator username and a password of at
least 12 characters."*
1. Type the username and password you want for the Administrator.
2. Click **Sign in / first-time setup**.
3. That account is created and signed in.

Keep this password safe. There are no built-in demo accounts and no password reset.

**Every time after that:** enter your username and password and click **Sign in / first-time setup**.
- Usernames aren't case-sensitive.
- If the details are wrong, you'll see *"Username or password is incorrect."*

### Roles

The Administrator creates other accounts with **Manage users** (username, a 12–256 character password, and a role).

| Role | Dashboard, Devices, Map, Alarm Centre | Controls (send commands) | Acknowledge alarms | History and CSV export | Manage users | Settings |
| --- | --- | --- | --- | --- | --- | --- |
| Operator | ✔ | Blade, salt and signs | ✔ | — | — | — |
| Dispatcher | ✔ | ✔ | ✔ | — | — | — |
| Field Crew | ✔ | — | — | — | — | — |
| Administrator | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ |

Screens and buttons you aren't allowed to use are hidden. The app also checks permission again when you act, so a
hidden action can't be triggered another way.

Click **Sign out** (top right) to end your session. This closes the app.

---

## 2. The main window

Along the top:
- **Header:** the scenario switcher, the **last update** time, the **active scenario** and the **Simulated data — prototype** label.
- **Session bar:** your username and the buttons your role allows (**Alarm Centre (n)**, **History**, **Manage users**, **Settings**, **Sign out**).

On the left: the **Dashboard**, **Devices**, **Map** and **Controls** tabs.

At the bottom, the **status bar** shows device health (e.g. *"All 171 devices reporting"*), any faulty devices or errors
in red, and the polling interval (e.g. *"Polling every 2 s"*).

Readings refresh automatically, every **2 seconds** by default (an Administrator can change this in
[Settings](#9-administrator-settings)). You never need to refresh by hand.

**Keyboard:**
- Alt+D for Dashboard, Alt+M for Map, Alt+C for Controls.
- Tab and Shift+Tab move between controls; arrow keys move within lists and tables.

### Switching scenario

Click **Light snow**, **Heavy snow** or **Freezing rain** in the header.
1. The app first checks that all 13 of the new scenario's files exist and have the right headers.
2. Only then does it stop the current devices and start the new ones. The screens refresh within a couple of seconds,
   and **Active scenario** updates.

If a file is missing or broken, the app **stays on the current scenario**. The selection snaps back, and the status bar
says *"Could not switch scenario. …"* with the file that's wrong. The scenario buttons are disabled while a switch is
happening.

---

## 3. Dashboard

![Dashboard in heavy snow with a Critical alarm](user-guide/02-dashboard.png)

- **Alarm banner:** the most important active alarm. A **Critical** alarm has a red border and a ⚠ warning icon.
- **Device health:** how many of the 171 device instances are online.
- **Highest current risk:** the worst road score right now, e.g. *93 / Critical*.
- **Vehicles:** how many plows are reporting and how many are available.
- **Current weather:** air temperature, wind speed and precipitation from the weather station.
- **Road risk:** every road's score and level. **Unavailable** with "—" means the road can't be scored right now. Any
  older score is shown separately under **Historical assessment**.
- **Active alarms:** Critical first, then by acknowledgement and time.

Risk levels by default: **Normal** below 40, **Elevated** 40–59, **High** 60–79, **Critical** 80 and above. An
Administrator can change these boundaries in [Settings](#9-administrator-settings).

---

## 4. Devices, history and trends

![Devices list with the road temperature sensor selected](user-guide/03-devices.png)

The table lists all 171 device instances with their name, ID, **status**, latest values with units, and **age** (seconds since
the reading). Click a device to see more below the table:

![Trend and latest 20 readings for the selected device](user-guide/03b-device-history.png)

- **Last valid reading** time and any **current error**.
- **Numeric metric:** pick which value to chart (for example wind speed on the weather station).
- **Trend:** a line chart of that value.
- **Latest 20 readings:** local time, values with units, and quality.

The selected device stays selected while readings update.

### What the statuses mean

| Shown as | Meaning | What to do |
| --- | --- | --- |
| **ONLINE / Ok** | Fresh, trusted reading | Nothing |
| **STALE** | The last reading is 6 s or more old (3 missed polls). The last valid time is shown. | Usually clears by itself. If it stays, check the status bar. |
| **FAULT** | The device couldn't be read, its data file is missing or broken, or it has no valid rows | See [Common messages](#10-common-messages-and-what-to-do). Other devices keep working. |
| **OFFLINE** | The device isn't running, e.g. during a scenario switch | Wait a moment |

Stale and faulty readings are never used for risk scores or plow positions on the map.

---

## 5. Map

![Live road map with Fairway Rd N selected](user-guide/04-map.png)

- **Road list (left):** worst risk first. Type in **Search street or ID** to filter; press Ctrl+F to jump there and
  Esc to clear. Click a road to select it and zoom to it.
- **Map (middle):**
  - Roads are coloured by risk level, as shown in the legend chips (each chip has a count).
  - **Grey dashed** roads are Unavailable.
  - A teal circle marks a road where sensors report.
  - Navy labels (e.g. **PLOW-04**) show plow positions.
  - Hover over anything for a tooltip.
- **Moving around:** scroll to zoom, or use **+**, **−** and **fit**; drag to move; click a road to see its details.
  The keyboard also works: + to zoom in, − to zoom out, 0 to fit.
- **Details card (right):**
  - The risk badge and score bar.
  - The six **Conditions** the score is based on.
  - **Last serviced** time.
  - The three **nearest plows** with their distance to the road.

Notes:
- In this build only **Fairway Rd N (23084)** has sensors, so the other 19 roads always show **Unavailable**. That's expected.
- Last-service times aren't recorded yet, so the card says *"No recorded service"*.
- A plow only appears when its GPS reading is current and trusted.

---

## 6. Alarm Centre

![Alarm Centre with an active Critical alarm](user-guide/06-alarm-centre.png)

Click **Alarm Centre (n)**; the number is how many alarms are active.

- **Raising and clearing:** an alarm is raised when a road's risk reaches **High** (60 or more), escalates if it becomes
  **Critical**, and clears when the road drops below High. There is one active alarm per road. If the road's data
  becomes unavailable, the alarm stays active rather than clearing.
- **Details:** select an alarm to see its value, when it was raised, who acknowledged it, and a **suggested action**.
  Suggestions are advice only; nothing is sent automatically.
- **Acknowledging:** click **Acknowledge selected**. Your name and the time are recorded. Field Crew can view alarms
  but can't acknowledge them.
- **Reminder:** if a **Critical** alarm isn't acknowledged within 60 seconds, the details show
  *"CRITICAL REMINDER: acknowledgement overdue."*
- **Include cleared alarms:** tick this to also see alarms that have already cleared.

---

## 7. Controls: sending equipment commands

![Operator controls](user-guide/05-controls.png)

Available to Operator, Dispatcher and Administrator.

1. Pick a device on the left: **Snowplow blade**, **Salt spreader**, **Snowplow route**, **Variable warning sign** or
   **Winter operations dispatch**. The top line shows its latest telemetry.
2. Choose an **Action** and check or enter the **Value**. The hint under the box tells you what's allowed.
3. Click **Review command**. A **Confirm command** box shows the device, action, value and effect, and asks *"Send this command?"*
   - **Yes** sends the command. The result (success or rejection with the reason) and the device's new state appear
     under the form, and show in telemetry on the next update.
   - **No** cancels it: *"Command cancelled. Device unchanged."* Nothing is sent.

| Device | Actions | Allowed values |
| --- | --- | --- |
| Snowplow blade | Raise blade / Lower blade | UP / DOWN |
| Salt spreader | Set salt output | 0 to 100 %, in steps of 5 (e.g. 60) |
| Snowplow route | Assign route | R-01 or R-02 |
| Variable warning sign | Activate warning / Clear warning | ICY ROAD AHEAD, SLOW DOWN, SNOW CLEARING IN PROGRESS |
| Dispatch | Dispatch plow / Recall plow | Destination R-01 or R-02 (the plow must be available); recall only when dispatched |

Invalid values are rejected with a reason, for example *"Rejected · Enter 0 to 100 % in steps of 5."*, and the device is
left unchanged. Every attempt, including cancelled ones, is recorded in History.

---

## 8. History search and CSV export (Administrator)

![History window](user-guide/07-history.png)

Click **History**. Everything the system records is here: sampled telemetry, risk, alarm changes, commands, sign-ins
and account changes.

1. Set **From UTC** and **To UTC**, and optionally an **Exact source** (a device or segment ID such as `road-temp` or
   `23084`), a **Severity** and a **Type**.
2. Click **Search**. Results show 100 rows per page; use **Previous** and **Next**.
3. **Export filtered CSV** saves *every* matching row (all pages) to a `.csv` file you choose (default
   `watershield-history.csv`).

The **Time (Eastern)** column shows local Eastern time. The filters and the CSV use **UTC**, as labelled in the window.
If nothing matches, the window says so.

---

## 9. Administrator settings

![Administrator settings](user-guide/09-settings.png)

Click **Settings** (Administrators only). You can change:

| Setting | Allowed values | Default |
| --- | --- | --- |
| Polling interval | Whole seconds, 1 to 60 | 2 |
| Elevated risk threshold | 1 to 99 | 40 |
| High risk threshold | Above Elevated | 60 |
| Critical risk threshold | Above High, up to 100 | 80 |

Click **Save settings**:
- **Valid values** are saved and take effect straight away: polling uses the new interval from the next cycle (no
  restart), and risk levels use the new thresholds. The status bar shows the new *"Polling every n s"*.
- **Invalid values** are rejected with the reason, and nothing changes:

![Settings rejecting a polling interval of 0](user-guide/10-settings-rejected.png)

Every change is recorded in **History** (source *SystemSettings*, type *Audit*) with your name and the old and new
values, e.g. *"Changed PollingIntervalSeconds: 2 -> 5"*.

Settings are stored in `settings.json` in the app's data folder (see the build guide). Until a first save, the
thresholds come from `data/config/risk.json`.

Saved settings apply to every signed-in role. Only Administrators can open the editor or save changes.

---

## 10. Common messages and what to do

| Message | What it means | What to do |
| --- | --- | --- |
| *Username or password is incorrect.* | Wrong details | Check caps and try again. Ask an Administrator to create a new account if needed. |
| *Could not sign in. …* | Setup or database problem (e.g. password too short on first setup) | Read the reason. On first setup, use a password of 12 or more characters. |
| Saved settings could not be loaded | Saved JSON is damaged or outside allowed limits | Validated defaults are active. An Administrator can review and explicitly save settings; the original file is preserved until that save. |
| Device shows **FAULT**, status bar lists it in red | That device's data couldn't be read | The others keep working. Switch scenario, or check the device's CSV is in `data\scenarios\…` next to the exe. |
| *Could not switch scenario. …* | A file the new scenario needs is missing or broken; the message names it | The app stays on the current scenario. Restore the file (or the whole `data` folder) and try again. |
| Map area empty and status bar stuck on *Starting devices…* with a red error | The app couldn't start at all, usually because `data\map\roads.geojson` or `data\config\risk.json` is missing | Make sure the whole `data` folder was copied with the app (see the build guide). |
| *Polling problem: …* | One update cycle failed | Polling continues by itself. If it repeats, restart the app. |
| Road shows **Unavailable** | Not enough fresh, trusted readings to score that road | Wait for fresh readings or check the affected road's faulty/stale devices. |
| *Device is not online. Restore its connection before sending a command.* | The controller isn't running | Wait for it to come back (e.g. after a scenario switch) and retry. |
| *Your current session cannot control this device.* | Your role can't send commands | Sign in as an Operator, Dispatcher or Administrator. |
| *The alarm service is not ready.* | Alarm Centre opened before the first update | Wait a couple of seconds and try again. |
| *Polling interval must be a whole number from 1 to 60 seconds.* | Invalid value in Settings | Enter a whole number from 1 to 60. |
| *Administrator access is required to save settings.* | Your account isn't an Administrator | Ask an Administrator to make the change. |

---

## 11. Field Crew view

![Field Crew signed in: no Controls tab and no History](user-guide/08-field-crew.png)

A **Field Crew** account sees Dashboard, Devices, Map and Alarm Centre, but no **Controls** tab, **History**, **Manage
users**, **Assign crew** or **Settings**. The dedicated **My route** window opens on sign-in and can be reopened from the session buttons.

An Administrator first creates the Field Crew account in **Manage users**, waits for current readings, then uses **Assign crew** to select that account, a vehicle, route, distinct equipment and mapped roads. Saving or removing the assignment is audited. Assignments persist in `crew-assignments.json` beside the database; the app data directory override applies to both.

The crew window shows only that account's assigned roads, trusted vehicle/equipment state and route alarms. It has no controls or acknowledgement actions. Critical route alarms appear first. An unassigned account sees **No active assignment**, and stale or unavailable readings are not presented as live equipment state. A route mismatch asks the crew to contact the dispatcher rather than silently changing their saved assignment.

---

## 12. Public road conditions

Click **Public view** in a signed-in session to follow its shared live readings and road warnings. The public grid exposes only Road, Condition, Last serviced and Road warning. It has no operational controls or account details.

For a no-login, read-only light-snow replay, launch the published executable with `--public`:

```powershell
.\Watershield.App.exe --public
```

The standalone public mode runs its own scenario; it does not attach to another running operator process. Service times come from recorded simulated treatment passes. **No recorded service** means no such pass has been observed. All 20 configured roads have independent sensor instances replaying the scenario files at deterministic row offsets. Missing or faulty evidence still displays unavailable conditions.

---

## 13. Linked vehicle dispatch

The simulation has six vehicles. PLOW-01 starts **Out of Service** and its controller entries are disabled with the reason shown. The other five start **Available**. Controller names identify their vehicle.

Dispatcher and Administrator users choose a vehicle's dispatch controller, enter a mapped road ID (from the Map) or R-01/R-02, review the effect and confirm. GPS and dispatch feedback share the same state. The marker follows an accelerated 20-second journey to and along the destination road; this is not a real travel-time estimate. Existing crew bindings for that vehicle are synchronized with its predefined route and audited.

**Recall** changes Dispatched to Returning, then Available at the depot after the simulated return journey. Recall a dispatched vehicle before changing its route.

A road is serviced only when a treatment pass is observed along the destination road with the blade down or salt above zero. Merely dispatching, parking or lowering the blade after arrival does not create a service record. SQLite stores the UTC event; Map and Public show the local service time. A public-safe file shares only service timestamps with the separate no-login Public replay.

## 14. Approve and override recommendations

Dispatcher and Administrator users see decision controls in the Alarm Centre. Select an active road-risk alarm with current evidence, click **Approve recommendation…**, review the complete ordered plan and confirm. The plan dispatches the nearest available vehicle, lowers its blade and sets its recommended salt output. No available vehicle produces a warning-sign plan instead.

For a different response, select the override action (recommended vehicle treatment or **Warning sign only**), enter a reason and click **Confirm override…**. A blank reason or cancelled confirmation sends nothing. Permission and current evidence are checked again after confirmation. Audit is queued before execution. A failed step stops the plan; previous successful steps remain applied and the result explains this. The same completed alarm response cannot be approved twice through the workflow.

Administrators can filter History by **Decision**, **DecisionResult**, **Command**, **Service** or **Device** to review the audit trail.

## 15. Before and after a response

Select a road on the Map and read **Observed risk trend**. Blue lines show observed risk; orange markers show response times. The list includes the response time and before-score. Missing evidence leaves gaps.

The assessment reports observed improvement when current risk falls below the before-score. Continuous valid observations without a decrease by the configured period display **No improvement**. Missing evidence or long gaps give an insufficient-evidence message. Independent scenario files continue replaying; the graph does not claim commands caused weather to improve.

Administrators configure the period in **Settings** (10–3600 seconds, default 120). Saved settings apply to every role. A damaged settings file is preserved, a warning is shown, and validated defaults are activated until an Administrator reviews and explicitly saves a replacement.

## Remaining verification and approval

Actual participant usability sessions and SUS results remain required. An eight-hour continuous run is separate from the completed one-minute smoke check. Administrator account editing is available, and the GitHub merge rule is saved. Final commit, review, CI, release tag and demo-laptop rehearsal remain release steps.

## 16. Update an existing account

An Administrator opens **Manage users → Update account**, enters a username and clicks **Load account**. Choose the role and enabled state, click **Review account changes…**, and confirm.

The last enabled Administrator cannot be disabled or demoted. The change and audit record are saved in one transaction; audit failure cancels the change. Disabled accounts fail the next permission check and future sign-in. Sign out and in after a role change to refresh navigation. Existing passwords are preserved; no password reset or account deletion is provided.
