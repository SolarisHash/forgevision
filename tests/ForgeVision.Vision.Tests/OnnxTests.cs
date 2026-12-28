using ForgeVision.Core;
using Xunit;

namespace ForgeVision.Vision.Tests;

public class OnnxTests
{
    private sealed class ModelFact : FactAttribute
    {
        public ModelFact()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FORGEVISION_MODEL")))
                Skip = "Set FORGEVISION_MODEL to metal-nut-v1.onnx";
        }
    }

    [Fact]
    public void MissingModelDoesNotFallBackToScriptedAcceptance()
    {
        Assert.Throws<FileNotFoundException>(() => new OnnxInspector(Path.GetRandomFileName()));
    }

    [ModelFact]
    public void InvalidInputRequiresReview()
    {
        using var model = new OnnxInspector(Environment.GetEnvironmentVariable("FORGEVISION_MODEL")!);
        var invalid = model.Inspect([0, 1, 2]);
        Assert.Equal(Decision.Review, invalid.Decision);
        Assert.Null(invalid.Score);
    }

    [ModelFact]
    public void ModelReturnsRepeatableScoreAndConsistentDecision()
    {
        using var model = new OnnxInspector(Environment.GetEnvironmentVariable("FORGEVISION_MODEL")!);
        var image = Examples.Nut(true);
        var first = model.Inspect(image);
        var second = model.Inspect(image);
        Assert.NotNull(first.Score);
        Assert.Equal(first.Score.Value, second.Score!.Value, 5);
        Assert.Equal(first.Score.Value > 1 ? Decision.Reject : Decision.Accept, first.Decision);
        Assert.Equal(first.Decision == Decision.Reject, first.Region.HasValue);
        Assert.NotEmpty(first.Preview);
    }
}
