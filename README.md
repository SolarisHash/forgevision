# ForgeVision

ForgeVision is an industrial automation and machine vision project for a virtual production line. Version 0.2.0 runs a ten-part batch in a Windows WPF dashboard or a cross-platform console. Each part receives a number, a scripted decision and a reason. The demo uses no images, trained model, physical equipment or persistent storage.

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

The first restore downloads test dependencies and any missing Windows targeting packs from NuGet. The console runs locally without a service or API key. After building, use `dotnet run --no-build --project src/ForgeVision.Console` for offline playback.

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
5. Check **Arrêter**, keyboard navigation, the scrollable journal and resizing at different Windows display scales. Closing the window discards the in-memory lot.

Linux can cross-compile the desktop project and run the view model tests. Rendering and interaction require Windows.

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
