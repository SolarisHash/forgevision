using ForgeVision.Core;
using Xunit;

namespace ForgeVision.Presentation.Tests;

public class BatchTests
{
    private sealed class Batch(Func<Part, Task<Prediction>> predict) : IInspectionBatch
    {
        public int Count => 1;
        public Task<Prediction> InspectAsync(Part part, CancellationToken token) => predict(part);
    }

    private sealed class Clock : TimeProvider
    {
        public override long TimestampFrequency => 1000;
        public long Now { get; set; }
        public override long GetTimestamp() => Now;
    }

    private readonly Clock clock = new();
    private Dashboard Start(Func<Part, Task<Prediction>> predict)
    {
        var dashboard = new Dashboard(clock);
        dashboard.Configure(new Batch(predict));
        dashboard.Start.Execute(null);
        dashboard.Advance(TimeSpan.FromSeconds(3));
        return dashboard;
    }

    [Theory]
    [InlineData(.95f)]
    [InlineData(1f)]
    [InlineData(1.05f)]
    public void BorderlineScoresRequireOneExplicitChoiceAndResume(float score)
    {
        var d = Start(p => Task.FromResult(new Prediction(p, "image.png", score, [1])));
        d.Advance(TimeSpan.FromMilliseconds(20));
        Assert.True(d.NeedsReview);
        Assert.False(d.Resume.CanExecute(null));
        d.AcceptPart.Execute(null);
        d.RejectPart.Execute(null);
        Assert.Equal((1, 0, 0), (d.Accepted, d.Rejected, d.Review));
        Assert.Equal(LineState.Paused, d.State);
        d.Resume.Execute(null);
        Assert.Equal(LineState.Completed, d.State);
        Assert.Equal(1, d.Processed);
    }

    [Theory]
    [InlineData(.949f, Decision.Accept)]
    [InlineData(1.051f, Decision.Reject)]
    [InlineData(float.NaN, Decision.Review)]
    [InlineData(float.PositiveInfinity, Decision.Review)]
    [InlineData(-1, Decision.Review)]
    public void InvalidScoresCannotPass(float score, Decision expected)
    {
        var d = Start(p => Task.FromResult(new Prediction(p, "image.png", score, [1])));
        d.Advance(TimeSpan.FromMilliseconds(20));
        Assert.Equal(1, d.Processed);
        Assert.Equal(expected == Decision.Accept ? 1 : 0, d.Accepted);
        Assert.Equal(expected == Decision.Reject ? 1 : 0, d.Rejected);
        Assert.Equal(expected == Decision.Review ? LineState.Paused : LineState.Completed, d.State);
    }

    [Fact]
    public void WrongPartAndReadFailureAreIsolated()
    {
        foreach (var d in new[] {
            Start(p => Task.FromResult(new Prediction(p with { Number = 2 }, "x", .1f, [1]))),
            Start(_ => throw new FileNotFoundException()),
            Start(p => Task.FromResult(new Prediction(p, "x", null, [], "Decode error")))
        })
        {
            d.Advance(TimeSpan.FromMilliseconds(20));
            Assert.Equal(1, d.Review);
            Assert.Equal(LineState.Paused, d.State);
            Assert.False(d.AcceptPart.CanExecute(null));
        }
    }

    [Theory]
    [InlineData("pause")]
    [InlineData("timeout")]
    [InlineData("camera")]
    [InlineData("stop")]
    public void LateResultsAreIgnored(string cause)
    {
        var deferred = new TaskCompletionSource<Prediction>();
        Part? part = null;
        var d = Start(p => { part = p; return deferred.Task; });
        if (cause == "pause") d.Pause.Execute(null);
        if (cause == "camera") d.Camera.Execute(null);
        if (cause == "stop") d.Stop.Execute(null);
        if (cause == "timeout")
        {
            clock.Now = 2000;
            d.Advance(TimeSpan.FromSeconds(2));
        }
        deferred.SetResult(new(part!, "x", .1f, [1]));
        d.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal((0, 0, 1), (d.Accepted, d.Rejected, d.Review));
        Assert.False(d.AcceptPart.CanExecute(null));
    }

    [Fact]
    public void LinkLossBeforeConfirmationCannotReleaseThePart()
    {
        var d = new Dashboard(clock);
        d.Configure(new Batch(p => Task.FromResult(new Prediction(p, "x", .5f, [1]))));
        d.SelectRemote(true);
        d.Receive(new(d.Request, false, false, 0));
        d.Start.Execute(null);
        var sample = new PlcSample(d.Request, false, true, 1);
        d.Receive(sample);
        d.Advance(TimeSpan.FromMilliseconds(100));
        Assert.Equal(0, d.Processed);
        d.LostConnection();
        d.Receive(sample);
        Assert.Equal(1, d.Review);
        Assert.Equal(LineState.Paused, d.State);
    }
}
