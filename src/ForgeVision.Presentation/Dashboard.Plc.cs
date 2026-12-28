using ForgeVision.Core;

namespace ForgeVision.Presentation;

public sealed partial class Dashboard
{
    private long revision;
    private bool connected;
    private bool motor;
    private long acknowledged = -1;
    private bool CanRun => !Remote || connected && acknowledged == revision;
    public bool Remote { get; private set; }
    public bool Ready => !Remote || connected;
    public bool CanSwitch => !CameraFault && State is not (LineState.Running or LineState.Paused) &&
        (!Remote || !connected || route == null || acknowledged == revision);
    public string Link => !Remote ? "Simulation locale" : !connected ? "ALARME • OPC UA hors ligne"
        : motor ? "OPC UA • Moteur actif" : "OPC UA • Moteur arrêté";
    public PlcRequest Request => new(State, $"{Line.LotId:N}/{Processed + 1}/{revision}" + (route == null ? "" : $"/sort:{route}"));

    public void SelectRemote(bool remote)
    {
        if (!CanSwitch || Remote == remote)
            return;
        Remote = remote;
        connected = false;
        revision++;
        NotifyLink();
    }

    public void LostConnection()
    {
        if (!Remote)
            return;
        connected = false;
        motor = false;
        revision++;
        Log("OPC UA", "Communication perdue • reconnexion requise");
        if (State == LineState.Running)
            Pause.Execute(null);
        NotifyLink();
    }

    public void Receive(PlcSample sample)
    {
        if (!Remote || sample.Request != Request)
            return;
        if (!connected)
            Log("OPC UA", "Connexion établie");
        connected = true;
        acknowledged = revision;
        motor = sample.Motor;
        if (State == LineState.Running)
        {
            travel = Cycle * sample.Progress;
            if (sample.Sensor)
            {
                if (work != null)
                    PollInspection(true);
                else if (UsesImages)
                    StartInspection();
                else
                {
                    Inspect();
                    Refresh(false);
                }
                return;
            }
        }
        NotifyLink();
    }

    private void NotifyLink()
    {
        PropertyChanged?.Invoke(this, new(null));
        foreach (var command in commands)
            command.Notify();
    }
}
