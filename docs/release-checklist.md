# Remaining release steps

Updated 7 December 2026. The original team sources are integrated in `4d80409`. The working gap-completion changes add dispatch/route/GPS coordination, recorded treatment passes, recommendation decisions, response trends, 20-road observations, six vehicles, settings recovery and coverage checks. See [completion report](project-completion-status.md) and [traceability](requirements-traceability.md).

## Implemented and to be committed

- [x] Team integration and shared Public/Field Crew views.
- [x] Linked six-vehicle dispatch, route/equipment state and map movement; reject Out of Service vehicles.
- [x] Recorded simulated road treatment passes, SQLite restoration and public-safe service timestamps.
- [x] Dispatcher/Administrator recommendation approval/override with mandatory reason, ordered confirmation and audit.
- [x] Observed risk trend, response markers, configured observation period and No improvement with valid evidence only.
- [x] Independent sensor instances on all 20 mapped roads, CSV device-event logging and failure isolation.
- [x] Settings recovery/all-role loading, configurable observation period and consistent risk-level alarms.
- [x] Automated coverage collection/check and requirement-to-test matrix.

## Approved controls completed

- [x] Administrator role/enabled-state editing, confirmation, transactional audit, last-admin protection and active-session permission rechecks. No real accounts were edited.
- [x] GitHub main protection: one approving review, passing build, stale approvals dismissed, requirements apply to administrators. Saved after GitHub verification.

## Real evidence and final delivery

| Check | Who must complete it | Current status |
| --- | --- | --- |
| Commit and push the staged changes | Keshav | Pending author action |
| Teammate review and passing GitHub CI on the new commit | Another teammate | Pending push/review |
| Actual usability sessions, observations, SUS scoring and severe-issue disposition | Whole team; facilitator confirmed by team | Materials exist; actual results not supplied |
| Eight-hour continuous verification (28,800 real seconds, under 500 MB) | Team verification run | Verifier ready; one-minute smoke only completed |
| Published-app sign-in/commands/Public/Crew/history rehearsal on the demo laptop | Demo presenters | Automated evidence exists; manual rehearsal pending |
| Final test report and package name the same release commit | Team | Rebuild/update after commit and approval |
| Release tag and final published package | Team | Do after verified/reviewed release commit |
| Course submissions and presentation | Whole team | Confirm owners/dates; no submission is claimed |

Do not tick participant attendance, SUS scores, the eight-hour check or final release sign-off from automated unit-test output. There is no fabricated evidence in this checklist.
