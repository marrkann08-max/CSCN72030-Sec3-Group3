# Naitik — Sprint 2

Tasks: T37, T39, T42 and early T47 integration checks. Stories: US-14, US-16 and the US-15 history/export foundation. The project plan places T42 in Sprint 2; the SRS schedules the broader US-15 story in Sprint 3. This change does not claim Sprint 3 completion.

## Changes

- SQLite repository: parameterized UTC queries, deterministic paging, users, WAL, idempotent event IDs, and event-category views over the Events table.
- Background logger: bounded queue, retry on storage failure, visible status, flush at shutdown, and protection against failed status-display observers. The queue is in memory; a permanent storage failure can leave accepted events unsaved. Shutdown reports the unsaved count.
- Authentication: one-time initial Administrator setup, case-insensitive usernames, salted PBKDF2-SHA256 hashes with 600,000 iterations, audited login/logout and user creation, and permission checks at service boundaries.
- History: time/source/severity/type filters, 100-row pages, no-results feedback, Eastern display timestamps with daylight saving, and UTF-8 CSV export of every matching row. Filter inputs explicitly use UTC; an omitted offset is interpreted as UTC. CSV timestamps remain UTC. Formula-like values are neutralized and quotes/newlines are escaped. Export failures preserve the previous destination file.
- Integration: login precedes the main window; Field Crew cannot see Controls; user management and History are Administrator-only. Shared polling, risk assessments, alarm transitions and every completed command attempt feed the logger. Sign-out clears the session and closes the application.

## Team structure and dependencies

Use `naitik/sprint2-tdd`, based on main commit `3761a48409419cb30e73b8170128a37ea77b3c97`. Existing Sprint 1 tests remain in `Watershield.NaitikTests`. Sprint 2 tests use the separate MSTest project `Watershield.NaitikSprint2Tests`, matching the team's Sprint 2 convention.

The supplied handoff expects an `ObservableModel` dashboard and alarm startup hooks that are absent from current main. HistoryViewModel therefore implements INotifyPropertyChanged directly, and MainWindow connects to the actual shared map/controls shell.

The combined application includes these existing Adil sources from `adilbhai/sprint2-tdd` commit `8b4a5fed49395f8af986aaef8eb302ad1b262777`:

- `Core/Alarms/AlarmManager.cs`
- `Core/Recommendations/RecommendationService.cs`
- `App/Alarms/AlarmCentreWindow.cs`
- `DeviceTests/Adil/AlarmTests.cs`

Their implementation is credited to Adil. MainWindow adapts his alarm-window connections to the authenticated user and the current shared shell. His recommendations remain advisory: recommendation approval/override execution and settings-change workflows are separate work. The logger accepts future Decision and Audit events but does not implement those workflows. No teammate branch or main was modified remotely.

## Permissions

| Role | Monitor/map/alarms | Control and acknowledge | History/export | Create users | Future recommendation approval permission |
| --- | --- | --- | --- | --- | --- |
| Operator | Yes | Yes | No | No | No |
| Dispatcher | Yes | Yes | No | No | Yes |
| Field Crew | Yes | No | No | No | No |
| Administrator | Yes | Yes | Yes | Yes | Yes |

## Standard build and test

On Windows with the .NET 8 SDK and NuGet access:

```powershell
dotnet restore WATERSHIELD.sln
dotnet build WATERSHIELD.sln --configuration Release --no-restore
dotnet test WATERSHIELD.sln --configuration Release --no-build
dotnet run --project src/Watershield.App/Watershield.App.csproj
```

The declared dependency is Microsoft.Data.Sqlite 8.0.22. See the test report for the local verification dependency and the remaining exact-version check.

## Demo rehearsal

1. Start the application and create the first Administrator with a unique username and a 12–256-character password. No demo credentials are embedded in the application.
2. Create Operator, Dispatcher and FieldCrew users in Manage users.
3. As Administrator, view History and filter recent Telemetry, Risk, Alarm, Command and Audit events. Use the exact device/source ID where needed.
4. Select a storm scenario, open Alarm Centre, acknowledge an alarm, and demonstrate the separate stored transitions.
5. Cancel a command, then confirm a valid command. Show both attempts and the result in History.
6. Export the filtered history. The export includes all matching pages.
7. Sign out, restart, and sign in as FieldCrew. Controls, History and user management are unavailable. Core permissions also reject prohibited commands.

The database is `%LOCALAPPDATA%/WATERSHIELD/events.db`. Passwords are stored only as salted hashes. Failed logins do not retain their passwords in audit payloads.

## Traceability

| Requirement | Tests / evidence |
| --- | --- |
| REQ-FUN-030, REQ-FUN-031, REQ-INT-006 | FirstStartCreatesPersistentDatabase; AlarmTransitionsPersistAsSeparateRecords; SharedDevicesPermissionsCommandsAndHistoryWorkTogether |
| REQ-FUN-032 | FirstStartCreatesPersistentDatabase |
| REQ-FUN-033 | LockedDatabaseQueuesThenRecovers; LoggerRetriesWithoutBlockingTheCaller; BrokenStatusObserverCannotStopPersistence |
| REQ-FUN-034 | FiltersAndPagingUseParametersAndUtc; HistoryViewModelPagesAndReportsNoResults; EmptyHistoryAndPagingBoundaries |
| REQ-FUN-035, US-16 | LoginRolesLogoutAndFailedAttemptsAreAudited; RolesRestrictActions; ControlsNavigationFollowsTheAuthenticatedRole |
| REQ-FUN-044, user-account portion | BootstrapIsOneTimeAndDeniesSpoofedActors; LoginRolesLogoutAndFailedAttemptsAreAudited |
| REQ-NFR-013 | PasswordsAreSaltedAndVerified; RejectsWeakPasswords; CorruptHashesDenyLogin |
| REQ-NFR-014, concurrency portion | LockedDatabaseQueuesThenRecovers; BootstrapIsAtomicAcrossRepositoryConnections; WAL schema initialization |
| REQ-NFR-015 | FiltersAndPagingUseParametersAndUtc; HistoryDisplaysEasternTimeWithDaylightSaving |
| REQ-INT-010 | ExportIncludesEveryFilteredPageAndQuotesCells; CsvEscapesFormulasQuotesAndNewlines; FailedExportPreservesTheExistingFile |
| T47, devices/core/SQLite and WPF permissions | SharedDevicesPermissionsCommandsAndHistoryWorkTogether; AlarmTransitionsPersistAsSeparateRecords; WpfPermissionTests |

Full crash recovery, eight-hour endurance, usability sessions, coverage targets and recommendation execution are not claimed by these checks.
