using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using ForgeVision.Core;
using ForgeVision.Simulation;

namespace ForgeVision.Presentation;

public sealed record LogEntry(string Time, string Subject, string Message);

public sealed partial class Dashboard : INotifyPropertyChanged
{
    private readonly TimeProvider clock;
    private Conveyor conveyor;
    private DateTimeOffset startedUtc;
    private CycleTimer? timer;
    public event Action<LotSnapshot>? Checkpoint;
    private ProductionLine Line => conveyor.Line;
    private TimeSpan travel;
    private static readonly TimeSpan Cycle = TimeSpan.FromSeconds(3);
    private readonly Command[] commands;

    public Dashboard(TimeProvider clock)
    {
        this.clock = clock;
        conveyor = new(clock);
        Start = new Command(StartLot, () => CanRun && !CameraFault && (State is LineState.Idle or LineState.Completed or LineState.Stopped));
        Pause = new Command(() => Line.Pause(), () => State == LineState.Running);
        Resume = new Command(() => Line.Resume(), () => CanRun && State == LineState.Paused && !CameraFault && !NeedsReview);
        Stop = new Command(() => Line.Stop(), () => State is LineState.Running or LineState.Paused);
        Camera = new Command(ToggleCamera, () => State == LineState.Running || CameraFault);
        AcceptPart = Disposition(Decision.Accept);
        RejectPart = Disposition(Decision.Reject);
        IsolatePart = Disposition(Decision.Review);
        commands = [Start, Pause, Resume, Stop, Camera, AcceptPart, RejectPart, IsolatePart];
        foreach (var command in commands)
            command.Executed += () => Refresh(true);
    }

    public Command Start { get; }
    public Command Pause { get; }
    public Command Resume { get; }
    public Command Stop { get; }
    public Command Camera { get; }
    public ObservableCollection<LogEntry> Events { get; } = [];
    public event PropertyChangedEventHandler? PropertyChanged;
    public LineState State => Line.State;
    public bool CameraFault { get; private set; }
    public string ResumeLabel => State == LineState.Paused && Processed == Quantity ? "Clôturer le lot" : "Reprendre";
    public string CameraAction => CameraFault ? "Rétablir la caméra" : "Simuler une panne";
    public string CameraStatus => CameraFault ? "Caméra indisponible" : "Caméra disponible";
    public string Status => State switch
    {
        LineState.Idle => "Prête",
        LineState.Running => "En production",
        LineState.Paused when NeedsReview => "Décision requise",
        LineState.Paused when CameraFault => "Alarme caméra",
        LineState.Paused => "En pause",
        LineState.Stopped => "Arrêtée",
        _ => "Lot terminé"
    };

    public string Lot => Line.LotId.ToString("N")[..8].ToUpperInvariant();
    public int Processed => Line.Results.Count;
    public int Quantity => Line.Quantity;
    public int Accepted => Line.Count(Decision.Accept);
    public int Rejected => Line.Count(Decision.Reject);
    public int Review => Line.Count(Decision.Review);
    public string Yield => Processed == 0 ? "—" : $"{100.0 * Accepted / Processed:0.#} %";
    public string PartNumber => $"{Math.Min(Processed + (NeedsReview ? 0 : 1), Quantity):00}";
    public bool ShowPart => NeedsReview || ((State is LineState.Running or LineState.Paused) && Processed < Quantity);
    public double Position => NeedsReview ? 536 : 35 + 501 * (travel / Cycle);
    public string LastResult { get; private set; } = "En attente de la première pièce";

    private void StartLot()
    {
        if (State != LineState.Idle)
            conveyor = new(clock, batch?.Count ?? 10);
        ResetPreview();
        ResetMotor();
        travel = TimeSpan.Zero;
        CameraFault = false;
        Events.Clear();
        LastResult = "En attente de la première pièce";
        startedUtc = clock.GetUtcNow();
        timer = new CycleTimer(clock, Cycle);
        Line.Start();
    }

    private void ToggleCamera()
    {
        CameraFault = !CameraFault;
        if (CameraFault && UsesImages)
        {
            if (Line.Pending == null)
            {
                Line.Detect();
                Preview = null;
            }
            Line.FailInspection("Simulated camera unavailable");
            if (work == null)
                Present(Line.Results[^1]);
            travel = TimeSpan.Zero;
        }
        else if (CameraFault)
            Inspect();
        else
            Log("Caméra", "Caméra rétablie");
    }

    // Called on the same UI context as commands. Never replay a backlog of parts.
    public void Advance(TimeSpan elapsed)
    {
        if (work != null)
        {
            PollInspection(!Remote);
            return;
        }
        if (Remote || State != LineState.Running || elapsed <= TimeSpan.Zero)
            return;

        travel += elapsed;
        if (travel < Cycle)
        {
            PropertyChanged?.Invoke(this, new(nameof(Position)));
            return;
        }

        if (UsesImages)
            StartInspection();
        else
        {
            Inspect();
            Refresh(false);
        }
    }

    private void Inspect()
    {
        travel = TimeSpan.Zero;
        var result = conveyor.Step(!CameraFault);
        var reason = result.Reason switch
        {
            "Scripted pass" => "Conforme",
            "Scripted scratch" => "Rejet • rayure",
            "Scripted dent" => "Rejet • bosse",
            "Scripted ambiguous mark" => "À vérifier • marque ambiguë",
            "Simulated camera unavailable" => "À vérifier • panne caméra",
            _ => $"À vérifier • {result.Reason}"
        };
        LastResult = $"N° {result.Part.Number:00}   {reason}";
        Log($"Pièce {result.Part.Number:00}", reason);
    }

    private void Log(string subject, string message) =>
        Events.Insert(0, new(clock.GetLocalNow().ToString("HH:mm:ss"), subject, message));

    private void Refresh(bool commandExecuted)
    {
        if (work != null && Line.Pending == null)
            EndInspection();
        if (State == LineState.Stopped && route?.EndsWith(":Hold") == true)
            Present(Line.Results[^1]);
        revision++;
        var timing = timer?.Capture(State);
        SampleMotor();
        Checkpoint?.Invoke(new(Line.LotId, Quantity, startedUtc, State, Source, Line.Results.ToArray(), timing, samples.ToArray()));
        if (commandExecuted || State != LineState.Running)
            Log("Ligne", Status);
        PropertyChanged?.Invoke(this, new(null));
        foreach (var command in commands)
            command.Notify();
    }
}

public sealed class Command(Action action, Func<bool> enabled) : ICommand
{
    public event EventHandler? CanExecuteChanged;
    internal event Action? Executed;
    public bool CanExecute(object? parameter) => enabled();
    public void Execute(object? parameter)
    {
        if (!enabled())
            return;
        action();
        Executed?.Invoke();
    }
    internal void Notify() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
