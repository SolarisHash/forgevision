# Equipment monitoring experiment

Run the deterministic evaluation locally with .NET 10.

```bash
dotnet run --project src/ForgeVision.Console -- --maintenance-report
```

## Measurements

The motor generates a reading per inspected part, including parts sent to review. Pauses and operator decisions add no samples. Each lot starts fresh. The dashboard uses seed 606 and unit severity for repeatable demonstrations, even when OPC UA controls the conveyor. The signals come from the simulation. No motor or physical sensor is attached.

Each cycle draws independent standard normal variables L, T, V and P. The shared load L creates correlated readings. Healthy temperature is 48 + 1.1L + 1.3T °C, vibration is 1.6 + 0.07L + 0.14V mm/s and power is 2.4 + 0.12L + 0.09P kW. With d = severity × max(0, cycle − 3), bearing wear adds (0.65d, 0.24d, 0.04d), cooling loss adds (2.6d, 0, 0) and overload adds (d, 0, 0.23d). Sensor loss removes all readings from cycle five.

## Detector

Fit the mean and population standard deviation per channel using 2,000 normal samples from seeds 0–199. Score each sample by its largest positive standardized deviation, with a floor of zero. Calibrate the threshold using the nearest-rank 98th percentile on 2,000 separate normal samples from seeds 1000–1199. The resulting threshold is 2.444714. The detector receives only the three measurements.

Two consecutive scores above the threshold on the same dominant channel confirm an alert. Missing or nonfinite data, negative vibration and negative power immediately signal missing data. The first alert stays active for the lot. The instantaneous index is round(100 − 10 × max(0, score − 1)), clamped to 0–100. Missing data has no index. The index can recover while the alert remains visible. It has no interpretation as a failure probability or remaining service life.

## Held-out evaluation

Use 200 lots per scenario, up to ten cycles per lot, seeds 10000–10999 in table order. Severity cycles from 0.15 through 1.10 in steps of 0.05. Stop at the first incident. An alert before onset or during normal operation counts as false or early. Delay averages only detected lots, measured in cycles from onset. A silent lot has no alert by cycle ten.

| Scenario | False or early | Detected | Correct channel | Silent | Mean delay |
|---|---:|---:|---:|---:|---:|
| Normal | 0 | 0 | 0 | 200 | — |
| Bearing wear | 0 | 165 | 165 | 35 | 3.182 |
| Cooling loss | 0 | 168 | 168 | 32 | 3.077 |
| Overload | 0 | 167 | 166 | 33 | 3.024 |
| Sensor loss | 0 | 200 | 200 | 0 | 0.000 |

The detector caught 500 of 600 progressive drifts. One overload triggered on a different channel. Weak or short drifts can remain silent, and the one-sided score ignores drops. The normal and fault generators share assumptions. Real equipment would require independent measurements, verified failure histories and validation across operating conditions. No production decision depends on this experiment.
