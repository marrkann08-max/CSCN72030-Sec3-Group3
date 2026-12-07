# SRS change log: original SRS vs delivered prototype

Compares `BEFORE_1947_SRS_WATERSHIELD` (v1.0, 13 Oct 2026) with `main` at `7877809` (7 Dec 2026, after Adil's PR #30). It is meant to be
copied into the SRS's *Appendix 1 – Change Log* once the team agrees it.

**7 December integration update:** the locally staged integration now includes the Public and Field Crew route views described in rows 11�12. Saved operating settings apply to every signed-in role (the role-loading gap in row 1 is fixed). The remaining gaps in those rows, including recorded service times and damaged-settings recovery, remain open. This is a local verified integration, not a final release or confirmation that every story is complete. Historical comparisons below describe their named baseline. See [verification record](sprint3-integration-verification.md).

**Status values**
- **Implemented:** works as written.
- **Changed:** delivered differently from the SRS wording.
- **Partial:** some of it works.
- **Pending merge:** built on a branch but not in `main`.
- **Deferred:** not built.

**Agreed?**
- **Yes (documented):** the change is already recorded in the owner's sprint notes or PR.
- **Needs sign-off:** the team still has to confirm it at the final review.

Acceptance criteria are **not** rewritten here. Unfinished items stay listed as gaps.

## Changes and gaps

| # | Requirement / story | What changed or is missing | Why | Status | Agreed? | Evidence |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | REQ-FUN-005, REQ-FUN-044, US-19 | Administrator **Settings** window ✔: polling interval 1–60 s and the Elevated/High/Critical thresholds, applied without a restart, each change audited with name, old and new value. **Gaps:** saved settings are only loaded when an Administrator signs in, so other roles keep 2 s and the default thresholds, and `risk.json` isn't read for them; a damaged `settings.json` stops an Administrator signing in. Risk weights can't be changed in the window. | Delivered by Adil in Sprint 3. The gaps were found in review. | Partial | Needs sign-off | PR #30 (`SystemSettings`, `SettingsWindow`, `Sprint3AcceptanceTests`); review comment on #30 |
| 2 | REQ-FUN-044 (user accounts part) | The Administrator creates accounts with Manage users. Editing or removing accounts isn't provided. | Kept to the account-creation part delivered in Sprint 2. | Partial | Yes (documented) | PR #24, `docs/naitik-sprint2.md` |
| 3 | REQ-FUN-007 | Delivered as status **STALE** after 3 polling intervals ✔. A device that reports a fault is shown as **FAULT**, not OFFLINE. OFFLINE is kept for "not running" (stopped or switching scenario). | A device can be running but faulty, and operators need to tell that apart from switched off. | Changed | Needs sign-off | `TelemetryManager` quality rules; `TelemetryManagerTests`; [modules doc §3](hassnain-sprint3-modules.md#3-status-quality-freshness-and-history) |
| 4 | REQ-FUN-009 | Malformed rows are skipped and the next valid row is used ✔. The device raises an event for each skipped row, but **those events are only listened to during the pre-switch file check** (`DeviceFactory.ValidateScenario`), not while polling, so skipped rows aren't written to the event log. | The logging integration connected telemetry, risk, alarms and commands, but not device events. | Partial | Needs sign-off | No `EventRaised` subscriber during polling in `src/`; `FaultHandlingTests` |
| 5 | REQ-FUN-038, US-4 (segment details) | The details card shows risk, contributing readings and nearest vehicles ✔. **Last service time** always says "No recorded service" because no module records service times yet. | Needs service records from the logging/dispatch module (Naitik). | Partial | Needs sign-off | `MapViewModel.LastServiceText`; PR #23; `MapRoadListTests` |
| 6 | US-4, REQ-FUN-037, REQ-NFR-006 (coverage) | The map loads 20 road segments and polls 13 devices, but all simulated sensors report for **one** segment (Fairway Rd N, 23084). The other 19 roads always show *Unavailable*. | The Sprint 1 device design has one device of each type. Spreading sensors across roads needs more scenario data and an agreed design. | Changed | Needs sign-off | `DeviceFactory.Create(…, roads[0].Id, …)`; [modules doc §1](hassnain-sprint3-modules.md#1-how-the-13-devices-are-created-and-started) |
| 7 | REQ-FUN-045 | Roads come from the City of Kitchener open data Roads service ✔. The extract is the service's first 20 records, so the roads are spread across the city rather than forming one connected area. | Simplest reproducible query; enough to show 20 segments. | Changed | Needs sign-off | `data/map/roads.geojson`; `RoadNetworkTests.Load_RealKitchenerFile…` |
| 8 | US-10, REQ-FUN-022/024 (route ↔ dispatch ↔ map) | Dispatch, route assignment and vehicle position all work on their own ✔, but they **aren't linked**. Dispatching or assigning a route doesn't move the plow on the map; each controller replays its own CSV. | Linking needs Naitik (dispatch), Prisha (route, vehicle) and Hassnain (map) to agree a shared vehicle model. | Partial | Needs sign-off | `OperatorTargetFactory`; `OperatorIntegrationTests`; [release checklist](release-checklist.md) |
| 9 | US-12, REQ-FUN-028 | Approving or overriding a recommendation with a written reason is **not built**. Recommendations are shown in the Alarm Centre as advice only. | Sprint 3 scope; decision workflow not started. | Deferred | Needs sign-off | `RecommendationService`; `docs/naitik-sprint2.md` ("recommendations remain advisory") |
| 10 | US-13, REQ-FUN-029 | The before/after response trend and the **"No improvement"** flag are **not built**. | Depends on US-12 decisions and risk history per segment; no owner assigned yet. | Deferred | Needs sign-off | Not in `src/` |
| 11 | US-17, REQ-FUN-041 | The Field Crew **route view** is on `keshav/sprint3`, not in `main`. Today Field Crew users get the operator screens without Controls, History or Manage users. | Work in progress at the time of writing. | Pending merge | Yes (documented) | `keshav/sprint3` commit `e357943`; `docs/prisha-sprint3-gui-reference.md` |
| 12 | US-18, REQ-FUN-042/043 | The **Public road conditions** view (no login) is on `keshav/sprint3`, not in `main`. | Work in progress at the time of writing. | Pending merge | Yes (documented) | `keshav/sprint3` commit `d308c3f` |
| 13 | US-15, REQ-FUN-034 | History search and CSV export work ✔, but only for **Administrators**. The SRS story names a "supervisor", which isn't one of the four roles in REQ-FUN-035. | The supervisor duties were mapped onto the Administrator role. | Changed | Yes (documented) | PR #24, `docs/naitik-sprint2.md` permissions table |
| 14 | REQ-FUN-030 | Telemetry, risk, alarms and their state changes, commands (including cancelled ones), log-ins and configuration changes are stored ✔. Recommendation decisions can't be stored because that feature doesn't exist yet (row 9). | Follows from the deferred feature. | Partial | Needs sign-off | `SqliteEventRepository`; PR #24; settings audit in PR #30 |
| 15 | REQ-FUN-019 | A suggested action is produced for every High or Critical alarm ✔. It's advisory and executes nothing. | As designed in the SRS ("the operator makes the final decision"). | Implemented | — | PR #25, `RecommendationService` |
| 16 | US-21, REQ-NFR-011/012 | CI originally only built the solution. It now builds **and runs all tests** on every push and pull request ✔. Tests are split per member across MSTest and xUnit projects. | Fixes the original gap against US-21. | Implemented | Yes (documented) | `.github/workflows/build.yml` |
| 17 | US-22 | Usability testing with real participants and SUS scores is **not complete**. Session materials are ready. | Depends on scheduling participants. | Pending | Needs sign-off | `docs/prisha-sprint3-ux-session-pack.md`, `docs/prisha-sprint2-usability-plan.md` |
| 18 | REQ-NFR-004 | An 8-hour run without crashing or memory growth hasn't been tested. The database grows about 60 MB per 30 minutes because every cycle is logged. | Not scheduled; found while preparing the build guide. | Not verified | Needs sign-off | [build guide §7](build-guide.md#7-where-the-app-stores-its-data) |
| 19 | REQ-FUN-010, US-20 | Scenario switching now checks all 13 files of the new scenario **before** stopping the current one. A missing or broken file keeps the current scenario running and names the file. The header also shows the active scenario. If the very first start fails, the error appears only in the status bar (the old "Map unavailable" message was removed). | Safer switching during a demo or shift (Adil). | Changed (improvement) | Yes (documented) | PR #30, `DeviceFactory.ValidateScenario`, `Sprint3AcceptanceTests` |
| 20 | REQ-NFR-001, -002, -003 | Timing targets (on screen within 1 s, alarm within 2 s, start within 10 s) are met in normal use but **weren't measured** as performance tests. | No timing harness. | Not verified | Needs sign-off | Rehearsal notes only (`docs/prisha-sprint2-live-rehearsal.md`) |

## Delivered as specified (for reference)

These were checked against the final build and need no change entry:

- 13 device objects with looped CSV replay (REQ-FUN-001/002/004).
- The TelemetryPacket contract (REQ-INT-001/002).
- Scenario switching (REQ-FUN-010, US-20).
- Risk score and levels 0–39 / 40–59 / 60–79 / 80–100 (REQ-FUN-011/012).
- Road-risk and device-health alarms with three states, no duplicates and automatic clearing (REQ-FUN-014–018).
- Alarm Centre and acknowledgement (REQ-FUN-040).
- Command confirmation, validation and results (REQ-FUN-025/026/027).
- Login with four roles (REQ-FUN-035).
- Dashboard and device panel (REQ-FUN-036/039).
- One device's failure doesn't stop the others (REQ-NFR-005).
- The "Simulated data — prototype" label (REQ-NFR-018).
- SQLite through `IEventRepository` (REQ-INT-006).

## Suggested entry for SRS Appendix 1

| Date | Version/Desc. | What changed (summary) |
| --- | --- | --- |
| Dec. 2026 | 1.1 Delivered prototype | Recorded the differences between the SRS and the delivered prototype (`main` 7877809): Administrator settings delivered, but only applied to Administrator sessions; scenario switching validates files first; FAULT shown separately from OFFLINE; sensors on one road segment only; no service times; dispatch, route and map not linked; US-12 and US-13 deferred; Public and Field Crew views pending merge; History limited to Administrators; usability, endurance and timing not yet verified. See `docs/srs-change-log.md`. |
