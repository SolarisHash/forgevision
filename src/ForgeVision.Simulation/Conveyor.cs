using ForgeVision.Core;

namespace ForgeVision.Simulation;

public sealed class Conveyor(TimeProvider clock, int quantity = 10)
{
    public ProductionLine Line { get; } = new(quantity, clock, TimeSpan.FromSeconds(2));

    // One step moves one part past a virtual sensor and applies a scripted response.
    public Inspection Step(bool cameraAvailable = true)
    {
        var part = Line.Detect();
        if (!cameraAvailable)
        {
            Line.FailInspection("Simulated camera unavailable");
        }
        else
        {
            var (decision, reason) = part.Number switch
            {
                3 => (Decision.Reject, "Scripted scratch"),
                6 => (Decision.Review, "Scripted ambiguous mark"),
                9 => (Decision.Reject, "Scripted dent"),
                _ => (Decision.Accept, "Scripted pass")
            };
            Line.TryReport(part, decision, reason);
        }

        return Line.Results[^1];
    }
}
