# WATERSHIELD Sprint 3 test report

## Verified branch build

| Field | Value |
| --- | --- |
| Executed | December 6, 2026, Toronto time |
| Branch and tested commit | `naitik/sprint3`, `659b552c593bd05b1a8afc59f0d26a715e6f2db1` |
| Integrated baseline | `main` at `7877809d27d9116f51bc582a4cf856b03166b820` |
| Environment | Windows x64, build 26300, .NET SDK 8.0.425, VSTest 17.11.1, Microsoft.Data.Sqlite 8.0.22 |
| Build | Release, 0 errors and 3 existing MSTest analyzer warnings |
| Tests | 301 passed, 0 failed, 0 skipped across 6 test assemblies |

```powershell
dotnet build WATERSHIELD.sln -c Release --no-restore -m:1 -p:UseSharedCompilation=false
dotnet test WATERSHIELD.sln -c Release --no-build --no-restore -m:1 --logger trx --results-directory ..\sprint3-documented-results
```

| Assembly | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Watershield.DeviceTests | 114 | 0 | 0 |
| Watershield.MuhammadTests | 14 | 0 | 0 |
| Watershield.NaitikTests | 37 | 0 | 0 |
| Watershield.PrishaSprint2Tests | 37 | 0 | 0 |
| Watershield.HassnainSprint2Tests | 50 | 0 | 0 |
| Watershield.NaitikSprint2Tests | 49 | 0 | 0 |

## Passed

| Scope | Observed result | Requirements and tests |
| --- | --- | --- |
| Scenario and device integration | A live authenticated WPF session reported all 13 devices in Light Snow, Heavy Snow and Freezing Rain. Dashboard IDs matched the current session and the map used the same snapshot. Scenario changes took the old controller offline and stopped old polling. Polling stopped on close. | US1–US4, US20. [WPF session test](../tests/Watershield.NaitikSprint2Tests/WpfSessionIntegrationTests.cs) |
| Controls and alarms | A confirmed blade command appeared on a later poll. Cancelled and invalid commands preserved feedback, and a Field Crew user lacked command permission. The Alarm Centre command moved the selected alarm to acknowledged, updated the Dashboard and persisted the acting username. | US6, US7, US9, US16. [WPF session test](../tests/Watershield.NaitikSprint2Tests/WpfSessionIntegrationTests.cs) |
| Device fault isolation | Invalid humidity measurements created a local device fault and health alarm. The other 12 devices continued reporting and dependent risk became unavailable. | US1, US3, US6. [Device fault test](../tests/Watershield.NaitikSprint2Tests/Sprint3DeviceFaultTests.cs) |
| Logging and recovery | A first start initialized SQLite structures. Telemetry, risk, alarm, command and audit events survived reopening with UTC timestamps and sources. Under a database write lock, the GUI showed a warning and polling advanced. Releasing the lock allowed queued writes to complete. | REQ-FUN-030–033, US14, US16. [History tests](../tests/Watershield.NaitikSprint2Tests/Sprint3HistoryTests.cs) and [WPF session test](../tests/Watershield.NaitikSprint2Tests/WpfSessionIntegrationTests.cs) |
| History and CSV | Combined filters yielded the expected records. Three pages traversed 205 matches with tied timestamps and a late insert. Paging and export held the same record set, and a new search picked up the insert. Empty results displayed “No records found.” CSV included the header and all matching records with quotes, commas and formula text handled. Operator, Dispatcher and Field Crew were all denied by both service operations. | REQ-FUN-034–035, US15–US16. [History tests](../tests/Watershield.NaitikSprint2Tests/Sprint3HistoryTests.cs) |
| Sign and dispatch controllers | The combined run includes accepted and rejected controller commands, replay handling and feedback checks. The dispatch workflow across the controller, route and map remains a separate system check. | US10–US11. [Controller tests](../tests/Watershield.DeviceTests/Naitik) |

The new database and authentication cases use isolated temporary application data or temporary SQLite databases.

## Failed before the fixes

| Defect | Red result at `1334c0e` | Fix verified at `cb4a65d` |
| --- | --- | --- |
| History pages shifted during live writes | A backdated insert with a tied timestamp shifted a later page and repeated a record. | Searches capture an insertion boundary. All pages and CSV export use the same matching set. |
| Alarm occurrence time was lost | The alarm row used logger processing time instead of the transition timestamp. | Telemetry, risk and alarm bindings pass the producer time and SQLite stores it in UTC. |

The initial database-lock test checked one polling interval too early. Its assertion now waits for the next scheduled poll while holding the lock. The focused rerun passed 6 cases, followed by the combined Release run above.

## Teammate evidence

| Source | Recorded outcome | Build scope |
| --- | --- | --- |
| [Keshav’s T50 system tests](https://github.com/marrkann08-max/CSCN72030-Sec3-Group3/blob/75ddb0341c00c367d8bfb14e5c953d61329a7242/docs/keshav-sprint3-system-tests.md) | Six checks passed on Dec 5. Light Snow, Heavy Snow and Freezing Rain each completed three timed polling cycles with 108 persisted records, plus 61 accelerated replay cycles and device fault isolation. | Windows/.NET 8 Release at baseline `4cd2bd4` plus his branch changes. The committed test methods ran via a temporary runner after VSTest timed out. |
| [Adil’s system-test results](adil-sprint3-system-test-results.md) | CI and local Release reported 293 passes each. The walkthrough observed all 13 devices reporting in each scenario, rejected invalid settings, hit a path-access failure on valid settings and had inconclusive live acknowledgement. | CI `3b2d993` and local `4b99732`. [CI run](https://github.com/marrkann08-max/CSCN72030-Sec3-Group3/actions/runs/47726938742) |
| [Prisha’s UX session pack](prisha-sprint3-ux-session-pack.md) and [results template](prisha-sprint3-ux-results-template.md) | Blocked for US22. GitHub `main`, `prisha/sprint3` and PR #28 contain templates. Completed questionnaires and actual observations are still needed. | No observed participant outcomes were available for this report. [PR #28](https://github.com/marrkann08-max/CSCN72030-Sec3-Group3/pull/28) |
| [Hassnain’s build/user guide changes](https://github.com/marrkann08-max/CSCN72030-Sec3-Group3/pull/29) | His PR reports sign-in startup using two package styles and 287 tests on his baseline. | PR baseline `464adff`. |

## Blocked

- US22 usability conclusions need Prisha’s completed observations and questionnaires.
- The final release awaits reviewed changes on `main`, the demo-laptop verification and a team-agreed tag.
- US10 dispatch identity needs the controller, route and map owners to agree on a vehicle mapping. US12 recommendation approval, override and decision logging still need assigned owners and evidence.

## Not run on the final merged release

- Release build, combined suite, packaged-executable rehearsal, all main screens and clean shutdown on the demo laptop.
- Interactive safety checks in the built app, including alarm acknowledgement during a live severity change and valid settings persistence with production-like writable application data. The earlier Adil observations remain open for that rehearsal.
- A complete dispatched-vehicle, assigned-route and moving-marker walkthrough, then recall, plus the recommendation approval and override workflow.

Use the [release handoff](naitik-sprint3-release-handoff.md) to record the final commit and observed outcomes.
