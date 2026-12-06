# WATERSHIELD user guide

WATERSHIELD watches simulated winter road conditions around Kitchener, scores each road's risk, raises alarms, and
lets authorized staff send commands to simulated equipment (plow blade, salt spreader, route, warning sign, dispatch).

> **Simulated data — prototype.** This label is shown in the header at all times. Every reading comes from scenario
> files, not real sensors, and no command reaches real equipment. The app is a course prototype, not for real road
> operations.

This guide describes the features in the final integrated build. Features that aren't delivered yet are listed under
[Not in this build](#not-in-this-build).

To install or build the app, see the [build guide](build-guide.md).

*Screenshots: build `464adff` (main), heavy-snow scenario unless noted. Captured from the real app windows using demo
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

| Role | Dashboard, Devices, Map, Alarm Centre | Controls (send commands) | Acknowledge alarms | History and CSV export | Manage users |
| --- | --- | --- | --- | --- | --- |
| Operator | ✔ | ✔ | ✔ | — | — |
| Dispatcher | ✔ | ✔ | ✔ | — | — |
| Field Crew | ✔ | — | — | — | — |
| Administrator | ✔ | ✔ | ✔ | ✔ | ✔ |

Screens and buttons you aren't allowed to use are hidden. The app also checks permission again when you act, so a
hidden action can't be triggered another way.

Click **Sign out** (top right) to end your session. This closes the app.

---

## 2. The main window

Along the top:
- **Header:** the scenario switcher, the **last update** time and the **Simulated data — prototype** label.
- **Session bar:** your username and the buttons your role allows (**Alarm Centre (n)**, **History**, **Manage users**, **Sign out**).

On the left: the **Dashboard**, **Devices**, **Map** and **Controls** tabs.

At the bottom, the **status bar** shows device health (e.g. *"All 13 devices reporting"*), any faulty devices in red,
and *"Polling every 2 s"*.

Readings refresh automatically every **2 seconds**. You never need to refresh by hand.

**Keyboard:**
- Alt+D for Dashboard, Alt+M for Map, Alt+C for Controls.
- Tab and Shift+Tab move between controls; arrow keys move within lists and tables.

### Switching scenario

Click **Light snow**, **Heavy snow** or **Freezing rain** in the header. The app stops the current devices, loads the
new scenario's files and starts again; the screens refresh within a couple of seconds. The scenario buttons are
disabled while the switch is happening.

---

## 3. Dashboard

![Dashboard in heavy snow with a Critical alarm](user-guide/02-dashboard.png)

- **Alarm banner:** the most important active alarm. A **Critical** alarm has a red border and a ⚠ warning icon.
- **Device health:** how many of the 13 devices are online.
- **Highest current risk:** the worst road score right now, e.g. *93 / Critical*.
- **Vehicles:** how many plows are reporting and how many are available.
- **Current weather:** air temperature, wind speed and precipitation from the weather station.
- **Road risk:** every road's score and level. **Unavailable** with "—" means the road can't be scored right now. Any
  older score is shown separately under **Historical assessment**.
- **Active alarms:** Critical first, then by acknowledgement and time.

Risk levels: **Normal** below 40, **Elevated** 40–59, **High** 60–79, **Critical** 80 and above (from `data/config/risk.json`).

---

## 4. Devices, history and trends

![Devices list with the road temperature sensor selected](user-guide/03-devices.png)

The table lists all 13 devices with their name, ID, **status**, latest values with units, and **age** (seconds since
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
| **FAULT** | The device couldn't be read, its data file is missing or broken, or it has no valid rows | See [Common messages](#9-common-messages-and-what-to-do). Other devices keep working. |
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

## 9. Common messages and what to do

| Message | What it means | What to do |
| --- | --- | --- |
| *Username or password is incorrect.* | Wrong details | Check caps and try again. Ask an Administrator to create a new account if needed. |
| *Could not sign in. …* | Setup or database problem (e.g. password too short on first setup) | Read the reason. On first setup, use a password of 12 or more characters. |
| Device shows **FAULT**, status bar lists it in red | That device's data couldn't be read | The others keep working. Switch scenario, or check the device's CSV is in `data\scenarios\…` next to the exe. |
| *Map unavailable* | The map or risk data file is missing or broken | Make sure the `data` folder was copied with the app (see the build guide). |
| *Polling problem: …* | One update cycle failed | Polling continues by itself. If it repeats, restart the app. |
| Road shows **Unavailable** | Not enough fresh, trusted readings to score that road | Expected for roads without sensors. For Fairway Rd N, wait a few seconds or check for faulty devices. |
| *Device is not online. Restore its connection before sending a command.* | The controller isn't running | Wait for it to come back (e.g. after a scenario switch) and retry. |
| *Your current session cannot control this device.* | Your role can't send commands | Sign in as an Operator, Dispatcher or Administrator. |
| *The alarm service is not ready.* | Alarm Centre opened before the first update | Wait a couple of seconds and try again. |

---

## 10. Field Crew view

![Field Crew signed in: no Controls tab and no History](user-guide/08-field-crew.png)

A **Field Crew** account sees Dashboard, Devices, Map and Alarm Centre, but no **Controls** tab, **History** or **Manage users**.

---

## Not in this build

These are in the SRS but **not delivered** in the build this guide describes:

- **Public road-conditions view** and the **dedicated Field Crew route view** (US-17, US-18): built on Keshav's
  `keshav/sprint3` branch but not merged yet. This guide will be updated once they're in `main`.
- **Administrator settings** for the polling interval and risk thresholds (US-19): polling is fixed at 2 seconds.
  Thresholds can be changed only by editing `data/config/risk.json` before starting the app.
- **Approving or overriding recommendations with a reason** (US-12): suggestions are advisory only.
- **Before/after response trend and the "No improvement" flag** (US-13).
- **Recorded last-service times** on the map.
- Sensors on more than one road.
