# Muhammad (Hassnain): sensors, device factory

| File | What it is |
|---|---|
| `MuhammadSensors.cs` | `CsvWeatherSensor` base class plus my three sensors (below). Teammates' humidity, friction, road-condition and vehicle sensors reuse the base class. |
| `DeviceFactory.cs` | Builds all 13 team devices for one scenario folder. Used by the app and the integration tests. |
| `OperatorTargetFactory.cs` | Picks the 5 controllers out of that same set for the Controls panel (added by Keshav). |

How the devices are started, polled, and fed to risk, the GUI and the map is in [docs/hassnain-sprint3-modules.md](../../../docs/hassnain-sprint3-modules.md).

## My sensors

All three read a looped CSV from `data/scenarios/<scenario>/` (`light-snow`, `heavy-snow`, `freezing-rain`). Each file has 60 data rows.

| Device | CSV file | Header | Telemetry keys (unit) |
|---|---|---|---|
| `RoadTemperatureSensor` | `road-temperature.csv` | `road_temperature_c` | `road_temperature` (°C) |
| `SurfaceTemperatureSensor` | `surface-temperature.csv` | `surface_temperature_c` | `surface_temperature` (°C) |
| `WeatherStation` | `weather-station.csv` | `air_temperature_c,wind_speed_kmh,precipitation` | `air_temperature` (°C), `wind_speed` (km/h), `precipitation` (text, no unit) |

**Allowed precipitation values:** `none`, `rain`, `snow`, `freezing rain` (case doesn't matter; reported in lower case).

**Numbers** use a dot for decimals (invariant culture). Negative temperatures are fine; NaN and infinity are not, and wind speed can't be negative.

**Bad data:**
- An invalid row is skipped, the device raises an `EventRaised` event, and the next row is returned.
- If a whole pass over the file finds no valid row, the device goes to `DeviceStatus.Fault` and returns a packet with `TelemetryQuality.Fault` (the last good values, or no values if there never were any).
- A missing file or wrong header puts the device in `Fault` on `Initialize()` instead of throwing.

## Tests

- `tests/Watershield.MuhammadTests`: the three sensors, fault handling and every real scenario file (14 tests).
- `tests/Watershield.HassnainSprint2Tests`: polling, factory, map and controls integration (50 tests).
