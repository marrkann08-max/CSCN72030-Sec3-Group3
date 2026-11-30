# Sprint 2 demo and participant session guide

## Before the demo

Open the published Watershield.App.exe directly, with its data folders beside it. Sign in using your sample account. Do not show passwords. Start Light snow and allow at least 40 seconds for 20 polling cycles. Use simulated data only.

## Prisha's two-minute script

“My Sprint 2 work is the dashboard interface, device details and the usability testing preparation. I connected the interface to our team's telemetry, map, risk, alarms and permission services.”

Open Dashboard: “This page summarizes the reporting devices, weather, available vehicles and road risk. Active alarms appear here, with the most urgent first. Missing information is labelled unavailable.”

Open Devices and select Humidity: “Here I can see the device's value, unit, status and how old its reading is. Selecting a device shows its last valid reading, current error, recent history and numeric trend. The history is limited to the latest 20 readings. The selected device stays selected as readings refresh.”

Open Map: “This hosts our team's map component. A road's risk must be read together with its availability or history label.”

Open Controls using an authorized account: “This hosts our shared controls. The user selects a device and a supported action. Confirmation can be cancelled before sending the command.” Start a route action using an allowed route from the current map, then cancel. Check the displayed assignment remains unchanged.

Using a view-only account: “Controls are hidden for a user without control permission. Access also updates if permission is revoked.”

“My acceptance checks cover live readings, clear status and errors, selection and history, trends, alarm ordering and permission-controlled navigation. Our automated build and tests passed. Real participant testing is recorded separately and is only complete after five people finish the tasks and questionnaires.”

Do not claim a participant result or action outcome unless it has actually been observed.

## Facilitator opening

“We are testing the interface, not you. You may stop at any time. Please think aloud. May I take anonymous notes? We will use simulated data. Please do not share your password.”

Use docs/prisha-sprint2-usability-plan.md for the eight tasks. Read each prompt without naming the button that solves it. Time each task, count errors and hints, and record Success, Assisted, Failed or Blocked. Stop timing when the participant finishes. A technical problem is Blocked; a hint makes the attempt Assisted.

After the tasks, have the participant independently answer the ten SUS questions in the plan, each from 1 to 5. Ask what was easiest, most confusing and what they would improve. Thank them.

## Evidence and release decision

Fill one results sheet per actual participant, P01 through P05. Record the tested commit, resolution/scaling, account role and consent. For SUS, subtract 1 from odd answers and subtract even answers from 5; sum and multiply by 2.5. Average only complete valid questionnaires. Record task success separately from SUS. Target mean SUS is at least 70; document fixes and retest observations when issues are found.

A facilitator or automated check is not a substitute for a participant. Leave unanswered fields blank. Do not close T44 before five real sessions and a reviewed summary.

Review PR #26 with the team: https://github.com/marrkann08-max/CSCN72030-Sec3-Group3/pull/26 . The reviewer must make their own approval decision.
