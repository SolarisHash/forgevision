using ForgeVision.Core;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;

namespace ForgeVision.Vision;

public sealed class OnnxInspector : IImageInspector, IDisposable
{
    private readonly InferenceSession session;

    public OnnxInspector(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Missing ONNX model.", path);
        using var settings = new SessionOptions { IntraOpNumThreads = 2, InterOpNumThreads = 1 };
        session = new InferenceSession(path, settings);
        if (!session.ModelMetadata.CustomMetadataMap.TryGetValue("forgevision", out var version) ||
            version != "metal-nut-v1" || session.InputMetadata.Count != 1 ||
            !Matches(session.InputMetadata, "rgb", typeof(byte), 1, 700, 700, 3) ||
            !Matches(session.OutputMetadata, "score", typeof(float), 1) ||
            !Matches(session.OutputMetadata, "heatmap", typeof(float), 1, 40, 40))
        {
            session.Dispose();
            throw new InvalidDataException("Expected a ForgeVision metal-nut-v1 model.");
        }
    }

    private static bool Matches(IReadOnlyDictionary<string, NodeMetadata> nodes, string name,
        Type type, params int[] shape) => nodes.TryGetValue(name, out var node) &&
        node.ElementType == type && node.Dimensions.SequenceEqual(shape);

    public Finding Inspect(byte[] image)
    {
        try { return NutInspector.InspectFrame(image, Infer); }
        catch (OnnxRuntimeException) { return NutInspector.Review("Inference error"); }
    }

    private Finding Infer(Mat source, Mat frame)
    {
        if (source.Width != 700)
            return NutInspector.Review("Expected 700x700");
        using var rgb = new Mat();
        Cv2.CvtColor(source, rgb, ColorConversionCodes.BGR2RGB);
        rgb.GetArray(out Vec3b[] pixels);
        var data = System.Runtime.InteropServices.MemoryMarshal.AsBytes(pixels.AsSpan()).ToArray();
        var input = new DenseTensor<byte>(data, new[] { 1, 700, 700, 3 });
        using var output = session.Run(new[] { NamedOnnxValue.CreateFromTensor("rgb", input) });
        var score = output.Single(v => v.Name == "score").AsTensor<float>().Single();
        var map = output.Single(v => v.Name == "heatmap").AsTensor<float>().ToArray();
        if (!float.IsFinite(score) || score < 0 || map.Any(v => !float.IsFinite(v) || v < 0))
            return NutInspector.Review("Invalid score");

        Rect? box = null;
        if (score > 1)
        {
            int peak = Array.IndexOf(map, map.Max());
            int x = (int)((peak % 40 + .5) * 350 / 40);
            int y = (int)((peak / 40 + .5) * 350 / 40);
            box = new Rect(x - 30, y - 30, 60, 60).Intersect(new Rect(0, 0, 350, 350));
            Cv2.Rectangle(frame, box.Value, new Scalar(25, 55, 255), 2);
        }
        return new(box is null ? Decision.Accept : Decision.Reject,
            box is null ? "Within limits" : "Patch anomaly", box, frame.ImEncode(".png"),
            0, 0, 0, 0, score);
    }

    public void Dispose() => session.Dispose();
}
