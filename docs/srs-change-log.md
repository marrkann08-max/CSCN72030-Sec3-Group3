# SRS delivery differences and remaining verification

Updated 7 December 2026 for the local completion candidate based on `4d80409` plus the staged gap-completion changes. This is not a release tag. Original acceptance criteria are unchanged; evidence is mapped in [requirements traceability](requirements-traceability.md).

| Requirement / story | Current delivery | Status |
| --- | --- | --- |
| US-1–3, REQ-FUN-001–009 | The original eight monitored/five controller classes remain. The common app now runs 171 instances for 20 roads and six vehicles. Each road has independent sensor instances reading deterministic offsets of the scenario CSVs; this is simulated coverage, not real municipal sensing. Device faults remain isolated; skipped rows/device events now reach SQLite. | Implemented; instance count expanded |
| US-4, REQ-FUN-037/038 | Risk colours, sensor markers, six vehicle positions, nearest vehicles, current readings and recorded service times. Service means an observed simulated pass along the destination road with blade down or salt above zero; dispatch alone is insufficient. | Implemented |
| US-5–8 | Configurable risk rules, alarms, acknowledgement/clearing and nearest-available-vehicle recommendations. Alarms now follow configured risk levels instead of hard-coded score cutoffs. | Implemented |
| US-9–11 | Confirmed/validated blade, salt, route, sign, dispatch and recall commands. Fleet GPS, route, dispatch and equipment share state. Out of Service vehicle entries are disabled. Return-to-depot completes the Returning → Available transition. | Implemented |
| US-10, route geometry | R-01/R-02 are deterministic groups of mapped road segments. A dispatch follows an accelerated 20-second path to and along its destination road; this is not a real route planner or travel estimate. Existing crew bindings synchronize after authorized assignment/dispatch. | Prototype simulation detail |
| US-12, REQ-FUN-028 | Dispatcher/Administrator approval and override; required reason; one ordered confirmation; audit before execution; reject cancelled/unauthorized/no-evidence decisions; stop on failed steps and explain partial results. | Implemented |
| US-13, REQ-FUN-029 | Bounded observed-risk graph, response markers and before-score, configurable observation period, No improvement only with continuous valid evidence. Weather is independent CSV replay; no causal treatment claim. | Implemented |
| US-14–15 | SQLite telemetry/risk, alarms, commands, decisions/results, service, device and audit events; queued retry; stable history paging and CSV. Telemetry/risk are sampled every ten seconds in the app and exclude repeated history buffers; urgent events remain immediate. | Implemented |
| US-16 | Four authenticated roles and no-login Public mode. Direct dispatch/route controls are limited to Dispatcher/Administrator; Operator retains blade/salt/sign controls. | Implemented |
| US-17–18 | Explicit Field Crew assignments, matching equipment, route alarms, read-only map; Public DTO allowlist and last-service timestamps. Standalone Public runs its own light-snow replay and reads only public-safe service timestamps, not user credentials. | Implemented |
| US-19, polling/risk/response settings | All signed-in roles load the saved configuration. Runtime interval changes do not restart devices. Damaged settings preserve the original file and activate validated defaults with a warning until an authorized explicit save. | Implemented |
| REQ-FUN-044, account editing | Confirmed role/enabled-state updates, transactional audit, last-enabled-admin protection and active-session permission rechecks now accompany account creation. User approval granted on 7 December. | Implemented |
| US-20 | Validate replacement files before stopping the old scenario, show active scenario, retain previous scenario on validation failure. First-start failures show a map/error message. | Implemented |
| US-21 | Build/test workflow now collects coverage, checks the 70% Core/Devices line target and uploads test evidence. Main protection requires one approving review and successful GitHub Actions build, dismisses stale approvals and applies to administrators. Saved after user approval and GitHub verification. | Implemented |
| US-22 | Session pack and observation/SUS templates exist. Actual participant sessions, feedback and scores are not supplied and cannot be invented. | Real sessions pending |
| REQ-NFR-001/003/006 | A one-minute actual-MainWindow smoke check covered three scenarios, 171 instances, 20 roads and six vehicles. See current test report for measured startup/callback/memory. It used isolated history and no sign-in. | Measured within that stated scope |
| REQ-NFR-004 | Runnable verifier supports 28,800 real seconds. Only a 60-second run has been observed so far. | Eight-hour run pending |
| REQ-NFR-010/011 | Coverage collection/70% gate and requirement-to-test matrix are in the repository. Final numbers are in the completion report. | Automated evidence recorded |
| REQ-NFR-017 | Known MSTest analyzer warnings corrected; release compilation is checked again for the candidate. | Build gate |

Other documented design choices remain: Fault and Stale distinguish invalid readings from stopped devices; Supervisor maps to Administrator; History is Administrator-only; map geometry comes from the shipped City of Kitchener extract. These are prototype decisions, not newly claimed professor-approved requirement changes.

Final delivery still needs the author commit/push, teammate review, successful CI, a release tag/build and the demo laptop rehearsal. No participant attendance, SUS score, final release sign-off or eight-hour result is claimed by this document.
