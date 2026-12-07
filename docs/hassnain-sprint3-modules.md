# Telemetry, map and device modules (T54)

Reference for the polling core, device factory, live map and my three sensors as they are in the final build.
The code has matching XML comments; this page explains how the pieces fit together.

| Area | Files |
| --- | --- |
| Polling | `src/Watershield.Core/Telemetry/SystemManager.cs`, `TelemetryManager.cs` |
| Device set | `src/Watershield.Devices/Muhammad/DeviceFactory.cs`, `OperatorTargetFactory.cs` (Keshav) |
| My sensors | `src/Watershield.Devices/Muhammad/MuhammadSensors.cs` |
| Map model | `src/Watershield.Core/Mapping/RoadNetwork.cs`, `MapViewModel.cs`, `MapRows.cs` |
| Map view | `src/Watershield.App/Mapping/LiveMapView.xaml(.cs)`, `MapTheme.xaml`, `RiskColours.cs` |
| Data | `data/scenarios/<scenario>/*.csv`, `data/map/roads.geojson`, `data/config/risk.json` |
| Tests | `tests/Watershield.MuhammadTests` (Sprint 1, 14), `tests/Watershield.HassnainSprint2Tests` (Sprint 2, 50) |

## 1. How the 13 devices are created and started

`MainWindow.StartScenarioAsync(scenario)` does this every time the app starts and every time the scenario changes:

