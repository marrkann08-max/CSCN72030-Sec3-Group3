# Prisha Sprint 3 UX session pack (T51, T60 / US-22)

Status: prepared only; no pilot, visitor or SUS results recorded. Based on the leader's supplied instructions. The professor's original uploaded sheet was not available for independent comparison in this workspace; check the final pack against it before hosting.

## Project and team

Project: WATERSHIELD, Group 3. Members: Keshav, Prisha, Hassnain, Adilbhai, Naitik. Confirm required full names with the team before submission. Host date: __; start/end: __; location: __; build commit: __; executable: __; display resolution/scaling: __; facilitator: __; note-taker: __.

Use simulated data and sample accounts. Participants sign in themselves. Do not collect passwords. Obtain permission to take notes; collect only the tester name/team/start time required by the course. Keep named attendance locally or in the course submission, not in public GitHub. Public findings should use tester IDs only.

## Story A — US-3 device monitoring

As an operator, I want current device readings and their age so I can judge whether the data is trustworthy.

Scenario (read to tester): You have taken over a winter maintenance shift. Before making a treatment decision, you need to check the humidity sensor. Find its current reading and decide whether the information is current. Inspect recent readings and explain whether the value is changing.

Observable acceptance criteria:
- A1: Finds the humidity sensor and correctly reports its current value, unit and status.
- A2: Finds the reading age and last valid reading time and explains their meaning.
- A3: Locates the latest 20 readings and uses the numeric trend or history to explain a change.

Allow 20 polling cycles before starting. Record the values actually visible at the time, since the simulation changes. Do not tell the tester which page, button or keyboard shortcut to use.

## Story B — US-9 equipment control

As an operator, I want confirmation and validation before equipment commands so I can change treatment safely.

Scenario (read to tester): A road needs more salt treatment during your shift. Set the salt output to 60% and check whether the system accepted it. You then consider lowering the blade, but change your mind before approving the action. Finally, investigate how the system responds when you request salt output of 130%.

Observable acceptance criteria:
- B1: Confirms salt output 60%, observes Success and state 60.
- B2: Starts a blade DOWN command and cancels before execution; observes cancellation and no commanded-state change.
- B3: Attempts salt output 130%, observes rejection/clear 0–100% validation, and confirms the commanded salt output remains 60.

Use an authorized sample account. Record commanded state separately from CSV-driven telemetry, which may change independently. Check the shared panel's command-result feedback rather than treating every telemetry change as a sent command. If permissions or missing data prevent the task, mark Blocked and record the reason.

## T51 internal pilot

Ask one teammate to try both scenarios with no coaching. Record ID, role, prior exposure, build/date, each criterion achieved, elapsed time, hesitation, mistakes, hints and their feedback. A hint changes the result to Assisted. Do not count the pilot automatically as an independent SRS participant. After the pilot, revise ambiguous task instructions without adding navigation clues. Record each revision and why; use a new version of the same materials for the hosted session.

## Hosted session procedure

1. Record host date/time and attendance locally. Explain: We are testing the interface, not you. Please think aloud. You can stop at any time. May we take anonymous notes?
2. Read a scenario exactly as written. Start timing when the tester finishes reading. Let them operate the app. Observe without teaching; offer help only after recording the difficulty. End timing when they finish or stop.
3. Record each criterion as Achieved, Assisted, Not achieved or Blocked. Record actual hesitation, errors, hints and unexpected behaviour in their own words where practical. Do not use example observations as data.
4. Ask: What was easy? What was confusing? Was feedback clear? Would you feel confident using it again, and why?
5. Collect the ten-item SUS questionnaire in the Sprint 2 plan if meeting US-22. Score complete valid responses only: odd response minus 1; 5 minus even response; sum times 2.5. Report valid count and mean; target at least 70.
6. Record issues, fixes and retest evidence. Never change an unsuccessful attempt into a success after giving help; record the retest separately.

## Course and SRS requirements

The supplied professor summary requires hosting once and every member individually testing at least one other team's project; it does not specify five testers or SUS. US-22 independently commits the team to five participants and SUS >=70. Keep both requirements visible. Do not silently reduce the SRS scope: any change needs a dated team agreement, rationale, revised requirement and approval record. Five participants and SUS remain pending unless actual records or an agreed scope change exist.

Use the results template for the pilot, each visitor, the team-participation table and submission summary. The facilitator must not impersonate participants or infer a teammate's attendance.
