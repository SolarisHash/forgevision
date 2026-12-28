using ForgeVision.Core;
using OpenCvSharp;
using Xunit;

namespace ForgeVision.Vision.Tests;

public class NutTests
{
    private readonly NutInspector inspector = new();

    [Fact]
    public void CleanFixtureProducesAnUnmarkedPreview()
    {
        var finding = inspector.Inspect(Examples.Nut(false));
        Assert.Equal(Decision.Accept, finding.Decision);
        Assert.Null(finding.Region);
        Assert.NotEmpty(finding.Preview);
    }

    [Fact]
    public void RedMarkIsLocalizedInsideTheInspectionFrame()
    {
        var finding = inspector.Inspect(Examples.Nut(true));
        Assert.Equal(Decision.Reject, finding.Decision);
        Assert.Equal("Color anomaly", finding.Reason);
        Assert.True(finding.Region.HasValue);
        Assert.True(finding.Region.Value.IntersectsWith(new Rect(230, 115, 45, 55)));
        using var overlay = Cv2.ImDecode(finding.Preview, ImreadModes.Color);
        Assert.Equal(new Size(350, 350), overlay.Size());
    }

    [Fact]
    public void InvalidBytesNeverPass()
    {
        Assert.Equal(Decision.Review, inspector.Inspect([]).Decision);
        Assert.Equal(Decision.Review, inspector.Inspect([1, 2, 3]).Decision);
    }

    [Theory]
    [InlineData(700, 700)]
    [InlineData(350, 450)]
    [InlineData(32, 32)]
    public void IncorrectFramesNeedReview(int width, int height)
    {
        using var image = new Mat(height, width, MatType.CV_8UC3, Scalar.Black);
        Assert.Equal(Decision.Review, inspector.Inspect(image.ImEncode(".png")).Decision);
    }

    [Fact]
    public void SolidObjectWithoutBoreNeedsReview()
    {
        using var image = new Mat(350, 350, MatType.CV_8UC3, Scalar.Black);
        Cv2.Circle(image, new Point(175, 175), 145, Scalar.White, -1);
        Assert.Equal(Decision.Review, inspector.Inspect(image.ImEncode(".png")).Decision);
    }
}
