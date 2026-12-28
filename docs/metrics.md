# Production metrics • 0.8.0

## What the simulation measures

The dashboard uses a monotonic clock for durations and UTC for lot ordering. Each interval belongs to the line state at its beginning. Starting a new lot resets the timer. A transition into Paused increments the pause count once. Camera restoration or a manual disposition while already paused does not add another pause. A stop or completion freezes the counters. Inter-lot time, scheduled maintenance and shift calendars are outside the observation window.

Running includes simulated travel, image processing, operator interface and communication delays while the line is running. Paused includes operator pauses, image review, camera faults and communication loss until explicit resume or stop. Delays awaiting SQLite while running also count. No attribution of downtime to separate causes is inferred from inspection reasons.

LotTimings stores cumulative running and paused ticks, pause count and nominal cycle ticks alongside a lot's last checkpoint. The reference is three seconds per part, the local conveyor's nominal travel time. Older lots have no timing row. A crash archives an unfinished lot as Interrupted. Neither downtime after a crash nor time elapsed before the first recorded checkpoint is extrapolated.

## Coverage and formulas

Apply the source filter before the lot limit. The top cards include only completed or explicitly stopped lots with valid positive elapsed time. The coverage note gives the number included. For this subset sum running seconds R, pause seconds P, processed count N, accepted count G and ideal processing seconds I (sum of each lot's processed count times its ideal cycle).

| Indicator | Calculation |
| --- | --- |
| Availability | R / (R + P) |
| Performance | I / R |
| Quality | G / N |
| Simulated OEE (TRS) | Availability × Performance × Quality |
| Throughput during operation | 3,600 × N / R, in parts per running hour |

Ratios are computed from totals rather than averages of lot percentages. Every recorded inspection contributes once. Reviews, including isolated pieces, are not accepted. The last saved manual disposition determines final quality. Zero denominators produce a dash. If any included lot has ideal time greater than its recorded running time, raw performance remains visible and the aggregate OEE is withheld. For example, forcing an early camera fault can produce an inspection before a whole nominal cycle elapses.

### Worked example

Two lots together contain 10 processed parts, 8 accepted, 40 seconds in operation and 10 seconds paused. Availability is 80%, performance is 75%, quality is 80%, OEE is 48% and throughput is 900 parts per running hour. These are deterministic test inputs.

## Reading the lower panels

The table, decision counts and reason chart use the entire selection, including older and interrupted lots. The trend displays up to the latest 30 selected lots from oldest to newest, evenly spaced by lot. Quality uses each lot's recorded decisions. Missing OEE points leave gaps. Hover for UTC start time and lot ID.

Reason bars show shares of all recorded rejects and reviews. Scripted dents and scratches, model alerts, human decisions and technical failures remain separate. The ONNX detector cannot identify a specific physical defect type. The view is a snapshot loaded when opened, not live telemetry. The ten-column inspection CSV remains unchanged.
