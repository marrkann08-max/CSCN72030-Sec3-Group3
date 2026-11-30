# Prisha Sprint 2 delivery and verification

## Delivered

- T35: wireframes and style specification in `prisha-sprint2-design.md` and `prisha-sprint2-design/wireframes.svg`.
- T36: integrated Dashboard, Devices, Map and Controls pages. The shell consumes the team's telemetry, risk, alarms, authentication and operator controls.
- Devices show status, values with units, reading age, last valid reading time and current errors. Selection survives updates; history and numeric trends use the latest 20 readings.
- Dashboard summarizes current device health, weather, vehicle availability, current road risk and active alarms. Unavailable data is labelled. Critical alarms appear first.
- Control navigation follows the authenticated permission immediately; revoking permission returns the user to a viewable page. Shared command confirmation, logging and alarm acknowledgement remain in the team components.
- T44 preparation: five-participant task plan and blank results/SUS template. No participant results have been invented.

## Verification

Release build and publish succeeded on 29 November 2026. Devices-page renders were visually inspected at 1366x768 and 1920x1080. Automated shell checks exercise both sizes, device selection and permission revocation.

The Prisha test project contains 36 automated cases and passed before the final permission fix. In the final combined local run, the other five projects passed 250 cases, including all 41 Naitik Sprint 2 cases. Windows Application Control blocked loading the Prisha test assembly in that run (0x800711C7), so the pushed revision must also pass the full GitHub Actions run. The security setting was not changed.

The initial FieldCrew visibility regression was reproduced by the existing role test and fixed by binding directly to the session view model before first render.

## Release rehearsal

1. Publish `src/Watershield.App` in Release configuration and keep its data folders alongside the executable.
2. Launch the published `Watershield.App.exe` directly on the demo laptop, using a team-provided sample account. The framework-dependent build requires the .NET 8 Windows Desktop runtime.
3. Check all three scenarios, polling, device selection, 20-reading history and a numeric trend after enough polling cycles.
4. Check map selection, alarm display/acknowledgement and permitted controls. Cancel an action and confirm no command executes. Test a view-only account too.
5. Rehearse keyboard navigation and focus with the actual display scaling. Record results and any fixes in the usability results document.

## Remaining human acceptance work

- Team review of the integrated UI and PR.
- Live keyboard/pointer rehearsal on the actual demo laptop.
- Five real participant sessions, task timings/errors/comments, SUS scores and any follow-up fixes/retests. Target mean SUS is at least 70. Until these are recorded, T44 evaluation and final release acceptance remain pending.
