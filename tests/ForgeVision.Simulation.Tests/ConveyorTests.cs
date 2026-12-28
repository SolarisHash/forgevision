using ForgeVision.Core;
using Xunit;

namespace ForgeVision.Simulation.Tests;

public class ConveyorTests
{
    [Fact]
    public void FullLotSurvivesPauseWithUniqueParts()
    {
        var conveyor = new Conveyor(TimeProvider.System);
        var line = conveyor.Line;
        line.Start();
        for (int i = 0; i < 10; i++)
        {
            if (i == 4)
            {
                line.Pause();
                Assert.Throws<InvalidOperationException>(() => conveyor.Step());
                line.Resume();
            }
            conveyor.Step();
        }

        Assert.Equal(LineState.Completed, line.State);
        Assert.Equal(Enumerable.Range(1, 10), line.Results.Select(x => x.Part.Number));
        Assert.All(line.Results, x => Assert.Equal(line.LotId, x.Part.LotId));
        Assert.Equal(7, line.Count(Decision.Accept));
        Assert.Equal(2, line.Count(Decision.Reject));
        Assert.Equal(1, line.Count(Decision.Review));
        Assert.Throws<InvalidOperationException>(() => conveyor.Step());
    }

    [Fact]
    public void CameraFailureRequiresExplicitResume()
    {
        var conveyor = new Conveyor(TimeProvider.System);
        conveyor.Line.Start();
        Assert.Equal(Decision.Review, conveyor.Step(false).Decision);
        Assert.Equal(LineState.Paused, conveyor.Line.State);
        Assert.Throws<InvalidOperationException>(() => conveyor.Step());
        conveyor.Line.Resume();
        Assert.Equal(2, conveyor.Step().Part.Number);
        conveyor.Line.Stop();
        Assert.Equal(LineState.Stopped, conveyor.Line.State);
    }
}
