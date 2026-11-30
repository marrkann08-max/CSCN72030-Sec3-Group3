# Naitik Sprint 2 — verification report

Verified November 29, 2026 (Eastern time), using .NET SDK 8.0.425 on Windows.

## Test-first evidence

1. The acceptance-test project was committed before the new production classes. Its first run failed to compile because Microsoft.Data.Sqlite, EventRecord, SqliteEventRepository, EventLogger, AuthService, HistoryService and HistoryViewModel were absent. This is an API-absence red run, not a claim that executable assertions failed.
2. A separate executable service run then produced **3 failed / 20 passed**. The failures demonstrated that a throwing status observer stopped the logger, a future-only CSV range was incorrectly clamped, and an invalid export overwrote an existing report.
3. After the corresponding fixes, that same service suite produced **23 passed / 0 failed**.
4. Integration coverage was extended to actual SQLite, alarm transitions, the shared 13-device factory, role-aware command results, concurrent bootstrap and WPF navigation. The Eastern-time display tests were added before their helper; their red run reported the missing helper, followed by passing winter and summer cases.

The supplied handoff's earlier claims of eight or eighteen passing tests are not used as verification evidence for this repository.

## Results

| Project | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Watershield.DeviceTests, including Adil alarm tests | 108 | 0 | 0 |
| Watershield.MuhammadTests | 14 | 0 | 0 |
| Watershield.NaitikTests, existing Sprint 1 | 37 | 0 | 0 |
| Watershield.HassnainSprint2Tests | 50 | 0 | 0 |
| Watershield.NaitikSprint2Tests, final run | 40 | 0 | 0 |
| Total across the verified projects | 249 | 0 | 0 |

The first combined solution run contained 240 tests. After adding further integration, WPF and Eastern-time cases, the changed Sprint 2 project was rerun to obtain its final 40-test result; unchanged projects retain their successful combined-run results.

The WPF application compiled successfully. WPF permission tests constructed and closed the real MainWindow on STA dispatcher threads and verified the Controls tab for all four roles. The shared-device integration test exercised actual scenario CSVs, SystemManager, permissions, a real warning-sign actuator, EventLogBindings and SQLite. The storage failure test held a real SQLite write lock and verified queueing followed by recovery.

## Dependency limitation

Network/package access in the execution environment blocked downloading Microsoft.Data.Sqlite 8.0.22. Local verification used the **real Microsoft.Data.Sqlite 8.0.5 provider and SQLitePCLRaw/native SQLite binaries already installed with Visual Studio**, through an external MSBuild verification targets file. That file is outside this repository. Neither a mock SQLite implementation nor an in-memory substitute was used for the database tests.

The project file still references **8.0.22**. A normal restore/build/test with that exact package remains required before merging. The passing local results must not be represented as a successful exact-version CI run. No GitHub CI result is claimed.

Existing teammate MSTest style-analyzer warnings appeared in the combined run. No unrelated teammate code was changed to remove them. No line-coverage percentage, full interactive demo or manual usability result is claimed.

## Review and delivery

GitHub's connected application rejected repository writes with HTTP 403, so these changes were prepared and committed locally on `naitik/sprint2-tdd`. Main and teammate remote branches remain unchanged. The local branch is based on the exact upstream main commit, and an export of the commit series preserves the test-first sequence for application to a normal clone.

Before merge: run the standard commands in `naitik-sprint2.md` with package access, complete the interactive demo rehearsal, push the feature branch, and obtain another team member's PR review as required by REQ-NFR-012.


## Combined integration verification after Adil’s merge

Resolved the conflict with main at `a324a2c`, retaining authenticated control permissions, acknowledgement permissions, SystemStarted logging bindings and Adil’s alarm updates. Removed the duplicate Alarm Centre button introduced by the automatic XAML merge.

Normal restore/build/test now succeeds using the declared Microsoft.Data.Sqlite **8.0.22** package, without the external verification override described above. The earlier dependency limitation is resolved for this run. All **250** tests pass (108 device, 14 Muhammad, 37 Naitik Sprint 1, 50 Hassnain Sprint 2, 41 Naitik Sprint 2).

The new WpfSessionIntegrationTests case starts the real window with a temporary SQLite database and an authenticated Administrator. It checks blade command feedback, a live heavy-snow Critical alarm, authorized acknowledgement, stored Telemetry/Risk/Command/Alarm/Audit records read through a new repository connection, one Alarm Centre button, rejection after logout, and shared-device shutdown. Existing WPF permission cases cover all four roles. No personal application database or user accounts are changed by these tests.

The integration resolution is prepared locally for a merge commit and push to the existing PR branch; remote PR approval and merge remain pending until that update is published.
