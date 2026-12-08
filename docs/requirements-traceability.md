# Functional requirement to acceptance evidence

Current completion candidate, 7 December 2026. Automated references are executable test classes; release/participant rows are manual gates and are not marked passed by a unit test. Source paths are repository relative.

| Requirement | Evidence / test | Scope |
| --- | --- | --- |
| REQ-FUN-001–003 | `SharedDeviceContractTests`, per-member device tests; `OperationalNetworkTests.EveryRoadHasIndependentTrustedInputsAndSixVehiclePositions`; device ownership folders/READMEs | Original 8 monitored/5 controller types; network expands their instances |
| REQ-FUN-004 | Per-member `ScenarioReplayTests`, `DispatchTests`, `SignTests`, `SnowplowBladeControllerTests`, `OperationalNetworkTests` | CSV looping, command overrides and scenario reset |
| REQ-FUN-005 | `Sprint3AcceptanceTests.RunningSystemUsesUpdatedPollingIntervalWithoutRestart`, `Sprint3ViewIntegrationTests` | Cadence and saved settings across all four roles |
| REQ-FUN-006 | `SharedDeviceContractTests`, `TelemetryManagerTests` | Common telemetry contract |
| REQ-FUN-007 | `TelemetryManagerTests`, `RiskEngineTests`, `DeviceRowTests` | Stale/fault evidence cannot be current risk |
| REQ-FUN-008 | `DeviceReadingDetailsTests`, `DashboardTrendTests` | Device reading/history display |
| REQ-FUN-009 | `CompletionRegressionTests.SkippedCsvRowsReachSQLiteBeforePollingAndDetachDoesNotRetainOldSession`, `FaultHandlingTests` | Skipped row logging and session detach |
| REQ-FUN-010 | `Sprint3AcceptanceTests`, `ScenarioDataTests`, `WpfSessionIntegrationTests` | Scenario files, active labels and shared replacement devices |
| REQ-FUN-011–013 | `RiskEngineTests`, `Sprint3AcceptanceTests`, `ResponseWorkflowTests` | Risk arithmetic, reload/settings validation |
| REQ-FUN-014–018 | `AlarmTests`, `Sprint3DeviceFaultTests`, `WpfSessionIntegrationTests`, `CompletionRegressionTests.AlarmsFollowConfiguredLevelsInsteadOfHardCodedScoreThresholds` | Raise, no duplicates, acknowledge, clear, configured levels |
| REQ-FUN-019 | `AlarmTests.RecommendsNearestAvailableVehicle`, `OperationalNetworkTests.ApprovedPlanUsesActualFleetControllersAndOverrideReachesPublicWarningWithSqliteAudit` | Advisory generation and approved execution |
| REQ-FUN-020–021 | `OperatorControlsTests`, `SaltSpreaderControllerTests`, `SnowplowBladeControllerTests`, `OperationalNetworkTests` | Selected-vehicle treatment, reject and cancel |
| REQ-FUN-022/024 | `DispatchTests`, `SnowplowRouteControllerTests`, `OperationalNetworkTests.DispatchMovesVehicleRecordsTreatedRoadAndRecallReturnsToDepotWithPersistentServiceTime`, `CompletionRegressionTests.AuthorizedRouteChangeUpdatesOnlyCrewForThatVehicle` | Linked route, GPS, return and crew bindings |
| REQ-FUN-023 | `SignTests`, `OperationalNetworkTests.ApprovedPlanUsesActualFleetControllersAndOverrideReachesPublicWarningWithSqliteAudit` | Activate/clear and public warning |
| REQ-FUN-025–027 | `OperatorControlsTests`, `WpfSessionIntegrationTests`, `ResponseWorkflowTests` | Confirmation, authorization, validation and results |
| REQ-FUN-028 | `ResponseWorkflowTests`, actual-controller/SQLite test in `OperationalNetworkTests` | Approve, override reason, revalidation, audit, execution order and partial failure |
| REQ-FUN-029 | `ResponseWorkflowTests.TrendShowsBeforeAfterAndFlagsOnlyContinuousNonImprovement`, missing-evidence/bounded-history tests; actual Map rendering in verifier | Observations and response markers; no causal claim |
| REQ-FUN-030–033 | `NaitikTests`, `ServiceTests`, `Sprint3HistoryTests`, `WpfSessionIntegrationTests`, new decision/service tests | UTC SQLite records, first start, queued retry and reopening |
| REQ-FUN-034 | `Sprint3HistoryTests`, `WpfPermissionTests` | Filters, stable paging, CSV and permission checks |
| REQ-FUN-035 | `ServiceTests`, `WpfPermissionTests`, `Sprint3ViewIntegrationTests` | Login, hashing and role-restricted views/actions |
| REQ-FUN-036 | `DashboardSummaryTests`, `DashboardDeviceTests`, `DashboardPermissionTests`, `WpfSessionIntegrationTests` | Common dashboard |
| REQ-FUN-037 | `RoadNetworkTests`, `MapViewModelTests`, `MapRoadListTests`, network tests and actual-window verifier | Geometry, road state, six vehicle markers and updates |
| REQ-FUN-038 | `MapViewModelTests`, `OperationalNetworkTests.DispatchMovesVehicleRecordsTreatedRoadAndRecallReturnsToDepotWithPersistentServiceTime` | Details, nearest vehicles and durable service times |
| REQ-FUN-039 | `DeviceRowTests`, `DashboardDeviceTests`, `Sprint3ViewIntegrationTests` | Expanded device list, readings/quality and age |
| REQ-FUN-040 | `AlarmTests`, `WpfSessionIntegrationTests` | Alarm states and acknowledgement; severity then age in AlarmCentreWindow |
| REQ-FUN-041 | `FieldCrewTests`, `Sprint3ViewIntegrationTests`, crew synchronization regression | Assigned equipment/roads/alarms, no assignment and read-only views |
| REQ-FUN-042–043 | `PublicRoadStatusTests`, service/reopening test, `Sprint3ViewIntegrationTests` | Public allowlist, conditions, warnings and recorded timestamps |
| REQ-FUN-044 | Settings acceptance/recovery tests; `ServiceTests` and `AccountManagementTests` | Creation, role/enable updates, migration, revocation, audit rollback and last-admin protection |
| REQ-FUN-045 | `RoadNetworkTests`, `ScenarioDataTests`, `DashboardShellTests`; source attribution in map documentation | Local static map and simulation labels |
| REQ-NFR-001/003/006 | `tools/WpfVerification` actual-window smoke result | Scoped startup/UI callback, 171 devices, 20 roads, six vehicles; not lab-PC certification |
| REQ-NFR-004 | Run verifier with `28800` real seconds | Pending; 60-second result is not an endurance pass |
| REQ-NFR-005 | Fault tests and operational-network primary-humidity shutdown test | Other roads/devices continue after one failure |
| REQ-NFR-010 | Coverage collector and `tools/Test-Coverage.ps1` | At least 70% merged Core/Devices executable-line coverage |
| REQ-NFR-011/012, US-21 | This matrix, CI build/test/coverage; saved GitHub branch rule | One approving review and passing build required, including administrators; author commit/push and teammate review remain required |
| REQ-SYS-070, US-22 | `docs/prisha-sprint3-ux-session-pack.md` and actual completed result sheets | Real participant evidence remains pending |

Automated test output and coverage artifacts are generated locally/CI and excluded from source control. The completion report records the observed run; after committing, rerun/rebuild on the exact release commit.
