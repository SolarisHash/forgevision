using ForgeVision.Core;

namespace ForgeVision.Simulation;

public static class MaintenanceEvaluation
{
    public sealed record Summary(EquipmentScenario Scenario, int Trials, int Early, int Triggered,
        int CorrectChannel, int Silent, double? MeanDelay);

    public static IEnumerable<Summary> Run()
    {
        const int trials = 200;
        foreach (var scenario in Enum.GetValues<EquipmentScenario>())
        {
            int early = 0, correct = 0;
            var delays = new List<int>();
            var onset = scenario == EquipmentScenario.SensorLoss ? 5 : 4;
            for (int i = 0; i < trials; i++)
            {
                var detector = new EquipmentMonitor();
                var seed = 10000 + (int)scenario * trials + i;
                var motor = new VirtualMotor(seed, scenario, .15 + i % 20 * .05);
                for (int n = 1; n <= 10; n++)
                {
                    var result = detector.Observe(motor.Read(n));
                    if (!result.Incident) continue;
                    if (scenario == EquipmentScenario.Normal || n < onset)
                        early++;
                    else
                    {
                        delays.Add(n - onset);
                        var expected = scenario switch
                        {
                            EquipmentScenario.BearingWear => Signal.Vibration,
                            EquipmentScenario.CoolingLoss => Signal.Temperature,
                            EquipmentScenario.Overload => Signal.Power,
                            _ => Signal.Missing
                        };
                        if (result.Alarm == expected) correct++;
                    }
                    break;
                }
            }
            yield return new(scenario, trials, early, delays.Count, correct,
                trials - early - delays.Count, delays.Count == 0 ? null : delays.Average());
        }
    }
}
