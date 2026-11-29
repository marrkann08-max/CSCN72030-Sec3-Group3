# Hassnain's Sprint 2 work

## T31: automatic polling (`Watershield.Core/Telemetry`)

| Piece | What it does |
| --- | --- |
| `DeviceFactory` (Devices/Muhammad) | Builds all 13 team devices (8 sensors and 5 controllers) from one scenario folder. |
| `TelemetryManager` | Reads every device each poll. It keeps the latest reading and the last 20 for each device, and gives each one a quality. |
| `SystemManager` | Starts the devices and polls them on a timer. Each cycle it runs Keshav's `RiskEngine` for every road segment and raises `CycleCompleted`. On stop, it shuts the devices down. |

Quality rules:
- **Fault**: the device is offline or not Online, its last read threw, or the timestamp is in the future.
- **Stale**: the reading is 3 or more polling intervals old. This is the same freshness limit the risk engine uses.
- **Ok**: none of the above.

One broken device only faults itself, and the rest of the poll carries on. If a listener throws, `PollingFailed` is raised and polling continues.

Pass the WPF dispatcher's `SynchronizationContext` to `SystemManager` so polling runs on the UI thread. That way operator commands and polling never touch a device at the same time.

## T38: live map (`Watershield.Core/Mapping`, `Watershield.App/Mapping`)

- `RoadNetwork` loads GeoJSON roads. It accepts the City of Kitchener format (`ROADSEGMENTID` / `STREET`) and our own (`segmentId` / `name` / `lastServiceUtc`). Any broken file throws `InvalidDataException`.
- `data/map/roads.geojson` holds 20 road segments from the City of Kitchener open data Roads service.
- `MapViewModel` is in Core, with no WPF code. It places plows from trusted (Ok) GPS readings. For the selected road it lists:
  - the risk score, or the last historical score when unavailable
  - the readings behind it
  - the last service time
  - the 3 nearest plows
- `LiveMapView` is a reusable WPF control:
  - roads coloured by risk level (grey means unavailable)
  - a sensor marker on each road
  - plow labels at their GPS positions
  - a details panel for the clicked road
- `LiveMapWindow` runs the whole loop. For now, MainWindow opens it with **Open live map**.

## Tests

`tests/Watershield.HassnainSprint2Tests` has 34 MSTest tests, built red then green:

```
dotnet test tests\Watershield.HassnainSprint2Tests
```

## Still needed during integration

- Move `LiveMapView` into Prisha's shell map area, then remove the temporary button.
- Give the operator Controls panel the controller instances from the same `DeviceFactory` set, instead of its own copies.
- Connect alarm and logging consumers to `SystemManager.CycleCompleted`. Fill `lastServiceUtc` from the logging module.
- Assign the simulated sensors to more than one road. For now they all report for the first road, so the other roads show as Unavailable.
