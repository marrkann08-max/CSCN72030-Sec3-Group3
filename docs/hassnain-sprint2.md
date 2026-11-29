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
- `MapViewModel` also gives the road list (worst risk first, unavailable last) and search by street name or segment ID.
- `LiveMapView` is a reusable WPF UserControl that follows Prisha's style guide, with `MapTheme.xaml` for its styles. It has:
  - a searchable road list on the left, with risk chips
  - a map in the middle:
    - roads coloured by risk, with unavailable roads dashed so colour isn't the only cue
    - sensor markers and plow markers
    - legend chips with counts
    - zoom with the mouse wheel or the +/−/fit buttons
    - drag to pan
    - hover highlight, and a halo and label on the selected road
  - a details card on the right:
    - a risk badge with a score bar
    - a conditions table
    - the last service time
    - the nearest plows
  - keyboard shortcuts: Ctrl+F to search, Esc to clear, + / − / 0 to zoom, and arrow keys in the road list
- `MainWindow` now owns one shared device set and polling loop. Its Live road map and Operator controls tabs share the selected scenario, with a common health status bar and last-update time. Commands appear in the controls tab’s latest telemetry on the next poll. Scenario changes stop the old devices and rebuild both views together.

## Tests

`tests/Watershield.HassnainSprint2Tests` has 50 passing test cases, including three shared-control integration scenarios:

```
dotnet test tests\Watershield.HassnainSprint2Tests
```

## Still needed during integration

- Move the integrated map/controls session into Prisha's shell when that shell is ready.
- Connect alarm and logging consumers to `SystemManager.CycleCompleted`. Fill `lastServiceUtc` from the logging module.
- Assign the simulated sensors to more than one road. For now they all report for the first road, so the other roads show as Unavailable.
