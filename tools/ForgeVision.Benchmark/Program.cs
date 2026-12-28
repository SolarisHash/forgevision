using ForgeVision.Vision;
using System.Diagnostics;
using System.Globalization;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length is < 1 or > 2) throw new ArgumentException("Expected TEST_DIRECTORY [MODEL.onnx]");
using var model = args.Length == 2 ? new OnnxInspector(args[1]) : null;
IImageInspector inspector = model is null ? new NutInspector() : model;
Console.WriteLine("label,file,decision,reason,color,contrast,shape,rim,ms,score");
foreach (var path in Directory.GetFiles(args[0], "*.png", SearchOption.AllDirectories).Order())
{
    var bytes = File.ReadAllBytes(path);
    var watch = Stopwatch.StartNew();
    var r = inspector.Inspect(bytes);
    watch.Stop();
    Console.WriteLine($"{Directory.GetParent(path)!.Name},{Path.GetFileName(path)},{r.Decision},{r.Reason},{r.Color},{r.Contrast},{r.Shape},{r.Rim:F2},{watch.Elapsed.TotalMilliseconds:F3},{r.Score:R}");
}
