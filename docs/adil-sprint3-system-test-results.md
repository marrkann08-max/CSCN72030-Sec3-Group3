# Adil Sprint 3 system-test results

## Automated verification

| Date | Build identifier | Tester | Result |
| --- | --- | --- | --- |
| 2026-12-06 | Branch `adilbhai/sprint3`, commit `3b2d993`, base `464adff` | GitHub Actions (`windows-latest`, .NET SDK 8.0.428) | Release solution build passed. Full solution test run passed: 293 passed, 0 failed, 0 skipped across six test assemblies. The workflow reported three existing MSTest analyzer warnings in shared Keshav and SaltSpreader tests. [Workflow run](https://github.com/marrkann08-max/CSCN72030-Sec3-Group3/actions/runs/47726938742). |
| 2026-12-06 | Local checkout, branch `adilbhai/sprint3`, commit `4b99732`, .NET SDK 8.0.428 | Codex | Release solution build succeeded with 0 errors. Full solution test run passed: 293 passed, 0 failed, 0 skipped across six test assemblies. Restore reported NuGet vulnerability-audit access warnings; build and tests completed successfully. |

## Built-app walkthrough

| Check | Observed result | Status |
| --- | --- | --- |
| Administrator sign-in | First-time setup completed with the user-provided Administrator account; dashboard showed that account signed in. | Observed |
| Light snow | Active scenario and selector both showed Light snow. Status showed all 13 devices reporting. Observed High risk. Road friction was 0.48 and condition SNOW in the later live sample; playback advanced through changing readings. | Partial pass; first-cycle values not captured |
| Heavy snow | Switch succeeded and active scenario changed. All 13 devices reported; Critical risk was observed. Later device samples included friction 0.38, condition SNOW, snow depth 10.3–11.5 cm, and surface temperature −8.5 °C. | Partial pass; first-cycle values not captured |
| Freezing rain | Switch succeeded and active scenario changed. All 13 devices reported; High risk was observed. First visible sample included friction 0.35, condition WET, snow depth 0.5 cm, and surface temperature −2.7 °C. | Partial pass |
| Re-select Light snow | Switch back succeeded; selector and active-scenario label agreed. Selected-device history restarted with a fresh short series. | Pass for visible selector/state and playback restart |
| Invalid polling interval | Saving `0` produced the message `Polling interval must be a whole number from 1 to 60 seconds.` The active polling display remained 2 seconds. | Pass |
| Invalid risk thresholds | Unordered thresholds (70/60/80) were rejected with `Risk weights, thresholds and level boundaries must be valid and ordered.` Existing configuration remained displayed. | Pass |
| Valid polling update / persistence / audit | Attempted changing polling from 2 to 5 seconds. Save failed with `Access to the path is denied`; display stayed at 2 seconds. Persistence and audit entry were therefore not verified. | Blocked in this local run |
| Alarm acknowledgement | Clicking `Acknowledge selected` displayed `Acknowledgement recorded.` The selected alarm still displayed `ActiveUnacknowledged` and `Acknowledged by: —` during subsequent live refreshes. The state transition was not verified and needs investigation. | Inconclusive; possible reproducible UI/state defect |
| Missing/invalid scenario file | No conclusive built-app result recorded. | Not run |
| Salt-spreader command feedback / invalid-command preservation | No conclusive built-app result recorded. | Not run |
| Loop boundary after final CSV row; controls/map/alarm device-set consistency | No conclusive built-app result recorded. | Not run |

## Remaining work and limitations

- The app-data save error prevented verifying an accepted settings update, next-cycle polling change, persistence across restart, and its audit record in this environment. Invalid-setting validation and preservation of the displayed 2-second polling value were verified.
- Alarm acknowledgement needs a focused follow-up: the UI reported success while the live alarm still showed unacknowledged. Do not treat alarm acknowledgement as passed based on the success message alone.
- Missing/invalid scenario-file handling, malformed CSV row behavior, full 50-row loop boundary, all controller feedback, alarm clearing, and map/dashboard/control consistency still need actual execution.
- The repeatable setup, actions, and expected outcomes are in `docs/adil-sprint3-system-test-plan.md`. CI and local automated tests do not replace these interactive checks.
