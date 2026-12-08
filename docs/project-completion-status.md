# Project completion candidate: implementation and verification

Date: 7 December 2026. Branch: `keshav/sprint3`. Base commit: `4d80409` plus the working changes accompanying this report. This is a tested local candidate, not a release tag or a claim that participant testing is complete.

## Gaps implemented

- Linked six-vehicle dispatch, predefined route feedback, GPS movement, selected equipment and crew assignment synchronization; blocked Out of Service vehicles; recall returns to the depot.
- Observed treatment passes create UTC SQLite service events. Map and Public show restored last-service timestamps; the no-login view reads only a public-safe timestamp export.
- Dispatcher/Administrator recommendation approval and override, required reason, complete ordered confirmation, current permission/evidence rechecks, audit-before-execution and stop-on-failure behavior.
- Observed-risk graph, response markers/before-score, configurable observation period and No improvement only with continuous valid evidence. Old data gaps before a new response do not invalidate its later observation window.
- Independent sensor instances for all 20 roads; six fleet vehicles. The original 13 classes are reused in **171 device instances**, with deterministic offsets into the same 39 scenario files. No readings are random or taken from live municipal sensors.
- Damaged-settings recovery preserves the bad file and activates validated defaults; saved settings apply across roles. Alarm levels follow configured thresholds.
- Device/skipped-row events reach SQLite. App telemetry/risk sampling is every ten seconds without duplicating full history buffers; urgent events remain immediate. Old polling/control logging subscriptions are detached.
- Coverage collection/70% gate, requirement traceability, updated user/build/release documentation and a runnable window verification tool.

## Automated test result

```powershell
dotnet test WATERSHIELD.sln -c Release -m:1 -nr:false -p:UseSharedCompilation=false -p:NuGetAudit=false --collect:"XPlat Code Coverage" --logger "trx;LogFileName=approved-controls.trx"
.\tools\Test-Coverage.ps1
```

| Project | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Watershield.DeviceTests | 166 | 0 | 0 |
| Watershield.HassnainSprint2Tests | 50 | 0 | 0 |
| Watershield.MuhammadTests | 14 | 0 | 0 |
| Watershield.NaitikSprint2Tests | 60 | 0 | 0 |
| Watershield.NaitikTests | 37 | 0 | 0 |
| Watershield.PrishaSprint2Tests | 37 | 0 | 0 |
| **Total** | **364** | **0** | **0** |

Merged Core/Devices executable-line coverage: **95.59%** (2429 / 2541 lines), above the SRS 70% target. This percentage excludes WPF/App code; its window and binding checks are listed separately. Raw TRX/Cobertura files remain in ignored TestResults folders, and CI uploads equivalent evidence after the author pushes.

The new real-controller test approves a three-step plan and checks dispatch/GPS/equipment feedback plus SQLite decisions/commands, then verifies a reasoned warning override appears in the Public mapping. Other new cases cover rejected/cancelled decisions, revoked permission, lost evidence, partial failure, missing trend evidence, service persistence, settings repair, isolated road faults and role-specific WPF screens. Role checks include Operator, Dispatcher, Field Crew and Administrator.

## Actual-window smoke measurement

The verification tool hosted the real MainWindow, rotated Dashboard/Devices/Map and all three scenarios, and used isolated temporary SQLite logging without sign-in or production data.

| Measurement | Observed |
| --- | --- |
| Real elapsed duration | 60.45 seconds |
| Polling cycles / scenario sessions | 30 / 3 |
| Device instances / roads / vehicles | 171 / 20 / 6 |
| First data at the window | 0.512 seconds |
| Longest core-to-UI-binding callback | 117.57 ms |
| Peak process working set | 184.97 MB |
| Result | Passed within this one-minute scope |

This is **not** an eight-hour endurance result, a sign-in timing measurement, participant usability evidence or certification of performance on the lab laptop. Commands continue to consume independent scenario observations; no causal weather-improvement claim is made.

Release solution compilation completed with **0 warnings and 0 errors**.

## Built candidate

Self-contained Windows x64 publish: `artifacts/completion-candidate`. The package contains its runtime, all 39 scenario CSVs, `fleet.csv`, `risk.json` and `roads.geojson`. Use the executable directly:

```powershell
.\artifacts\completion-candidate\Watershield.App.exe
```

Append `--public` for the separate no-login light-snow replay. Use the signed-in session's **Public view** button to share that session's current storm and warning states. The built package is a working-tree candidate; rebuild and record the final commit/tag after review.

## What still cannot be marked complete

**Approved controls completed:** account role/enabled-state editing with transactional audit and last-admin protection is implemented and tested. The main review/build rule is saved. [Implementation record](pending-controls-approval.md). No real application accounts were edited.
1. **Real usability sessions:** actual participants, observations, SUS responses/results and severe-issue disposition; materials are prepared but results cannot be invented.
2. **Eight-hour run:** the verifier accepts `28800` real seconds; only a 60-second run is recorded above.
3. **Final release steps:** author commit/push, teammate review, successful CI, release tag/package and actual demo-laptop rehearsal, then presentation/submission.

[Traceability](requirements-traceability.md), [user guide](user-guide.md), [SRS differences](srs-change-log.md) and [release checklist](release-checklist.md) identify the implementation and remaining gates. The presentation is therefore not yet the only outstanding task.

Account verification also covers legacy schema migration without changing hashes, permission changes on active sessions, disabled-account sign-in rejection, audit-failure rollback, competing Administrator demotions and concurrent logout during a permission lookup.
