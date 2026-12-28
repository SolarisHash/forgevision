# Production cycle

The console selects a scenario. Simulation advances a virtual conveyor one sensor event at a time. Core owns the lot, state transitions and inspection records. Core has no dependencies on the console, UI, database or inspection technology.

| From | Event | To |
| --- | --- | --- |
| Idle | Start | Running |
| Running | Pause, timeout or inspection failure | Paused |
| Paused | Explicit resume | Running, or Completed if all parts are recorded |
| Running or Paused | Stop | Stopped |
| Running | Final valid report | Completed |

Create a new line for each lot. A single event loop must serialize commands, sensor events and replies. Invalid commands throw before changing the lot. Only one part can await inspection. A pending part interrupted by pause or stop receives a review record. A valid review decision alone does not pause the line.

Each detection carries a lot GUID, sequence number and UTC timestamp. The callback must return that identity. Foreign, duplicate and stale replies cannot overwrite a record. TimeProvider measures elapsed time using monotonic timestamps. At or beyond the two-second simulation deadline, the part needs review and the line pauses. A future asynchronous host must poll CheckTimeout even when no reply arrives. Scripted decisions are synchronous. For image batches the dashboard polls deadlines every frame and commits a result only when its part still matches.

The core keeps the active lot in memory. Desktop persistence archives committed results. Concurrent device access and physical safety functions are outside this version.

## Desktop supervision

ForgeVision.Desktop hosts a French WPF view. ForgeVision.Presentation contains the dashboard view model, ICommand implementations and in-memory event journal. It references Simulation and runs in ordinary .NET tests without WPF.

A PeriodicTimer asynchronously yields frames to the WPF dispatcher. Commands and frame updates share that context. Each frame advances only the visual position until a three-second crossing completes. A delayed frame triggers at most one inspection. Closing the window disposes the timer. Pause freezes travel before sensor detection. Camera fault injection forces an immediate failed inspection on the current part, then locks motion until repair and acknowledgement. These controls are for simulation only.

The dashboard calculates conformity as accepted divided by all processed parts, including manual reviews. The journal is newest first, uses local time and resets on the next lot. The line retains UTC detection timestamps.

## Desktop persistence

Dashboard emits a LotSnapshot on commands and inspections, never on animation-only frames. MainWindow gates input and movement while a worker saves the snapshot. A close request waits for the current write. The SQLite implementation uses a fresh EF Core context and a single SaveChanges transaction per checkpoint. Part identity is the composite key (LotId, Number). Replaying the same checkpoint is safe. Only the last held review of a paused lot can be resolved once. This transition keeps the original evidence and appends the operator choice. All other changes to stored inspections are rejected.

An exclusive sidecar file handle prevents a second desktop session from marking the first session's lots interrupted. On opening the store, Running and Paused become Interrupted. The application never reconstructs motion or invents a decision for an uncommitted part. The desktop starts idle. The console never opens the database.

History loads all lots and readings on demand for the small demo. Add paging before high-volume use. The initial schema uses EnsureCreated. Version 0.8 adds the optional LotTimings table with an idempotent CREATE TABLE IF NOT EXISTS for older stores. Timing and inspection changes commit in the same SaveChanges call. See [production metrics](metrics.md) for clock boundaries and aggregation. Durations are stored in ticks and exported in milliseconds. Each export writes a temporary file beside the destination before replacing it.

## Equipment samples

Version 0.9 adds EquipmentSamples with an idempotent table creation for existing databases. The composite key joins a lot ID and a one-based part number. Legacy lots keep their original history without invented samples. The dashboard includes an immutable copy of the motor readings in each checkpoint. The store verifies that previous samples remain unchanged and commits additions alongside inspection and timing changes. The maintenance window reads confirmed incidents on opening and follows dashboard updates while open. The detector has no control path to the PLC or sorter. See [equipment monitoring](maintenance.md).
