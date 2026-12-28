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

Each detection carries a lot GUID, sequence number and UTC timestamp. The callback must return that identity. Foreign, duplicate and stale replies cannot overwrite a record. TimeProvider measures elapsed time using monotonic timestamps. At or beyond the two-second simulation deadline, the part needs review and the line pauses. A future asynchronous host must poll CheckTimeout even when no reply arrives. The current simulator responds synchronously.

All records live in memory. Restart recovery, concurrent device access and physical safety functions are outside this version.
