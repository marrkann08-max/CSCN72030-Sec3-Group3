# WATERSHIELD

Winter Operations Monitoring and Decision Support course prototype.

Open `WATERSHIELD.sln` in Visual Studio with the .NET desktop development workload and .NET 8 SDK. Set `Watershield.App` as the startup project and run it to open the sign-in window.

| Project or folder | Purpose |
| --- | --- |
| `Watershield.App` | WPF application shell |
| `Watershield.Core` | Shared contracts and core logic |
| `Watershield.Devices` | Device folders with Sprint 1 assignments |
| `Watershield.DeviceTests` | Device and core unit tests organized by teammate |
| `data/scenarios` | CSV replay inputs for light snow, heavy snow and freezing rain |

Module documentation covers [SQLite logging and history](src/Watershield.Core/History/README.md) and the [warning sign and dispatch controllers](src/Watershield.Devices/Naitik/README.md).

Create a branch from `main` and add your work to your own folders. Agree on the shared contracts, CSV formats, and test framework as a team. The GitHub workflow checks that the solution builds.
