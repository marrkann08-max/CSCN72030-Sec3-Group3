# Sprint 3 team integration verification

Date: 7 December 2026. Working branch: `keshav/sprint3`.

## Sources and status

- Keshav: `75ddb03`, including Public road conditions, Field Crew assignments/views and six scenario system cases.
- Prisha: PR #28, already merged in the main ancestry.
- Adil: PR #30, already merged in the main ancestry.
- Naitik: main `71d0116`, including stable history paging, original event timestamps, integration tests and handoff documents. Review branch `ba5616f` has the same source tree as that main commit.
- Hassnain: `84f5211`, including the resolved README conflict. PR #29 merged into main as `f1702c9` after both checks passed.

All source changes above are combined locally. The integration is staged, awaiting Keshav's commit and push to PR #33; it is not yet a final release commit. No rollback of Naitik's existing main work was performed. PRs #31/#32 remain an administrative review matter, not missing source code.

## Conflict resolution and fixes

- Preserve the no-login `--public` entry point while using the shared `AppStorage` path for authenticated data.
- Keep Adil's replacement-scenario validation before stopping the current polling session. Public/Crew views clear when replacement begins, not when preliminary validation rejects the replacement.
- Feed Dashboard, Devices, Map, Controls, alarms, Public and Field Crew views from the same session snapshots.
- Load saved polling/risk settings for all signed-in roles; only Administrators can edit/save settings.
- Store crew assignments under `AppStorage.RootDirectory`, alongside settings and SQLite, including portable/test data overrides.
- Keep Public/My route/Assign crew, History, Manage users, Settings and Sign out actions with their existing permission checks.

## Verification

Normal test-adapter run, Release:

```powershell
dotnet test WATERSHIELD.sln -c Release -m:1 -nr:false -p:UseSharedCompilation=false -p:NuGetAudit=false --logger "trx;LogFileName=sprint3-final-integration.trx"
```

| Project | Passed | Failed / skipped |
| --- | ---: | --- |
| Watershield.DeviceTests | 142 | 0 / 0 |
| Watershield.MuhammadTests | 14 | 0 / 0 |
| Watershield.NaitikTests | 37 | 0 / 0 |
| Watershield.PrishaSprint2Tests | 37 | 0 / 0 |
| Watershield.HassnainSprint2Tests | 50 | 0 / 0 |
| Watershield.NaitikSprint2Tests | 52 | 0 / 0 |
| Total | **332** | **0 / 0** |

TRX files are under each project's `TestResults/` folder and are not committed.

The new three-case WPF regression test runs actual Administrator, Operator and Field Crew windows with isolated temporary accounts/storage. It verifies saved settings across roles, permitted session buttons, shared Public updates, a crew account's assignment, clearing a removed assignment and closing owned windows. Existing shared-session tests exercise commands, scenario switching, acknowledgement, database lock recovery, event persistence and shutdown. These automated cases do not replace participant usability testing or a manual demo rehearsal.

## Published build

Self-contained Windows x64 publish completed successfully. Confirmed executable, bundled runtime (`coreclr.dll`), all **39 CSVs**, `risk.json` and `roads.geojson`.

Local output:
`C:/Users/marrk/Documents/Codex/2026-11-03/che/work/sprint3-integrated-publish`

Launch that built app directly:

```powershell
& 'C:\Users\marrk\Documents\Codex\2026-11-03\che\work\sprint3-integrated-publish\Watershield.App.exe'
```

Append `--public` for the separate no-login light-snow public replay. It is not another process's live operator session.

## Historical integration record

The results above describe the earlier integration. [Current completion status](project-completion-status.md) records the later dispatch, decision, trend, service and network work and supersedes the old gap list below.

## Remaining release gates at that baseline

- Commit/push this integration, obtain PR #33 review and successful CI, then merge it and rebuild from the final release commit/tag.
- Rehearse the published app on the actual demo laptop; no manual rehearsal result is claimed here.
- Complete and record real usability sessions/results; no participant data or SUS scores were fabricated.
- Damaged-settings recovery, recorded service times, full dispatch/route/map coordination, multiple monitored roads, recommendation approval/override and before/after response trends remain documented gaps. Integration alone does not complete these stories.
- Final test report, release tag and course submissions must identify the actual release commit. Earlier teammate reports describe their named baselines.
