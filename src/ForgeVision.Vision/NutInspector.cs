using ForgeVision.Core;
using OpenCvSharp;

namespace ForgeVision.Vision;

public sealed record Finding(Decision Decision, string Reason, Rect? Region, byte[] Preview,
    double Color, double Contrast, double Shape, double Rim, float? Score = null);

public interface IImageInspector
{
    Finding Inspect(byte[] image);
}

public sealed class NutInspector : IImageInspector
{
    internal static Finding Review(string reason) => new(Decision.Review, reason, null, [], 0, 0, 0, 0);

    public Finding Inspect(byte[] image) => InspectFrame(image, null);

    internal static Finding InspectFrame(byte[] image, Func<Mat, Mat, Finding>? inference)
    {
        if (image.Length is 0 or > 16000000)
            return Review("Invalid image");
        try
        {
            using var source = Cv2.ImDecode(image, ImreadModes.Color);
            if (source.Empty() || source.Width != source.Height || source.Width < 350)
                return Review("Invalid image");
            using var frame = new Mat();
            Cv2.Resize(source, frame, new Size(350, 350), 0, 0, InterpolationFlags.Area);
            return Analyze(source, frame, inference);
        }
        catch (OpenCVException) { return Review("Decode error"); }
    }

    private static Finding Analyze(Mat source, Mat frame, Func<Mat, Mat, Finding>? inference)
    {
        using var gray = new Mat();
        Cv2.CvtColor(frame, gray, ColorConversionCodes.BGR2GRAY);
        using var smoothed = new Mat();
        Cv2.GaussianBlur(gray, smoothed, new Size(5, 5), 1.5);
        using var mask = new Mat();
        Cv2.Threshold(smoothed, mask, 49, 255, ThresholdTypes.Binary);
        var area = Cv2.CountNonZero(mask);
        if (area is < 42000 or > 86000)
            return Review("Check framing");
        Cv2.FindContours(mask, out Point[][] contours, out _, RetrievalModes.List, ContourApproximationModes.ApproxSimple);
        var hole = contours.Select(c => Cv2.BoundingRect(c))
            .FirstOrDefault(r => r.Contains(new Point(175, 175)) && r.Width is >= 60 and <= 100 && r.Height is >= 60 and <= 100);
        if (hole.Width == 0)
            return Review("Missing bore");
        if (inference is not null)
            return inference(source, frame);
        var center = new Point(hole.X + hole.Width / 2, hole.Y + hole.Height / 2);
        using var interior = new Mat();
        using var kernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(11, 11));
        Cv2.Erode(mask, interior, kernel);
        using var red = frame.ExtractChannel(2);
        using var green = frame.ExtractChannel(1);
        using var colorMap = new Mat();
        Cv2.Subtract(red, green, colorMap);
        Cv2.Blur(colorMap, colorMap, new Size(7, 7));
        Cv2.MinMaxLoc(colorMap, out _, out double color, out _, out Point colorAt, interior);

        using var background = new Mat();
        Cv2.GaussianBlur(gray, background, new Size(19, 19), 4);
        using var residual = new Mat();
        Cv2.Absdiff(gray, background, residual);
        Cv2.Blur(residual, residual, new Size(5, 5));
        Cv2.MinMaxLoc(residual, out _, out double contrast, out _, out Point contrastAt, interior);

        var moments = Cv2.Moments(mask, true);
        var centroid = new Point2f((float)(moments.M10 / moments.M00), (float)(moments.M01 / moments.M00));
        using var rotation = Cv2.GetRotationMatrix2D(centroid, 180, 1);
        using var opposite = new Mat();
        Cv2.WarpAffine(mask, opposite, rotation, mask.Size(), InterpolationFlags.Nearest);
        Cv2.Absdiff(mask, opposite, opposite);
        double shape = 100.0 * Cv2.CountNonZero(opposite) / area;
        Cv2.Blur(opposite, opposite, new Size(21, 21));
        Cv2.MinMaxLoc(opposite, out _, out _, out _, out Point shapeAt);
        using var ring = Mat.Zeros(gray.Size(), MatType.CV_8UC1).ToMat();
        Cv2.Circle(ring, center, 53, Scalar.White, 8);
        var rim = Cv2.Mean(gray, ring).Val0;

        var reason = "Within limits";
        Point? location = null;
        if (color > 10) (reason, location) = ("Color anomaly", colorAt);
        else if (contrast > 80) (reason, location) = ("Local contrast", contrastAt);
        else if (shape > 35) (reason, location) = ("Asymmetry", shapeAt);
        else if (rim > 115 || rim < 70) (reason, location) = ("Bore appearance", center);
        Rect? box = null;
        if (location is Point at)
        {
            int radius = reason == "Bore appearance" ? 65 : 28;
            box = new Rect(at.X - radius, at.Y - radius, radius * 2, radius * 2)
                .Intersect(new Rect(0, 0, frame.Width, frame.Height));
            Cv2.Rectangle(frame, box.Value, new Scalar(25, 55, 255), 2);
        }
        return new(box is null ? Decision.Accept : Decision.Reject, reason, box,
            frame.ImEncode(".png"), color, contrast, shape, rim);
    }
}
