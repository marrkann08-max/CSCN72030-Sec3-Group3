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
- The tests show six `Passed!` lines and **287 tests, 0 failed**:

| Test project | Tests |
| --- | --- |
| Watershield.DeviceTests | 108 |
| Watershield.MuhammadTests | 14 |
| Watershield.NaitikTests | 37 |
| Watershield.HassnainSprint2Tests | 50 |
| Watershield.NaitikSprint2Tests | 41 |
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
| `data\map\roads.geojson` or `data\config\risk.json` | "Map unavailable" with the reason, and nothing polls. |
| One scenario CSV | That device shows **Fault**; the rest keep working. |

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

- Database: `%LOCALAPPDATA%\WATERSHIELD\events.db`
  (for example `C:\Users\<you>\AppData\Local\WATERSHIELD\events.db`).
  It holds user accounts (passwords stored only as salted hashes), telemetry, risk, alarms, commands and audit events.
- It is created on first start and kept between runs and between published copies.
- **To start completely fresh** (new first Administrator, empty history), close the app and delete that folder. This
  permanently removes all accounts and history on that PC.
- The database grows quickly, because readings and risk are logged every 2 seconds (about 60 MB in 30 minutes of
  running). Delete it between long demo sessions if disk space matters.

## Verification record

| Item | Value |
| --- | --- |
| Date | 6 December 2026 |
| Tested commit | `main` at `464adffde8aa88eb08ad7fff82f6ed2b49e247fa` (Merge pull request #28) |
| Method | Fresh `git clone` into a new folder, then sections 3–6 exactly as written |
| OS | Windows 11, build 10.0.26300, x64 |
| Git | 2.51.0.windows.1 |
| .NET SDK used | 10.0.404 (CI uses 8.0.x) |
| .NET runtimes | Microsoft.NETCore.App 8.0.34, Microsoft.WindowsDesktop.App 8.0.34 |
| Restore | Succeeded |
| Release build | Succeeded, 0 errors, 3 known analyzer warnings |
| Tests | 287 passed, 0 failed (108 + 50 + 37 + 14 + 37 + 41) |
| Publish | Framework-dependent (26 MB, 74 files) and self-contained win-x64 (164 MB, 514 files) both succeeded |
| Data files in output | `risk.json`, `roads.geojson` and 39 scenario CSVs present in both |
| Launch | Both exes started from a different working folder and opened "WATERSHIELD · Sign in" |

Not checked here: a PC with **no** .NET installed (the self-contained build is meant for that) and the final release tag,
which doesn't exist yet. Repeat this record on the release commit and on the demo laptop.
