# Virtual PLC contract

The Python process uses asyncua 3.0.1 (LGPL-3.0-or-later) installed separately. ForgeVision.OpcUa uses Workstation.UaClient 3.2.3 (MIT). Both endpoints run on the same machine. The client uses anonymous access and SecurityPolicy None at the fixed loopback endpoint. No certificates, user secrets, external PLCs or safety functions are involved.

## Address space

Endpoint `opc.tcp://127.0.0.1:4840/forgevision/`, namespace 2 (`urn:forgevision:simulation`). Node IDs use string identifiers, for example `ns=2;s=Sensor`.

| Identifier | Type | Meaning |
| --- | --- | --- |
| Line | Object | Parent of the method and read-only variables |
| Exchange | Method | Accept state and token strings, return a Boolean acknowledgement |
| Token | String | Lot GUID, next part number and command revision |
| Motor | Boolean | Virtual belt moving |
| Sensor | Boolean | Part detected and held until the command token changes |
| Route | String | Latest virtual destination keyed by lot and part, empty in scripted mode |
| Progress | Double | Travel from 0 to 1 |

The desktop requests a state, then reads all five variables about every 150 ms. Running advances travel for approximately three seconds. A new token resets travel. Idle, Paused, Stopped and Completed clear the sensor and stop motion. The controller checks response status, types, token and sensor consistency. Only the matching request can advance the dashboard. The local timer cannot produce inspections in OPC UA mode.

## Fault behavior

Opening the channel has a five-second deadline. Each command and read pair shares a 1.5-second limit. A failed exchange disables motion in the dashboard and pauses an active lot. The server independently drops the motor and sensor after two seconds without a running heartbeat. It rejects Running after startup or watchdog expiry until it receives a non-running state. The client requires an acknowledged pause before explicit resume. Camera failures retain their separate interlock.

The simulator supports one controller. Polling, UI scheduling and SQLite writes have variable latency. These timings are demonstration settings, not real-time guarantees. The current virtual PLC controls the conveyor. The C# application owns lot identity, inspection, counters and persistence.

For image batches, the sensor stays latched during inference. A matching sensor read is required to commit the result. The next command adds `/sort:<part>:<bin>` to the token. The server echoes `<lot>/<part>:<bin>` in Route. The client checks that readback on every exchange. Hold waits for a decision, Review indicates isolation, and Accept and Reject select the other bins. Repeating the token sets the same indication. There is no physical actuator. SQLite records the decision, not a guarantee of physical delivery. A restart does not replay pending movements.
