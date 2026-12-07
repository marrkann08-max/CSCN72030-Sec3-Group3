# Adil Sprint 3 system-test results

## Execution record

| Date | Build identifier | Tester | Result |
| --- | --- | --- | --- |
| 2026-12-06 | Branch adilbhai/sprint3, commit 3b2d993, base 464adff | GitHub Actions (windows-latest, .NET SDK 8.0.428) | Release solution build passed. Full solution test run passed: 293 passed, 0 failed, 0 skipped across six test assemblies. The workflow reported 3 existing MSTest analyzer warnings in the shared Keshav and SaltSpreader tests. [Workflow run](https://github.com/marrkann08-max/CSCN72030-Sec3-Group3/actions/runs/47726938742). |
| 2026-12-06 | Local checkout, branch adilbhai/sprint3, commit 4b99732, .NET SDK 8.0.428 | Codex | Release solution build succeeded with 0 errors. Full solution test run passed: 293 passed, 0 failed, 0 skipped across six test assemblies. The WPF app reached its first-time Administrator setup screen. Interactive scenario/settings walkthroughs were not run because the user chose to create the initial Administrator account themselves. Local restore reported NuGet vulnerability-audit access warnings; build and tests completed successfully. |

## Checks still requiring execution

- [x] Release solution build and all solution tests on Windows/.NET 8 through the linked Actions run.
- [x] Automated Adil device and Sprint 3 acceptance tests included in the 293 passing solution tests.
- [ ] Run light-snow, heavy-snow, and freezing-rain in the built WPF app and record observed device count, readings, risk, alarms, and controller feedback.
- [ ] Switch between scenarios repeatedly and inject missing and invalid required files while checking active selector/system preservation.
- [ ] Verify polling changes, threshold changes, persistence after restart, and Audit history records through the UI.

The WPF app is currently waiting at first-time Administrator setup. The user will complete that setup and sign in before the pending interactive checks can be run.

The repeatable actions and expected outcomes are in docs/adil-sprint3-system-test-plan.md. Fill in this file only after running each check; attach CI/build output and screenshots or logs where available.
