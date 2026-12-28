using OpenCvSharp;

namespace ForgeVision.Vision;

// Geometric fixtures for exercising the UI without distributing dataset images.
public static class Examples
{
    public static byte[] Nut(bool marked)
    {
        using var image = new Mat(700, 700, MatType.CV_8UC3, new Scalar(22, 19, 18));
        var center = new Point(350, 350);
        Cv2.FillConvexPoly(image, Enumerable.Range(0, 6).Select(i =>
            new Point(350 + 310 * Math.Cos(i * Math.PI / 3), 350 + 310 * Math.Sin(i * Math.PI / 3))),
            new Scalar(135, 130, 110));
        Cv2.Circle(image, center, 115, new Scalar(100, 95, 90), -1);
        Cv2.Circle(image, center, 80, new Scalar(22, 19, 18), -1);
        if (marked)
            Cv2.Line(image, new Point(475, 240), new Point(535, 330), new Scalar(20, 45, 205), 22);
        return image.ImEncode(".png");
    }
}
