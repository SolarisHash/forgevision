using ForgeVision.Core;
using ForgeVision.Desktop;
using Xunit;

namespace ForgeVision.Storage.Tests;

public class DemoTests
{
    [Fact]
    public void DemoUsesSeparateHistoryAndPreservesLegacyLocation()
    {
        Assert.Equal(Path.Combine("local", "ForgeVision", "history.db"), DemoCheck.Database("local", false));
        Assert.Equal(Path.Combine("local", "ForgeVision", "Demo", "history.db"), DemoCheck.Database("local", true));
    }

    [Fact]
    public void PackagedCheckCanRunTwiceWithoutSharingData()
    {
        var first = DemoCheck.Run();
        var second = DemoCheck.Run();
        Assert.NotEqual(first.Lots.Single().Id, second.Lots.Single().Id);
        Assert.Equal(first.Lots.Single().Id, Assert.Single(first.Alerts).LotId);
        Assert.Equal(LineState.Completed, first.Screen.State);
        Assert.True(first.Screen.HasAlarm);
        Assert.Equal(7, first.Screen.Accepted);
        Assert.Equal(2, first.Screen.Rejected);
        Assert.Equal(1, first.Screen.Review);
    }
}
