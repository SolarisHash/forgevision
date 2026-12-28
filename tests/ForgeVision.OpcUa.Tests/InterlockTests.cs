using ForgeVision.Core;
using ForgeVision.Presentation;
using Xunit;

namespace ForgeVision.OpcUa.Tests;

public class InterlockTests
{
    private static Dashboard Running()
    {
        var screen = new Dashboard(TimeProvider.System);
        screen.SelectRemote(true);
        Assert.False(screen.Start.CanExecute(null));
        screen.Receive(new(screen.Request, false, false, 0));
        screen.Start.Execute(null);
        return screen;
    }

    [Fact]
    public void RemoteSensorIsTheOnlyTriggerAndCannotDoubleCount()
    {
        var screen = Running();
        screen.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(0, screen.Processed);
        var arrival = new PlcSample(screen.Request, false, true, 1);
        screen.Receive(arrival);
        screen.Receive(arrival);
        Assert.Equal(1, screen.Processed);
    }

    [Fact]
    public void ReconnectionCannotResumeOrReplayAPart()
    {
        var screen = Running();
        var stale = new PlcSample(screen.Request, false, true, 1);
        screen.LostConnection();
        Assert.Equal(LineState.Paused, screen.State);
        screen.SelectRemote(false);
        Assert.True(screen.Remote);
        screen.Resume.Execute(null);
        Assert.Equal(LineState.Paused, screen.State);
        screen.Receive(new(screen.Request, false, false, 0));
        Assert.Equal(LineState.Paused, screen.State);
        screen.Resume.Execute(null);
        screen.Receive(stale);
        Assert.Equal(0, screen.Processed);
        Assert.Equal(LineState.Running, screen.State);
    }

    [Fact]
    public void CameraInterlockSurvivesCommunicationRecovery()
    {
        var screen = Running();
        screen.Camera.Execute(null);
        screen.LostConnection();
        screen.Receive(new(screen.Request, false, false, 0));
        Assert.False(screen.Resume.CanExecute(null));
        Assert.Equal(1, screen.Review);
        screen.Camera.Execute(null);
        Assert.False(screen.Resume.CanExecute(null));
        screen.Receive(new(screen.Request, false, false, 0));
        Assert.True(screen.Resume.CanExecute(null));
    }
}
