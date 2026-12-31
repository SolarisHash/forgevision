# ForgeVision

ForgeVision is an industrial automation and machine vision project for a virtual production line. Version 1.0.0-rc.1 combines simulated motor monitoring, inspection and production analytics in a Windows demonstration with separate history. It supports ONNX image batches in the Windows dashboard and a ten-part scripted demonstration in both the dashboard and console. Each part receives a number, a decision and a reason. The offline inspection window compares OpenCV with an optional ONNX anomaly detector. No physical equipment is required. The Windows dashboard saves inspection history locally. The console stays stateless.

## Run locally

Install the .NET 10 SDK and Git. From Git Bash on Windows, clone once:

```bash
git clone https://github.com/SolarisHash/forgevision.git
cd forgevision
```

From the repository root:

```bash
dotnet restore ForgeVision.slnx
dotnet build ForgeVision.slnx
dotnet test ForgeVision.slnx
dotnet run --project src/ForgeVision.Console
```

The first restore downloads ONNX Runtime, OpenCvSharp and its native runtime, EF Core, SQLite, the OPC UA client, test dependencies and any missing Windows targeting packs from NuGet. The console runs locally without a service or API key. After building, use `dotnet run --no-build --project src/ForgeVision.Console` for offline playback.

## Windows x64 release candidate

For a quick presentation from the source tree, run `dotnet run --project src/ForgeVision.Desktop -- --demo` on Windows. The demo starts with simulated bearing wear and stores its lots separately from normal use.

To produce a standalone folder in Git Bash, use the .NET 10 SDK from the repository root. The first build downloads the Windows runtime packs from NuGet.

```bash
bash tools/publish-windows.sh
```

Open **Demo.cmd** in the new folder printed by the script. Keep the adjacent DLLs and resources with the executable. Every invocation creates a new folder under ignored `artifacts/`. The script checks required files and generates a SHA-256 manifest. It performs no deployment or upload.

Follow the [three-minute presentation and Windows checks](docs/demo.md). The release candidate still needs a visible Windows walkthrough. Check the packaged self-test, keyboard navigation, pause and recovery, export, restart, and scaling at 100% and 150%. Record the Windows version, display scale and observed results before declaring 1.0 stable. This is a local development build. Review applicable licenses and notices before redistributing binaries, including native dependencies. Dataset images and learned weights are excluded.

## Windows dashboard

Run on Windows with the .NET 10 SDK from the repository root:

```bash
dotnet run --project src/ForgeVision.Desktop
```

The interface is in French. The following walkthrough doubles as a Windows smoke test.

1. Select **Démarrer un lot**. Watch one numbered part travel to the camera every three seconds. Confirm the simulation badge stays visible.
2. Select **Pause** mid-travel. Confirm the position and counts remain fixed, then select **Reprendre**. The normal lot ends with 7 accepted, 2 rejected, 1 for review and 70% conformity (accepted / all processed).
3. Start another lot. The new lot replaces the previous journal and counters. Select **Simuler une panne**. The current part immediately goes to review and the line pauses.
4. Select **Rétablir la caméra**. Motion must stay paused until **Reprendre**. On the final part, select **Clôturer le lot** instead. Stopping during a fault also requires restoring the camera before a new lot.
5. Check **Arrêter**, keyboard navigation, the scrollable journal and resizing at different Windows display scales. Close the window during a lot and verify the interrupted lot on reopening.

Linux can cross-compile the desktop project and run the view model tests. Rendering and interaction require Windows.

## Equipment monitoring

Open **Maintenance** between lots. Select **Usure du roulement**, leave the window open and start a scripted lot. Look for an initial vibration deviation followed by one confirmed alert. Check the original sorting totals and reopen the dashboard to verify the incident remains in history. Try **Perte de capteur** for a missing reading at part five. Select **Normal** for a fresh healthy lot. The profile remains selected until changed or the application closes.

