using ForgeVision.Vision;
using System.Diagnostics;
using System.Globalization;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var inspector = new NutInspector();
Console.WriteLine("label,file,decision,reason,color,contrast,shape,rim,ms");
foreach (var path in Directory.GetFiles(args.Single(), "*.png", SearchOption.AllDirectories).Order())
{
    var bytes = File.ReadAllBytes(path);
    var watch = Stopwatch.StartNew();
    var r = inspector.Inspect(bytes);
    watch.Stop();
    Console.WriteLine($"{Directory.GetParent(path)!.Name},{Path.GetFileName(path)},{r.Decision},{r.Reason},{r.Color},{r.Contrast},{r.Shape},{r.Rim:F2},{watch.Elapsed.TotalMilliseconds:F3}");
}
