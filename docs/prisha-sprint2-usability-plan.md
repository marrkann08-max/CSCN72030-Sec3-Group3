# Prisha Sprint 2 usability test plan

## Purpose and release gate

T44 evaluates whether participants can understand current conditions, find device evidence and safely cancel an operator action in the integrated WATERSHIELD prototype. Plan five participants before final release. Participant sessions have not been conducted and results remain blank.

Use the same Release build and scenario data on one laptop. Record the commit, build path, Windows display scaling, resolution and participant role. Use sample accounts and simulated data. Give participants anonymous IDs P01–P05. Ask permission before taking notes or recording. Do not record passwords or identifying personal information. Participants may stop at any time.

## Preparation

Build or publish the reviewed branch. Check login, polling, alarms, device selection, map, controls cancellation and application shutdown. Choose an available role with control access for command tasks and a view-only account for permission checks. Verify the allowed routes in the current map rather than assuming old simulation IDs.

Prepare a scenario with a Critical or High alarm and a usable device history. Allow at least 20 polling cycles for history tasks. If a scenario does not produce a critical alarm, record that condition and choose another scenario before timing a participant. Reset between participants. Use an unfamiliar participant where practical, and record prior exposure to the project.

## Session procedure

Allow approximately 20–30 minutes per participant. Explain that the interface is being evaluated. Ask them to think aloud. Read each task without naming buttons or giving the solution. Start timing when the participant finishes reading. Stop when they state the answer or complete the action. Record success independently of completion time.

Use Success, Assisted, Failed or Blocked. Count incorrect navigation, incorrect interpretation and accidental actions as errors. A facilitator hint makes the task Assisted. A broken build or missing scenario makes the task Blocked. Never count a blocked task as participant failure. Record the reason and retest after repair.

## Tasks and acceptance measures

| ID | Participant prompt | Observable success | Time target |
| --- | --- | --- | --- |
| U1 | Find the most urgent active alarm and tell me where it occurred. | Identifies the highest-severity active alarm and its source. | 10 seconds |
| U2 | Find the humidity device and tell me its current value, unit, status and reading age. | Gives all five items correctly using the Devices page. | Record actual time |
| U3 | Find when that device last supplied a valid reading and inspect earlier readings. | Identifies last-valid time and locates the recent-history table. | Record actual time |
| U4 | Inspect how a numeric device reading changed over time. | Selects a numeric metric and interprets trend direction and units, with the table available as equivalent evidence. | Record actual time |
| U5 | Find a road on the map and explain its current risk. | Selects a road and correctly distinguishes current risk from unavailable or historical data. | Record actual time |
| U6 | Start a route assignment, then cancel it before execution. | Cancels confirmation and correctly reports that no command was sent and the assignment was preserved. | Record actual time |
| U7 | Use only the keyboard to reach Devices, select a device and reach the metric selector. | Completes using Tab, arrows and access keys with visible focus. | Record actual time |
| U8 | With a view-only account, find out whether operator controls are available. | Recognizes that Controls are unavailable for this role. | Record actual time |

The ten-second goal comes from the handoff's alarm-identification task. Other tasks have no invented time pass threshold. Analyze task success, assistance, errors and time together.

## SUS questionnaire

After the tasks, collect responses on a five-point scale from strongly disagree (1) to strongly agree (5).

1. I think that I would like to use this system frequently.
2. I found the system unnecessarily complex.
3. I thought the system was easy to use.
4. I think that I would need the support of a technical person to be able to use this system.
5. I found the various functions in this system were well integrated.
6. I thought there was too much inconsistency in this system.
7. I would imagine that most people would learn to use this system very quickly.
8. I found the system very cumbersome to use.
9. I felt very confident using the system.
10. I needed to learn a lot of things before I could get going with this system.

For odd items, subtract 1 from the response. For even items, subtract the response from 5. Sum the ten adjusted values and multiply by 2.5 for a 0–100 SUS score. SUS is a score rather than a percentage. The project target is a mean score of at least 70. Leave incomplete questionnaires unscored and report how many valid responses contribute to the mean.

## Analysis and follow-up

Use the accompanying results template. Report completed participants, success and assistance counts per task, median time for successful attempts, errors, comments and mean SUS. Report exclusions and blocked sessions explicitly. With five participants, describe findings as formative feedback rather than a statistical guarantee.

Turn recurring difficulties and safety-related errors into team issues with severity, evidence and an observable retest condition. Retest changed flows. Keep actual usability outcomes pending until sessions happen.
