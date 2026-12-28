using ForgeVision.Core;
using ForgeVision.Simulation;

namespace ForgeVision.Presentation;

public sealed partial class Dashboard
{
    private readonly List<EquipmentSample> samples = [];
    private VirtualMotor motorModel = new(606, EquipmentScenario.Normal);
    private EquipmentMonitor monitor = new();
    public EquipmentScenario NextScenario { get; private set; }
    public IReadOnlyList<EquipmentSample> Samples => samples.AsReadOnly();
    public bool HasAlarm => samples.LastOrDefault()?.Alarm is > Signal.None;
    public string MaintenanceLabel => HasAlarm ? "Alerte moteur" : "Maintenance";

    public void SelectScenario(EquipmentScenario scenario)
    {
        if (!CanSwitch || !Enum.IsDefined(scenario))
            throw new InvalidOperationException("Set a valid scenario between lots.");
        NextScenario = scenario;
    }

    private void ResetMotor()
    {
        samples.Clear();
        monitor = new();
        motorModel = new(606, NextScenario);
    }

    private void SampleMotor()
    {
        if (Processed == samples.Count)
            return;
        var reading = motorModel.Read(Processed);
        var status = monitor.Observe(reading);
        samples.Add(new(Line.LotId, Processed, clock.GetUtcNow().UtcDateTime, NextScenario,
            reading?.Temperature, reading?.Vibration, reading?.Power, status.Score, status.Health,
            status.Suspect, status.Alarm, status.Incident));
        if (status.Incident)
            Log("Maintenance", Advice(status.Alarm));
    }

    public static string Advice(Signal alarm) => alarm switch
    {
        Signal.Temperature => "Température élevée • vérifier le refroidissement simulé",
        Signal.Vibration => "Vibrations élevées • contrôler le roulement simulé",
        Signal.Power => "Puissance élevée • vérifier la charge simulée",
        Signal.Missing => "Mesure indisponible • contrôler les capteurs simulés",
        _ => "Aucune alerte confirmée"
    };
}
