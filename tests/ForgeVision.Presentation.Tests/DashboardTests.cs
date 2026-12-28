using ForgeVision.Core;
using Xunit;

namespace ForgeVision.Presentation.Tests;

public class DashboardTests
{
    private readonly Dashboard screen = new(TimeProvider.System);
    private static readonly TimeSpan Cycle = TimeSpan.FromSeconds(3);

    [Fact]
    public void PausingFreezesTravelAndResumeFinishesSamePart()
    {
        Assert.False(screen.Pause.CanExecute(null));
        screen.Start.Execute(null);
        Assert.True(screen.ShowPart);
        var origin = screen.Position;
        screen.Advance(TimeSpan.FromSeconds(1));
        var position = screen.Position;
        Assert.True(position > origin);
        screen.Pause.Execute(null);
        screen.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(position, screen.Position);
        Assert.Equal(0, screen.Processed);
        screen.Resume.Execute(null);
        screen.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(1, screen.Accepted);
        Assert.Equal(origin, screen.Position);
    }

    [Fact]
    public void CompletedLotCanBeReplaced()
    {
        screen.Start.Execute(null);
        var lot = screen.Lot;
        for (int i = 0; i < 11; i++)
            screen.Advance(Cycle);

        Assert.Equal(LineState.Completed, screen.State);
        Assert.False(screen.ShowPart);
        Assert.Equal((7, 2, 1), (screen.Accepted, screen.Rejected, screen.Review));
        Assert.Equal("70 %", screen.Yield);
        Assert.Equal(10, screen.Events.Count(e => e.Subject.StartsWith("Pièce")));
        screen.Start.Execute(null);
        Assert.NotEqual(lot, screen.Lot);
        Assert.Equal(0, screen.Processed);
        Assert.Single(screen.Events);
    }

    [Fact]
    public void CameraRecoveryNeverRestartsMotion()
    {
        screen.Start.Execute(null);
        screen.Camera.Execute(null);
        Assert.True(screen.CameraFault);
        Assert.False(screen.Resume.CanExecute(null));
        screen.Resume.Execute(null);
        Assert.Equal(LineState.Paused, screen.State);
        Assert.Equal(1, screen.Review);
        screen.Camera.Execute(null);
        screen.Advance(Cycle);
        Assert.Equal(1, screen.Processed);
        Assert.True(screen.Resume.CanExecute(null));
        screen.Resume.Execute(null);
        screen.Advance(Cycle);
        Assert.Equal(2, screen.Processed);
        Assert.Equal(1, screen.Accepted);
    }

    [Fact]
    public void FinalFaultNeedsAcknowledgementAndCannotCreateEleventhPart()
    {
        screen.Start.Execute(null);
        for (int i = 0; i < 9; i++)
            screen.Advance(Cycle);
        screen.Camera.Execute(null);
        Assert.False(screen.ShowPart);
        screen.Camera.Execute(null);
        screen.Resume.Execute(null);
        screen.Advance(Cycle);
        Assert.Equal(LineState.Completed, screen.State);
        Assert.Equal(10, screen.Processed);
        Assert.Equal(2, screen.Review);
    }

    [Fact]
    public void StoppingDuringFaultKeepsStartLockedUntilRepair()
    {
        screen.Start.Execute(null);
        screen.Camera.Execute(null);
        screen.Stop.Execute(null);
        Assert.Equal(LineState.Stopped, screen.State);
        Assert.False(screen.Start.CanExecute(null));
        screen.Camera.Execute(null);
        Assert.True(screen.Start.CanExecute(null));
        Assert.False(screen.Resume.CanExecute(null));
    }

    [Fact]
    public void LongFrameDoesNotReplayMultipleParts()
    {
        screen.Start.Execute(null);
        screen.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(1, screen.Processed);
        screen.Stop.Execute(null);
        screen.Advance(Cycle);
        Assert.Equal(1, screen.Processed);
        Assert.False(screen.ShowPart);
    }
}