Use `dotnet run --project src/ForgeVision.Console -- --maintenance-report` to reproduce the [simulation results and limitations](docs/maintenance.md). Alerts are advisory and all measurements are synthetic.

## Production analytics

While the line is idle, paused or finished, select **Statistiques** beside the journal. This view reads a snapshot of local SQLite history. No server, ONNX model, Python or new package is required for analytics.

1. Complete a scripted lot. Run another one with a ten-second pause, then resume and finish it. Both lots should show 70% quality. The paused lot should show less availability.
2. Select a source and the latest 10, latest 30 or all lots. The upper cards show simulated OEE (TRS), availability, performance, quality and throughput for timed, closed lots.
3. Hover over the chart to identify individual lots. Compare the table, reject and review reasons, and the number of eligible lots. The table includes legacy and interrupted lots. A dash means unavailable.
4. Close and reopen the dashboard to confirm that the measurements persist. Older databases are extended automatically. No historical run times are guessed.

The simulation uses a three-second ideal cycle and counts all in-lot pauses as downtime. It does not measure a factory shift. See [production metrics](docs/metrics.md) for formulas, coverage and limitations.

## Sort a local image batch

1. While idle, stopped or finished, choose **Lot IA…** and select a trusted [metal-nut-v1.onnx](docs/model.md). The model and dataset are supplied separately for non-commercial research. Select 1–10 distinct local 700 × 700 PNG or JPEG photos of centered metal nuts. Paths are sorted alphabetically, ignoring case. Use numbered filenames to control the order. The selected files must stay available until the lot finishes.
2. Keep local simulation or connect the [optional OPC UA simulator](#optional-opc-ua-simulator). Restart the Python simulator if upgrading from an earlier protocol. Confirm the ONNX badge and image count, then select **Démarrer un lot**.
3. At each sensor event the application reads the corresponding file, runs the model on CPU, and displays the annotated preview, score and simulated destination. Click the preview to enlarge it. The detector marks the strongest patch only above its offline threshold of 1.
4. Scores below 0.95 go to **Conforme**, scores above 1.05 to **Rejet**. The inclusive middle band pauses for **Valider**, **Rejeter** or **Isoler**. After that choice select **Reprendre** or **Clôturer le lot**. If the image or model is unavailable the part is isolated without a validation option. Resume advances to the next part.
5. Check **Historique et CSV** for the source, filename and decision evidence. Only metadata is saved. Click **Scénario** after stopping or completing the lot to return to the scripted demo.

The thresholds are experimental. The projection on the existing benchmark, interruption behavior and reproduction steps are in [batch sorting](docs/sorting.md). No paid service or physical controller is needed.

## Offline vision inspection

On Windows x64, select **Vision et IA** while the line is idle or paused. Try **Sans marque** and **Avec marque**. Both fixtures are generated locally. A red box should appear on the second example. Choose **Ouvrir une image…** to compare a local PNG or JPEG with the annotated preview. Use a centered, front-facing metal nut on a dark background, a square image of at least 350 pixels per side and a file no larger than 16 MB. Only open trusted files.

The analysis is independent of the scripted conveyor. No image or result is appended to SQLite or sent to the PLC. A negative result means no threshold fired. This baseline missed 71 of 93 defective photos in the test set. **Do not use it to release parts.** See [vision measurements and reproduction](docs/vision.md).

### Compare with ONNX

Select **Charger ONNX…** and choose a trusted local `metal-nut-v1.onnx`. Use a 700 × 700 RGB photo of a centered metal nut. The third panel marks the most unusual patch when the normalized score exceeds 1. This score is not a probability. **OpenCV seul** unloads the model. The geometric examples check the UI only and may both trigger the photo-trained model.

No Python installation is needed for desktop inference. Weights and images are excluded from Git. For the training recipe, input contract, and comparison on 115 photos see [the model card](docs/model.md). The trial detected all 93 defective photos with two false rejects. This is a non-commercial experiment and does not authorize parts for production.

## Optional OPC UA simulator

The dashboard defaults to local playback. To run the separate virtual PLC, use Python 3.12 and two Git Bash terminals in the repository root. The first installation needs internet access.

Terminal 1 (run the first two commands only for setup):

```bash
py -3.12 -m venv .venv
.venv/Scripts/python.exe -m pip install -r simulator/requirements.txt
.venv/Scripts/python.exe simulator/plc.py
```

Wait for `READY opc.tcp://127.0.0.1:4840/forgevision/`. In terminal 2:

```bash
dotnet run --project src/ForgeVision.Desktop
```

1. Before starting a lot, check **OPC UA** next to the journal. Select **Connecter**, then **Démarrer un lot** once the link is ready.
2. Watch the motor status and numbered part. The PLC drives the virtual sensor. The default scenario uses `OPC-UA/Scripted`. Image batches use `OPC-UA/ONNX-metal-nut-v1`.
3. During production, press Ctrl+C in terminal 1. Check for the red link alarm and paused line. No further timed local inspections should occur.
4. Restart the last Python command, then select **Connecter**. The line remains paused. Restore the camera first if necessary, then select **Reprendre**. Travel restarts for a part that has not reached the sensor. An interrupted inspection is isolated. Completed inspections are retained.
5. Stop or complete the lot before switching modes. Keep the port local. The simulator is anonymous and unencrypted, for a single client on a trusted development machine only. Never connect physical equipment.

To include the live test, stop the simulator first so port 4840 is free. The test starts and stops its own Python processes. The scripted integration test needs this variable. Model and image batch tests need additional inputs listed in the batch guide.

```bash
FORGEVISION_PYTHON="$(cygpath -w "$PWD/.venv/Scripts/python.exe")" dotnet test ForgeVision.slnx
```

See the [PLC contract](docs/opc-ua.md) for node IDs, timing and recovery.

## Inspection history and CSV

The Windows app creates `%LOCALAPPDATA%\ForgeVision\history.db` on first launch. Only one desktop session can open this database. No server or credentials are required.

1. Complete a lot, then select **Historique et CSV**. Pause first if a lot is running.
2. Select a lot by UTC start time and ID. Check the decision, reason and duration for each part. Times are UTC in history and local in the live journal.
3. Choose **Exporter en CSV**. Import the file as UTF-8 with a comma separator and a decimal point. The CSV keeps English state and decision codes. A lot without inspections produces a metadata row with blank part fields.
4. Close and reopen the dashboard. Finished and stopped lots retain their state. Running and paused lots become **Interrompu**. Only committed inspections survive a crash. Start a new lot explicitly to continue production.

The live event journal resets between lots. The database stores lot state and inspection results, not every button press. If saving fails, the simulation waits for a retry or explicit exit. To back up the database, close the app first and copy the entire ForgeVision data folder.

## Console scenarios

The console plays each script immediately. It pauses after part 4 and resumes automatically in the default script. Parts 3 and 9 are rejected and part 6 needs review. The final line should read:

```text
Completed | Processed 10/10 | Accepted 7 | Rejected 2 | Review 1
```

Try an early stop or a simulated camera failure:

```bash
dotnet run --project src/ForgeVision.Console -- --stop
dotnet run --project src/ForgeVision.Console -- --fault
```

| Mode | End state | Accepted | Rejected | Review | Exit code |
| --- | --- | ---: | ---: | ---: | ---: |
| Default | Completed | 7 | 2 | 1 | 0 |
| Stop after four parts | Stopped | 3 | 1 | 0 | 0 |
| Camera unavailable on part 4 | Paused | 2 | 1 | 1 | 1 |

A fault ends the console demo with a nonzero exit code so scripts can detect it. Each invocation starts a new lot. The counts validate software behavior only.

See the [architecture](docs/architecture.md) and [roadmap](docs/roadmap.md).
