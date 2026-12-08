# WATERSHIELD build guide

How to get the code, build it, run the tests, publish the app and launch it without Visual Studio.
Every command below was run from a fresh clone; see [Verification record](#verification-record).

## 1. Prerequisites

| Need | Version | Why |
| --- | --- | --- |
| Windows 10 or 11, x64 | — | The app is WPF, so it only runs on Windows. |
| Git | any recent | To get the code. |
| .NET SDK | **8.0.x** (what CI uses). A newer SDK also builds it; 10.0.404 was used for the check below. | Build, test and publish. All projects target `net8.0` / `net8.0-windows`. |
| .NET 8 Desktop Runtime | 8.0.x | Needed to **run** the normal published app. Installed with the .NET 8 SDK. Not needed for the self-contained build (section 6). |
| Visual Studio 2022 (optional) | 17.8 or later, with the **.NET desktop development** workload | Only if you want to open the solution in VS. The command line works without it. |
| Internet access on first restore | — | NuGet packages (MSTest, xUnit, Microsoft.Data.Sqlite 8.0.22). |

Install the SDK from https://dotnet.microsoft.com/download/dotnet/8.0, or with:

```powershell
winget install -e --id Microsoft.DotNet.SDK.8
```

Check it worked:

```powershell
dotnet --list-sdks
dotnet --list-runtimes
```

You should see an `8.0.x` (or newer) SDK and `Microsoft.WindowsDesktop.App 8.0.x`.

## 2. Get the code

```powershell
git clone https://github.com/marrkann08-max/CSCN72030-Sec3-Group3.git
cd CSCN72030-Sec3-Group3
git checkout main
```

To build the exact release instead, check out its tag once it exists: `git checkout <release-tag>`.
To list tags, run `git tag`. Record the commit you built with `git rev-parse HEAD`.

## 3. Restore, build and test

Run these from the repository folder (the one containing `WATERSHIELD.sln`):

```powershell
dotnet restore WATERSHIELD.sln
dotnet build WATERSHIELD.sln --configuration Release --no-restore
dotnet test WATERSHIELD.sln --configuration Release --no-build
```

**Expected result:**
- The build succeeds with 0 errors. 3 MSTest analyzer warnings in `Watershield.DeviceTests` are known and harmless.
- The tests show six `Passed!` lines and **295 tests, 0 failed** (counts at the verified commit; later merges add more):

| Test project | Tests |
| --- | --- |
| Watershield.DeviceTests | 114 |
| Watershield.MuhammadTests | 14 |
| Watershield.NaitikTests | 37 |
| Watershield.HassnainSprint2Tests | 50 |
| Watershield.NaitikSprint2Tests | 43 |
| Watershield.PrishaSprint2Tests | 37 |

GitHub Actions runs the same Release build and tests on every push and pull request (`.github/workflows/build.yml`).

To run the app straight from source during development:

```powershell
dotnet run --project src/Watershield.App/Watershield.App.csproj --configuration Release
```

## 4. Publish the application

**Normal (framework-dependent) build,** about 26 MB. The target PC needs the .NET 8 Desktop Runtime:

```powershell
dotnet publish src/Watershield.App/Watershield.App.csproj --configuration Release --output publish
```

**Self-contained build,** about 164 MB. It runs on a Windows x64 PC **without** .NET installed, which is the safest choice for a demo laptop:

```powershell
dotnet publish src/Watershield.App/Watershield.App.csproj --configuration Release --runtime win-x64 --self-contained true --output publish-selfcontained
```

## 5. Files that must go with the executable

`dotnet publish` copies these automatically. If you move or zip the app, **copy the whole output folder**, not just the `.exe`:

```
publish\
  Watershield.App.exe          <- start this
  *.dll, runtimes\ ...         (SQLite native libraries and app code)
  data\
    config\risk.json           risk weights and level thresholds
    map\roads.geojson          20 Kitchener road segments for the map
    scenarios\light-snow\      13 CSV files, one per device
    scenarios\heavy-snow\      13 CSV files
    scenarios\freezing-rain\   13 CSV files
```

The app looks for `data\` **next to the exe**, not in the current folder, so you can start it from anywhere.

| If this is missing | What you'll see |
| --- | --- |
| `data\map\roads.geojson` | Nothing polls. The map area stays empty, and the status bar shows the error in red next to "Starting devices…". |
| `data\config\risk.json` | An **Administrator** can't sign in: *"Could not run WATERSHIELD."* (it's read while loading settings). Other roles don't read it at all and use the default thresholds (known issue, reported on PR #30). |
| A CSV of the **starting** scenario (light snow) | The app checks all 13 files before starting, so it won't start; the status bar names the missing file. |
| A CSV of **another** scenario | Switching to that scenario is refused with *"Could not switch scenario. …"*; the current scenario keeps running. |

## 6. Launch without Visual Studio

1. Open the publish folder in File Explorer.
2. Double-click **`Watershield.App.exe`**. Or run it from PowerShell:
   ```powershell
   .\publish\Watershield.App.exe
   ```
3. The **WATERSHIELD · Sign in** window appears.
   - On the very first run on a PC, it asks you to create the first **Administrator** account.
   - There are no built-in demo accounts.

If Windows SmartScreen warns about an unknown app, choose **More info → Run anyway** (the build isn't code-signed).
If the normal build says .NET is missing, install the .NET 8 Desktop Runtime or use the self-contained build.

## 7. Where the app stores its data

By default the app keeps its data in `%LOCALAPPDATA%\WATERSHIELD\`
(for example `C:\Users\<you>\AppData\Local\WATERSHIELD\`):

| File | Holds |
| --- | --- |
| `events.db` | User accounts (passwords stored only as salted hashes), telemetry, risk, alarms, commands and audit events |
| `settings.json` | Polling, risk thresholds and response observation period |
| `crew-assignments.json` | Crew-to-vehicle/equipment/route bindings |
| `public-service-times.json` | Public-safe service timestamps from recorded treatment passes |

- Both are kept between runs and between published copies.
- **Separate data folder:** set the `WATERSHIELD_APP_DATA_DIR` environment variable before starting the app to keep
  the data somewhere else, e.g. a portable demo copy that shouldn't touch the normal accounts:
  ```powershell
  $env:WATERSHIELD_APP_DATA_DIR = "D:\watershield-demo-data"
  .\publish\Watershield.App.exe
  ```
  The variable only affects apps started from that PowerShell window.
- **To start completely fresh** (new first Administrator, empty history, default settings), close the app and delete the
  data folder. This permanently removes all accounts, history and settings for that folder.
- Damaged settings activate validated defaults and show a warning. The original file is preserved until an Administrator explicitly saves a replacement.
- Telemetry and risk are sampled into SQLite every 10 seconds in the app, without repeating the history buffer in each record. Commands, decisions, alarms, service and device events log as they occur.
- Ship `data/config/fleet.csv` as well as `risk.json`, `roads.geojson` and all 39 scenario CSVs.
- The verification record below is historical. See [current completion verification](project-completion-status.md).

## Verification record

| Item | Value |
| --- | --- |
| Date | 7 December 2026 (first run 6 December on `464adff`) |
| Tested commit | `7877809d27d9116f51bc582a4cf856b03166b820` (Merge pull request #30, the `main` state that PR #31 restores) |
| Method | Fresh `git clone` into a new folder, then sections 3–7 exactly as written |
| OS | Windows 11, build 10.0.26300, x64 |
| Git | 2.51.0.windows.1 |
| .NET SDK used | 10.0.404 (CI uses 8.0.x) |
| .NET runtimes | Microsoft.NETCore.App 8.0.34, Microsoft.WindowsDesktop.App 8.0.34 |
| Restore | Succeeded |
| Release build | Succeeded, 0 errors, 3 known analyzer warnings |
| Tests | 295 passed, 0 failed (114 + 50 + 37 + 14 + 37 + 43) |
| Publish | Framework-dependent (26 MB, 74 files) and self-contained win-x64 (164 MB, 514 files) both succeeded |
| Data files in output | `risk.json`, `roads.geojson` and 39 scenario CSVs present in both |
| Launch | Both exes started from a different working folder and opened "WATERSHIELD · Sign in" |
| Separate data folder | With `WATERSHIELD_APP_DATA_DIR` set, the self-contained exe created `events.db` in that folder |

Not checked here: a PC with **no** .NET installed (the self-contained build is meant for that) and the final release tag,
which doesn't exist yet. Repeat this record on the release commit and on the demo laptop.

## Coverage and timed window verification

```powershell
dotnet test WATERSHIELD.sln -c Release --collect:"XPlat Code Coverage" --logger trx
.\tools\Test-Coverage.ps1
dotnet build .\tools\WpfVerification -c Release
dotnet .\tools\WpfVerification\bin\Release\net8.0-windows\WpfVerification.dll 60 artifacts/verification-smoke.json
```

Coverage merges Core/Devices line hits across all test projects and requires 70%. The verifier hosts the actual MainWindow with temporary simulation/history storage, cycles Dashboard/Devices/Map and all three scenarios, and records startup, UI-binding callback time and working set. It opens no production credentials/database.

For the separate **eight-hour** requirement, replace `60` with `28800` and use a new output filename. Keep the laptop awake for the complete run and inspect its result. A prepared command is not a passing endurance result. Sign-in, participant UX and a manual published-app rehearsal are separate checks.

## Coverage and timed window verification

```powershell
dotnet test WATERSHIELD.sln -c Release --collect:"XPlat Code Coverage" --logger trx
.\tools\Test-Coverage.ps1
dotnet build .\tools\WpfVerification -c Release
dotnet .\tools\WpfVerification\bin\Release\net8.0-windows\WpfVerification.dll 60 artifacts/verification-smoke.json
```

Coverage merges Core/Devices line hits across all test projects and requires 70%. The verifier hosts the actual MainWindow with temporary simulation/history storage, cycles Dashboard/Devices/Map and all three scenarios, and records startup, UI-binding callback time and working set. It opens no production credentials/database.

For the separate **eight-hour** requirement, replace `60` with `28800` and use a new output filename. Keep the laptop awake for the complete run and inspect its result. A prepared command is not a passing endurance result. Sign-in, participant UX and a manual published-app rehearsal are separate checks.
