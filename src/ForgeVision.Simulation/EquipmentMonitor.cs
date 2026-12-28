using ForgeVision.Core;

namespace ForgeVision.Simulation;

public readonly record struct Signals(double Temperature, double Vibration, double Power);

public sealed class VirtualMotor(int seed, EquipmentScenario scenario, double severity = 1)
{
    private readonly Random random = new(seed);

    private double Noise() => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) *
        Math.Cos(2 * Math.PI * random.NextDouble());

    public Signals? Read(int cycle)
    {
        if (scenario == EquipmentScenario.SensorLoss && cycle >= 5)
            return null;
        var load = Noise();
        var heat = 48 + 1.1 * load + 1.3 * Noise();
        var vibration = 1.6 + .07 * load + .14 * Noise();
        var power = 2.4 + .12 * load + .09 * Noise();
        double drift = severity * Math.Max(0, cycle - 3);
        return scenario switch
        {
            EquipmentScenario.BearingWear => new(heat + .65 * drift, vibration + .24 * drift, power + .04 * drift),
            EquipmentScenario.CoolingLoss => new(heat + 2.6 * drift, vibration, power),
            EquipmentScenario.Overload => new(heat + drift, vibration, power + .23 * drift),
            _ => new(heat, vibration, power)
        };
    }
}

// Fits only normal data. The detector never receives the generator's fault label.
public sealed class EquipmentMonitor
{
    private sealed record Reference(double Mean, double Sigma)
    {
        public double Z(double value) => (value - Mean) / Sigma;

        public static Reference Fit(IEnumerable<double> values)
        {
            var data = values.ToArray();
            var mean = data.Average();
            return new(mean, Math.Sqrt(data.Average(x => (x - mean) * (x - mean))));
        }
    }

    private static readonly Reference Heat;
    private static readonly Reference Motion;
    private static readonly Reference Load;
    public static double Threshold { get; }
    private Signal previous;
    private Signal latched;

    static EquipmentMonitor()
    {
        var training = Healthy(0).ToArray();
        Heat = Reference.Fit(training.Select(x => x.Temperature));
        Motion = Reference.Fit(training.Select(x => x.Vibration));
        Load = Reference.Fit(training.Select(x => x.Power));
        var scores = Healthy(1000).Select(x => Peak(x).Score).Order().ToArray();
        Threshold = scores[(int)Math.Ceiling(.98 * scores.Length) - 1];
    }

    private static IEnumerable<Signals> Healthy(int firstSeed)
    {
        for (int seed = firstSeed; seed < firstSeed + 200; seed++)
        {
            var motor = new VirtualMotor(seed, EquipmentScenario.Normal);
            for (int i = 1; i <= 10; i++)
                yield return motor.Read(i)!.Value;
        }
    }

    private static (Signal Channel, double Score) Peak(Signals s)
    {
        var heat = Heat.Z(s.Temperature);
        var motion = Motion.Z(s.Vibration);
        var power = Load.Z(s.Power);
        if (heat >= motion && heat >= power) return (Signal.Temperature, heat);
        return motion >= power ? (Signal.Vibration, motion) : (Signal.Power, power);
    }

    public (Signal Suspect, Signal Alarm, bool Incident, double? Score, int? Health) Observe(Signals? input)
    {
        Signal suspect;
        double? score = null;
        int? health = null;
        if (input is not Signals s || !double.IsFinite(s.Temperature) || !double.IsFinite(s.Vibration) ||
            !double.IsFinite(s.Power) || s.Power < 0 || s.Vibration < 0)
            suspect = Signal.Missing;
        else
        {
            var peak = Peak(s);
            score = Math.Max(0, peak.Score);
            health = (int)Math.Clamp(Math.Round(100 - 10 * Math.Max(0, score.Value - 1)), 0, 100);
            suspect = score > Threshold ? peak.Channel : Signal.None;
        }
        bool incident = latched == Signal.None && suspect != Signal.None &&
            (suspect == Signal.Missing || suspect == previous);
        if (incident)
            latched = suspect;
        previous = suspect;
        return (suspect, latched, incident, score, health);
    }
}
