# SQLite logging and history

The WPF session connects telemetry, risk, alarm transitions, command outcomes and audit events to `EventLogger` through `EventLogBindings`. Telemetry uses the sample time, risk uses the evaluation time and alarms use the transition time. Command and audit producers log outcomes at completion. Timestamps are stored in UTC with a source identifier, and alarm acknowledgements carry the authenticated acting username.

## Storage and lifecycle

`SqliteEventRepository` uses the per-user `events.db` under `%LOCALAPPDATA%\WATERSHIELD` by default. `WATERSHIELD_APP_DATA_DIR` can point the application at a separate writable folder, such as a test directory. Initialization creates the `Events` and `Users` tables, time and filter indexes, and the `Telemetry`, `Alarms`, `Commands`, `Decisions` and `AuditLog` views. Risk events are stored in `Events` with type `Risk`. Each repository operation opens its own connection. Event IDs make repeated inserts idempotent.

`EventLogger` serializes the payload and queues events for its background writer. A retriable SQLite, file or permission error surfaces a status warning while the worker keeps the current event and retries at 500 ms intervals. Polling continues during a database lock. The in-memory queue accepts up to 10,000 pending writes and reports rejected events when full or closed. Shutdown closes the queue and allows up to ten seconds to drain it. An ongoing outage can leave unsaved events and is reported as a shutdown error. Records committed to SQLite are available when the database is reopened.

## History and CSV

`HistoryService` enforces Administrator permission before executing searches and exports off the UI thread. The History screen accepts UTC bounds, source or device, severity and event type. Each search captures the current insertion boundary. Paging and export use those same bounds, so later arrivals become visible on the next search. Results are sorted newest first with a deterministic event-ID tie-breaker. An empty result shows **No records found.**

CSV uses UTF-8 with a BOM and the header `Id,TimestampUtc,Source,Type,Severity,User,Message,Payload`. Export writes every matching record, including records beyond the displayed page. Values are quoted, embedded quotes are doubled and formula-like text receives an apostrophe prefix. Export writes to a temporary file before replacing the selected destination, allowing a failed write to preserve an existing file.
