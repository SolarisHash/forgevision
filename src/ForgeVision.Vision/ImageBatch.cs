using ForgeVision.Core;

namespace ForgeVision.Vision;

public sealed class ImageBatch : IInspectionBatch, IDisposable
{
    private readonly string[] files;
    private readonly OnnxInspector model;
    private readonly object gate = new();
    public int Count => files.Length;

    public ImageBatch(string modelPath, IEnumerable<string> images)
    {
        files = images.Select(Path.GetFullPath).Order(StringComparer.OrdinalIgnoreCase).ToArray();
        if (files.Length is < 1 or > 10 || files.Distinct(StringComparer.OrdinalIgnoreCase).Count() != files.Length)
            throw new ArgumentException("Sélectionnez de 1 à 10 images distinctes.");
        model = new OnnxInspector(modelPath);
    }

    public Task<Prediction> InspectAsync(Part part, CancellationToken cancellation) =>
        Task.Run(async () =>
        {
            var path = files[part.Number - 1];
            var name = Path.GetFileName(path).Replace('|', '_');
            try
            {
                if (new FileInfo(path).Length > 16_000_000)
                    return new Prediction(part, name, null, [], "Image too large");
                var image = await File.ReadAllBytesAsync(path, cancellation);
                Finding finding;
                lock (gate)
                {
                    cancellation.ThrowIfCancellationRequested();
                    finding = model.Inspect(image);
                }
                return new Prediction(part, name, finding.Score, finding.Preview,
                    finding.Decision == Decision.Review ? finding.Reason : null);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return new Prediction(part, name, null, [], ex.GetType().Name);
            }
        }, cancellation);

    public void Dispose()
    {
        lock (gate)
            model.Dispose();
    }
}
