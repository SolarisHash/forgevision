using Xunit;

namespace ForgeVision.Core.Tests;

public class ProductionLineTests
{
    private sealed class Clock : TimeProvider
    {
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Ticks;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(Ticks);
        public long Ticks { get; set; }
    }

    private readonly Clock clock = new();

    private ProductionLine Start(int quantity = 2)
    {
        var line = new ProductionLine(quantity, clock, TimeSpan.FromSeconds(1));
        line.Start();
        return line;
    }

    [Fact]
    public void GuardsTransitionsAndStopsPermanently()
    {
        var line = Start();
        Assert.Throws<InvalidOperationException>(line.Start);
        line.Pause();
        Assert.Throws<InvalidOperationException>(() => line.Detect());
        line.Resume();
        line.Stop();
        Assert.Throws<InvalidOperationException>(line.Resume);
        Assert.Throws<InvalidOperationException>(line.Start);
        Assert.Equal(LineState.Stopped, line.State);
    }

    [Fact]
    public void RejectsDuplicateAndForeignRepliesWithoutConsumingNextPart()
    {
        var line = Start();
        var first = line.Detect();
        Assert.Throws<InvalidOperationException>(() => line.Detect());
        Assert.False(line.TryReport(Start().Detect(), Decision.Accept, "Different lot"));
        Assert.True(line.TryReport(first, Decision.Reject, "Scratch"));
        var next = line.Detect();
        Assert.False(line.TryReport(first, Decision.Accept, "Duplicate"));
        Assert.Equal(next, line.Pending);
        Assert.Single(line.Results);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TimeoutPausesEvenWithoutReply(bool poll)
    {
        var line = Start();
        var part = line.Detect();
        clock.Ticks = TimeSpan.TicksPerSecond;
        if (poll)
            Assert.True(line.CheckTimeout());
        Assert.False(line.TryReport(part, Decision.Accept, "Late"));
        Assert.Equal(LineState.Paused, line.State);
        var result = Assert.Single(line.Results);
        Assert.Equal(Decision.Review, result.Decision);
        Assert.Equal(TimeSpan.FromSeconds(1), result.Duration);
        line.Resume();
        var next = line.Detect();
        Assert.False(line.TryReport(part, Decision.Accept, "Still late"));
        Assert.True(line.TryReport(next, Decision.Accept, "OK"));
        Assert.Equal(LineState.Completed, line.State);
    }

    [Fact]
    public void PauseDuringFinalInspectionRequiresAcknowledgement()
    {
        var line = Start(1);
        var part = line.Detect();
        line.Pause();
        Assert.False(line.TryReport(part, Decision.Accept, "Late"));
        Assert.Equal(Decision.Review, Assert.Single(line.Results).Decision);
        line.Resume();
        Assert.Equal(LineState.Completed, line.State);
        Assert.Throws<InvalidOperationException>(() => line.Detect());
    }

    [Fact]
    public void InvalidReplyCannotPass()
    {
        var line = Start();
        Assert.False(line.TryReport(line.Detect(), Decision.Accept, ""));
        Assert.Equal(LineState.Paused, line.State);
        Assert.Equal(Decision.Review, Assert.Single(line.Results).Decision);
    }
}
