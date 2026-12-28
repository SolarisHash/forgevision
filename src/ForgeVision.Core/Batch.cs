namespace ForgeVision.Core;

public sealed record Prediction(Part Part, string File, float? Score, byte[] Preview, string? Error = null);

public interface IInspectionBatch
{
    int Count { get; }
    Task<Prediction> InspectAsync(Part part, CancellationToken cancellation);
}

public static class Sorting
{
    public const float Lower = .95f;
    public const float Upper = 1.05f;
    public const string Pending = "Manual review | ";

    public static Decision Classify(float score) => score switch
    {
        >= 0 and < Lower => Decision.Accept,
        > Upper when float.IsFinite(score) => Decision.Reject,
        _ => Decision.Review
    };

    public static string Resolve(string reason, Decision decision) =>
        $"{reason} | Operator: {decision}";
}