1. Load the roads from `data/map/roads.geojson` (`RoadNetwork.Load`).
2. `DeviceFactory.ValidateScenario(...)` (Adil, PR #30) builds a throwaway device set and initializes it, to check that
   all 13 files exist and have the right headers. If anything is wrong it throws, and the **old scenario keeps running**.
3. Only now is the old `SystemManager` disposed.
4. `DeviceFactory.Create(data/scenarios/<scenario>, roads[0].Id, all road IDs)` creates the real 13 devices. Nothing is read yet.
5. `OperatorTargetFactory.Create(devices)` picks the 5 controllers out of that **same** set for the Controls panel.
6. `new SystemManager(devices, all road IDs, new RiskEngine(riskOptions), pollingInterval, uiContext: dispatcher)`.
   The interval (default 2 s) and risk options come from the Administrator settings when an Administrator is signed in.
7. `SystemManager.StartAsync()` calls `Initialize()` on each device (each loads its CSV), then starts polling.

| # | Device ID | Class (owner) | CSV file | Header | Telemetry keys (unit) |
| --- | --- | --- | --- | --- | --- |
| 1 | `road-temp` | `RoadTemperatureSensor` (Hassnain) | `road-temperature.csv` | `road_temperature_c` | `road_temperature` (°C) |
| 2 | `surface-temp` | `SurfaceTemperatureSensor` (Hassnain) | `surface-temperature.csv` | `surface_temperature_c` | `surface_temperature` (°C) |
| 3 | `weather` | `WeatherStation` (Hassnain) | `weather-station.csv` | `air_temperature_c,wind_speed_kmh,precipitation` | `air_temperature` (°C), `wind_speed` (km/h), `precipitation` |
| 4 | `snow-depth` | `SnowDepthSensor` (Keshav) | `snow-depth.csv` | `snow_depth_cm` | `snow_depth` (cm) |
| 5 | `humidity` | `HumiditySensor` (Prisha) | `humidity.csv` | `relative_humidity_percent` | `relative_humidity` (%) |
| 6 | `friction` | `RoadFrictionSensor` (Adilbhai) | `road-friction.csv` | `friction_coefficient` | `road_friction` (0–1) |
| 7 | `condition` | `RoadConditionSensor` (Adilbhai) | `road-condition.csv` | `road_condition` | `road_condition` (DRY / WET / SNOW / ICE) |
| 8 | `vehicle` | `VehicleTelemetryModule` (Prisha) | `vehicle-telemetry.csv` | `vehicle_id,latitude,longitude,speed_kmh,vehicle_status` | `vehicle_id`, `latitude`/`longitude` (°), `speed` (km/h), `vehicle_status` |
| 9 | `blade` | `SnowplowBladeController` (Keshav) | `blade.csv` | `blade_state` | `blade_state` (UP / DOWN) |
| 10 | `salt` | `SaltSpreaderController` (Adilbhai) | `salt-spreader.csv` | `salt_rate_percent` | `salt_rate` (%) |
| 11 | `route` | `SnowplowRouteController` (Prisha) | `snowplow-route.csv` | `route_id` | `route_id` (R-01 / R-02) |
| 12 | `sign` | `VariableWarningSignController` (Naitik) | `warning-sign.csv` | `active,message` | `sign_active`, `sign_message` |
| 13 | `dispatch` | `DispatchController` (Naitik) | `dispatch.csv` | `vehicle_status,destination_segment` | `vehicle_id`, `vehicle_status`, `destination_segment` |

Devices 1–8 are monitored sensors; 9–13 are controllers (`IActuator`). Each of the three scenario folders has all 13 files.
My three files have 60 data rows; the others have 50. Every device loops back to its first row after the last one.

All 13 devices report for **one road segment**: the first road in `roads.geojson` (Fairway Rd N, `23084`).
The other 19 roads have no sensors, so they correctly show as Unavailable. See [Known gaps](#8-known-gaps-honest-status).

## 2. How automatic polling feeds telemetry, risk and the GUI

```
every polling interval, 2 s by default (on the WPF UI thread)
SystemManager ──Poll()──▶ TelemetryManager ──ReadTelemetry()──▶ 13 devices
      │                        └─ DeviceSnapshot per device (quality, latest, age, last 20, error)
      ├─ RiskEngine.Evaluate(segment, readings) for every road  (Keshav)
      └─ CycleCompleted(SystemSnapshot) ──▶ Dashboard/Devices (Prisha)
                                          ├─▶ LiveMapView (map)
                                          ├─▶ AlarmManager / Alarm Centre (Adil)
                                          └─▶ EventLogger → SQLite (Naitik)
```

- This is the Observer pattern: one publisher (`CycleCompleted`) and several independent listeners.
- Readings are passed to the risk engine with the **quality the telemetry manager worked out**, so a stale or faulty
  reading makes that road's risk Unavailable instead of being scored.
- The app passes the dispatcher's `SynchronizationContext`, so each cycle runs on the UI thread. A poll and an operator
  command can never touch the same device at the same time.
- The Controls panel uses the same controller instances that are polled, so a confirmed command appears in telemetry on
  the next cycle.

## 3. Status, quality, freshness and history

| Term | Where it comes from | Values |
| --- | --- | --- |
| **Status** | The device itself | `Offline` (not started / shut down), `Online`, `Fault` (file can't load, or no valid row) |
| **Quality** | Worked out by `TelemetryManager` for each snapshot | `Ok`, `Stale`, `Fault` |
| **Age** | Now minus the reading's timestamp | seconds, or none before the first reading |
| **History** | Last 20 successful readings per device | oldest first |

Quality rules, in order:

1. **Fault** if the device isn't Online, its last read threw, it has never produced a reading, or the timestamp is in the future.
2. **Stale** if the reading is 3 or more polling intervals old (6 s at 2 s polling). This is the same limit the risk engine
   uses (REQ-FUN-007). When the interval is changed, the stale limit moves with it.
3. Otherwise the reading's own quality, normally **Ok**.

After a failed read, the last good reading is kept (for history) but is no longer trusted: its quality is Fault.

## 4. How one device failure is isolated

- `TelemetryManager` reads each device inside its own `try/catch`. Any exception only marks **that** device as Fault
  with the error message; the other 12 are still read in the same cycle.
- Offline devices are skipped without being read.
- A device that loses its file fails in `Initialize()` (Fault), not halfway through a cycle.
- If anything in a cycle throws (for example a listener), `SystemManager.PollingFailed` is raised and the next cycle
  runs as normal. The app shows it in the status bar.

## 5. Start, stop, restart and shutdown

| Action | Behaviour |
| --- | --- |
| `StartAsync()` | Initializes all devices and polls immediately. After each cycle it waits one polling interval before the next. Calling it again while running does nothing. |
| `UpdatePollingInterval(t)` | (Adil, PR #30) Changes the interval while running, without restarting devices. The current wait is cut short and the next cycle comes `t` after the change. The stale limit and risk freshness follow the new interval. |
| `StopAsync()` | Cancels the wait, waits for the loop to finish, then calls `Shutdown()` on every device (all go Offline). A poll still queued on the UI thread is dropped, so nothing is published after stop. |
| Restart | `StartAsync()` after a stop re-initializes the same devices (CSVs start from the top again). |
| `DisposeAsync()` | Stop plus release. It can't be started again. |
| Scenario switch | MainWindow validates the new scenario first (see §1). Only if that passes does it dispose the old manager and build a new device set. |
| Closing the window | MainWindow waits for the stop to finish before the window actually closes. |

Tests: `SystemManagerTests` (13 real devices in all three scenarios, stop/restart, broken listener, poll queued at stop)
and `TelemetryManagerTests` (history of 20, fault isolation, offline, stale boundary, constructor checks).

## 6. CSV format, valid values and fault handling (my sensors)

- **File format:** UTF-8, comma-separated, one header row that must match exactly, at least one data row.
  Numbers use a dot for decimals (invariant culture).
- **Road and surface temperature:** any finite number, negatives included. Text, `NaN` and infinity are invalid.
- **Weather station:** three fields per row. Air temperature is any finite number. Wind speed must be finite and
  **not negative**. Precipitation is `none`, `rain`, `snow` or `freezing rain` (case-insensitive, reported in lower case).

| Problem | What happens |
| --- | --- |
| Missing file, unreadable file or wrong header | `Initialize()` sets **Fault** and raises an event. It does not throw. |
| Invalid row | Skipped, an event is raised, and the next row is returned (at most one full pass). |
| Every row invalid | Status **Fault**. The packet has Fault quality: the last valid values if there were any, otherwise no values. |
| `ReadTelemetry()` before a successful `Initialize()` | Throws `InvalidOperationException`; `TelemetryManager` turns that into a Fault for this device only. |

The other team sensors that reuse `CsvWeatherSensor` (humidity, friction, condition, vehicle) get the same handling.

## 7. Map data, coordinates and unavailable data

**Source.** `data/map/roads.geojson` holds 20 road segments downloaded from the
[City of Kitchener open data Roads service](https://services1.arcgis.com/qAo1OsXi67t7XgmS/arcgis/rest/services/Roads/FeatureServer).
The query took the first 20 records, so the roads are spread across the city rather than being one connected area.

**Formats accepted** for each feature:
- Kitchener export: `ROADSEGMENTID` and `STREET`.
- The team's own format: `segmentId`, `name`, `lastServiceUtc`.

**Coordinates.**
- Geometry must be `LineString` or `MultiLineString` in WGS84 (EPSG:4326), longitude first.
- Each line needs at least 2 points; each point needs a longitude (−180 to 180) and a latitude (−90 to 90).
- Any broken file gives one `InvalidDataException` with the reason. If the map can't load, nothing starts: the
  status bar shows the reason in red and the map area stays empty. (Before PR #30 the map area said "Map unavailable";
  bringing that message back was suggested in the #30 review.)
- On screen, longitude is scaled by cos(latitude) so road shapes aren't stretched.
- "Nearest plows" measures to the closest point **along** the road, not just its corner points.

**Unavailable data on the map.**

| Situation | Shown as |
| --- | --- |
| A road with no current risk score (missing, stale, faulty or offline inputs) | Grey, **dashed** line; "Unavailable" with score "—"; sorted last in the road list |
| An older score kept by the risk engine | Labelled "Historical: …" in the details card, never shown as current |
| A plow whose GPS reading isn't Ok | Not drawn, so an old position is never shown as current |
| No last-service time in the data | "No recorded service" |

## 8. Known gaps (honest status)

- Only the first road has sensors; the other 19 always show Unavailable.
- Last-service times aren't supplied yet (Naitik's logging module would need to provide them). The map always says "No recorded service".
- The dispatched vehicle, assigned route and plow position aren't linked: each controller replays its own CSV.
- Administrator settings (PR #30) are only loaded when an Administrator signs in, so other roles always poll at 2 s
  with default thresholds. Reported in the #30 review.
- After each cycle the loop waits a full interval, so the real period is the interval plus the cycle time (small at 2 s).
- The polling target and map timing were checked in tests and rehearsal, not measured as performance.
