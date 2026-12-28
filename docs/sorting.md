# Simulated ONNX sorting • 0.7.0

## Control policy

The dashboard binds a sorted list of 1–10 trusted image paths and a single local model to a lot. Inputs are loaded at sensor time. Keep files unchanged during the run. The same part identity accompanies acquisition and inference. Only one part can be pending. The UI thread processes completions, ignoring stale jobs. When using OPC UA the local timer monitors deadlines but cannot release a part. See [PLC contract](opc-ua.md).

| Outcome | Destination | Line behavior |
| --- | --- | --- |
| Valid score below 0.95 | Accept | Continue |
| Valid score above 1.05 | Reject | Continue |
| Score between 0.95 and 1.05 inclusive | Hold | Require one operator choice and explicit resume |
| Missing file, invalid frame, model error, invalid score or identity mismatch | Review | Pause and isolate |
| Two-second deadline or interrupted inspection | Review | Pause or stop and ignore late results |

The deadline includes file loading, inference and the wait for a fresh remote sensor confirmation. Cancellation discards results even if native inference finishes later. If communication fails before detection, the same part restarts travel after manual recovery. A stopped or interrupted held part remains in review. Camera restoration and network reconnection do not start motion.

The dashboard shows the latest preview in memory. An invalid frame clears it. SQLite and CSV retain the lot source and the reason field with available evidence, including filename, normalized score, limits and manual choice. An operator choice updates the held part once without increasing the processed count. The elapsed inspection time excludes the human wait. There is no operator authentication or safety certification. A crash can lose the current uncommitted inspection. Recovery archives the last saved lot as interrupted.

## Retrospective check

The experimental review interval is a demonstration setting, chosen after the [0.6.0 evaluation](model.md). Applying it to those same 115 recorded scores gives 93 automatic rejects among 93 defective photos, 14 automatic accepts among 22 normal photos and 8 normal photos held for review (8/115 overall). This is a retrospective projection, not independent validation or the outcome of 115 physical sorts. The threshold is specific to the supplied model. Validate separately before use on another population.

## Repeat the live integration test

Use the [model setup](model.md), the separately obtained MVTec AD metal_nut folder and the simulator environment from the README. From Windows Git Bash with port 4840 free:

```bash
export FORGEVISION_PYTHON="$(cygpath -w "$PWD/.venv/Scripts/python.exe")"
export FORGEVISION_MODEL="$(cygpath -w "$PWD/data/metal-nut-v1.onnx")"
export FORGEVISION_NUTS="$(cygpath -w "$PWD/data/metal_nut")"
dotnet test ForgeVision.slnx -c Release
```

The live test uses test/bent/000.png, test/good/001.png and test/good/006.png in that order. With the supplied model, the first is rejected, the second is accepted and the third requires review. The test deliberately selects Reject for the third to exercise the override and checks SQLite after reopening and the CSV evidence. This artificial choice does not count as a model prediction. For a manual demonstration, copy these three files into a separate folder and choose them together. No dataset images or model weights are in the repository.
