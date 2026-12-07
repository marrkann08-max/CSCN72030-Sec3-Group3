# WATERSHIELD Sprint 3 release handoff

The [branch test report](naitik-sprint3-test-report.md) records the candidate evidence. The final package and tag depend on reviewed changes being merged and the demo laptop passing the checks below.

On December 6, the framework-dependent Release publish of `659b552` completed on Windows x64. Inspection confirmed the app executable, native SQLite, the risk and map files and 39 byte-matching CSV inputs across the three scenarios. The package held no database or credential files. The laptop check remains pending after review and merge.

## Build and publish after review

Start from a clean checkout of the reviewed `main`. Record the full commit hash, date, Windows version, .NET SDK, build configuration and test results. Coordinate package type and instructions with Hassnain’s [build and user guide](https://github.com/marrkann08-max/CSCN72030-Sec3-Group3/pull/29).

```powershell
git pull --ff-only origin main
git rev-parse HEAD
dotnet --version
dotnet build WATERSHIELD.sln -c Release
dotnet test WATERSHIELD.sln -c Release --no-build --logger trx --results-directory ..\watershield-release-tests
dotnet publish .\src\Watershield.App\Watershield.App.csproj -c Release --self-contained false -o ..\watershield-release
```

Run these commands in order and stop on any failure. The framework-dependent package requires the .NET 8 Windows Desktop Runtime on the demo laptop. Use Hassnain’s self-contained packaging instructions if the target needs it. Verify the chosen package contains `Watershield.App.exe`, its managed and native dependencies, `data/config/risk.json`, `data/map/roads.geojson` and all CSV inputs for Light Snow, Heavy Snow and Freezing Rain. Keep the package, databases, credentials, temporary files and generated output out of source commits.

## Keshav’s demo-laptop verification

Copy the chosen package to the laptop and launch `Watershield.App.exe` directly from the publish folder. Use a writable, separate app-data folder for first-start testing and record the tested package build. For each check, record the actual result, date and any defect.

| Check | What to observe | Final status |
| --- | --- | --- |
| Startup and sign-in | Fresh app data initializes. Valid sign-in opens the appropriate screens. Invalid credentials deny access. | Not run |
| Scenario switching | All 13 devices report in each scenario. Dashboard, map and device details update to the selected scenario. | Not run |
| Main screens | Dashboard, map, alarm list, controls, public view, field-crew view and Administrator History open with their expected access. | Not run |
| Commands and alarms | Confirm a control and observe later controller feedback. Cancel a second change. Acknowledge an active alarm and verify the actor and state in the app and History. | Not run |
| Persistence and shutdown | Search and export events, close the app, confirm the process exits, then restart and check the records persisted. | Not run |

## Dispatch and release sign-off

- Ask Hassnain and Prisha to trace one named vehicle from the accepted dispatch command to the route ID and the moving GPS marker, then check the same vehicle during recall. The current controller reports its own ID. The route and GPS simulations provide separate feeds.
- Confirm owners for recommendation approval, override and decision logging before treating the workflow as complete. The SQLite schema already has a Decision view. It still needs end-to-end records for decisions in the dispatch workflow.
- Carry the remaining UX, dispatch and live settings/alarm checks from the [test report](naitik-sprint3-test-report.md) into the release notes as applicable. Record Keshav’s demo-laptop results against the same commit used for publishing.
- Apply the team-agreed tag to that verified commit after the group signs off. The tag name is pending team agreement.
