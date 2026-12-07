# WATERSHIELD

Winter operations monitoring and decision support. A course prototype (CSCN72030, team BEFORE_1947) for
Kitchener–Waterloo winter road operations.

WATERSHIELD uses the original 13 device classes (8 monitored types and 5 controller types) in a 171-instance network across 20 roads and six vehicles and polls them every 2 seconds. It
scores each road's risk, raises and tracks alarms with suggested actions, and lets authorized users send confirmed
commands to simulated equipment. Everything is stored in a local SQLite database. All data is simulated, and the app
says so on screen ("Simulated data — prototype").

Open `WATERSHIELD.sln` in Visual Studio with the .NET desktop development workload and .NET 8 SDK. Set `Watershield.App` as the startup project and run it to open the sign-in window.

## What's in the app

- **Sign-in with roles:** Operator, Dispatcher, Field Crew and Administrator. The first run creates the Administrator.
- **Dashboard:** device health, highest road risk, vehicles, weather, road risk table and active alarms.
- **Devices:** all 171 device instances with status, values, age, a trend chart and the last 20 readings.
- **Live map:** 20 City of Kitchener road segments coloured by risk, plow positions, a searchable road list and road details.
- **Controls:** blade, salt spreader, route, warning sign and dispatch commands with a confirmation step.
- **Alarm Centre:** active alarms, acknowledgement, a Critical reminder, suggested actions and authorized approval/override.
- **History** (Administrator): filter recorded events and export them to CSV.
- **Settings** (Administrator): polling interval, risk thresholds and response observation period, applied without a restart and audited.
- **Scenarios:** switch between light snow, heavy snow and freezing rain while the app is running.

What isn't delivered yet is listed in the [user guide](docs/user-guide.md#remaining-verification-and-approval) and the
[SRS change log](docs/srs-change-log.md).

## Quick start

Needs Windows 10/11 and the .NET 8 SDK.

```powershell
git clone https://github.com/marrkann08-max/CSCN72030-Sec3-Group3.git
cd CSCN72030-Sec3-Group3
dotnet build WATERSHIELD.sln --configuration Release
dotnet test WATERSHIELD.sln --configuration Release --no-build
dotnet run --project src/Watershield.App/Watershield.App.csproj --configuration Release
```

## Guides

| Guide | For |
| --- | --- |
| [Build guide](docs/build-guide.md) | Prerequisites, build, tests, publishing, the data files that must ship with the exe, and launching without Visual Studio |
| [User guide](docs/user-guide.md) | Using every screen, with screenshots, roles and common messages |
| [SRS change log](docs/srs-change-log.md) | What changed between the SRS and the delivered prototype, and the remaining gaps |
| [Release checklist](docs/release-checklist.md) | Final delivery checks and who owns them |
| [Telemetry, map and device modules](docs/hassnain-sprint3-modules.md) | How polling, risk, the GUI and the map fit together |
| [GUI reference](docs/prisha-sprint3-gui-reference.md) | Screen structure, data flow and keyboard/role behaviour |

Each teammate's sprint notes are in `docs/` (`<name>-sprint<N>.md`).

## Repository layout

| Path | Contents |
| --- | --- |
| `src/Watershield.App` | WPF application: sign-in, main window, dashboard, devices, map, controls, alarm centre, history |
| `src/Watershield.Core` | Contracts, polling (`Telemetry`), risk engine, alarms, recommendations, operator controls, map model, history/SQLite, security |
| `src/Watershield.Devices` | The 13 device classes, one folder per team member, plus `DeviceFactory` |
| `tests/` | MSTest and xUnit test projects (see the current completion verification for test counts) |
| `data/scenarios/<scenario>` | 13 CSV files per scenario (light-snow, heavy-snow, freezing-rain) |
| `data/map/roads.geojson` | 20 road segments from City of Kitchener open data |
| `data/config/risk.json` | Risk weights and level thresholds |

## Team

| Member | Devices (Sprint 1) | Main later work |
| --- | --- | --- |
| Keshav | Snow depth sensor, plow blade | Risk engine, operator controls, integration |
| Prisha | Humidity sensor, vehicle telemetry, route controller | Dashboard, device panel, GUI design and usability |
| Hassnain | Road and surface temperature sensors, weather station | Polling, device factory, live map, build/user guides |
| Adilbhai | Road friction and condition sensors, salt spreader | Alarms and recommendations |
| Naitik | Warning sign, dispatch | SQLite logging, login and roles, history and export |

Module documentation covers [SQLite logging and history](src/Watershield.Core/History/README.md) and the [warning sign and dispatch controllers](src/Watershield.Devices/Naitik/README.md).

Work happens on `<name>/<sprint>` branches and reaches `main` through reviewed pull requests. GitHub Actions builds the
solution and runs every test on each push and pull request.

Current local Sprint 3 integration and remaining release gates: [verification record](docs/sprint3-integration-verification.md).

Current feature completion, acceptance evidence and remaining checks: [completion status](docs/project-completion-status.md).

Current feature completion, acceptance evidence and remaining checks: [completion status](docs/project-completion-status.md).
