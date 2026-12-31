# ForgeVision 1.0.0-rc.1 • Windows x64 demo

## Start

Keep the entire published folder together. Open **Demo.cmd** on Windows x64. The title must say **Démonstration • Historique séparé**. The first lot simulates bearing wear. Demo history persists in `%LOCALAPPDATA%\ForgeVision\Demo\history.db`. Opening **ForgeVision.Desktop.exe** directly starts normal mode with its separate database in `%LOCALAPPDATA%\ForgeVision\history.db`. Close the application before copying either data folder.

The folder includes .NET. The scripted demo needs no model, Python, account, network or machine. OpenCV and ONNX may require the x64 Microsoft Visual C++ runtime. The build is unsigned. Use a trusted local build. Never bypass Windows security controls.

## Three-minute walkthrough

1. **Production** — Open **Maintenance**, move the window beside the dashboard and check **Usure du roulement**. Leave OPC UA unchecked. Select **Démarrer un lot**. Pause after four parts, wait five seconds and resume. The conveyor should hold its position during the pause.
2. **Monitoring** — Watch vibration increase. The first deviation needs confirmation. A second consecutive deviation on the same channel triggers **Alerte moteur**. Point out that the alert advises the operator and does not change any inspection decision.
3. **Traceability** — After ten parts expect 7 accepted, 2 rejected and 1 for review. In **Statistiques**, distinguish the lot's 70% quality from the aggregate across lots. In **Historique et CSV**, match the lot ID and export ten rows plus one header. Reopen Demo.cmd and confirm that the history and incident remain.
4. **Machine vision** — Open **Vision et IA**. Compare **Sans marque** and **Avec marque**. The second sample should highlight the colored mark. These generated examples exercise OpenCV. The production decisions above were scripted. Learned inspection requires a separate compatible ONNX model and images.
5. **Fault handling** — Select **Normal** for the next lot. Start it, then use **Simuler une panne**. Confirm that the affected part goes to review. Restoring the camera must leave production paused until an explicit resume. Stop the lot when finished.

## Local checks

In Git Bash inside the published folder, run the following before presenting.

```bash
sha256sum -c --quiet SHA256SUMS
./ForgeVision.Desktop.exe --self-test && echo "Self-test passed"
```

The manifest checks for changed or missing packaged files. It does not authenticate the publisher. The self-test creates a disposable database, runs a timed scenario with a virtual clock, reopens SQLite, checks one vibration incident, exports CSV, tests the OpenCV fixtures and lays out five hidden WPF windows. Exit code 0 means success, 1 indicates a failed check and 2 means invalid arguments. An error dialog needs dismissal. The test does not verify visible layout, interactive controls, live OPC UA or optional ONNX inputs.

## Scope

All equipment and PLC signals are simulated. The health index cannot predict service life. Sorting, efficiency and alarm figures describe this simulation. Use only a local test endpoint. No physical machinery or safety function is supported.
