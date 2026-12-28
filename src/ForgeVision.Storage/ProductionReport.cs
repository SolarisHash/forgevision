using ForgeVision.Core;

namespace ForgeVision.Storage;

public sealed record Counts(int Total, int Accepted, int Rejected, int Review)
{
    public double? Quality => Total == 0 ? null : (double)Accepted / Total;

    public static Counts From(IEnumerable<Reading> rows)
    {
        int total = 0, accepted = 0, rejected = 0;
        foreach (var row in rows)
        {
            total++;
            if (row.Decision == "Accept") accepted++;
            if (row.Decision == "Reject") rejected++;
        }
        return new(total, accepted, rejected, total - accepted - rejected);
    }
}

public sealed record Efficiency(int LotCount, Counts Parts, TimeSpan Running, TimeSpan Paused,
    int Stops, double IdealSeconds, bool CycleConflict)
{
    public double? Availability => Running + Paused > TimeSpan.Zero ? Running / (Running + Paused) : null;
    public double? Performance => Running > TimeSpan.Zero ? IdealSeconds / Running.TotalSeconds : null;
    public double? RatePerHour => Running > TimeSpan.Zero ? Parts.Total / Running.TotalHours : null;
    public double? Oee => CycleConflict ? null : Availability * Performance * Parts.Quality;

    public static Efficiency Calculate(IEnumerable<Lot> lots)
    {
        var timed = lots.Where(l => l.State is "Completed" or "Stopped" &&
            l.Timing is { RunningTicks: >= 0, PausedTicks: >= 0, IdealCycleTicks: > 0, PauseCount: >= 0 } t &&
            (t.RunningTicks > 0 || t.PausedTicks > 0)).ToArray();
        return new(timed.Length, Counts.From(timed.SelectMany(l => l.Readings)),
            TimeSpan.FromTicks(timed.Sum(l => l.Timing!.RunningTicks)),
            TimeSpan.FromTicks(timed.Sum(l => l.Timing!.PausedTicks)),
            timed.Sum(l => l.Timing!.PauseCount),
            timed.Sum(l => TimeSpan.FromTicks(l.Timing!.IdealCycleTicks).TotalSeconds * l.Readings.Count),
            timed.Any(l => (decimal)l.Timing!.IdealCycleTicks * l.Readings.Count > l.Timing.RunningTicks));
    }
}

public sealed record LotMetrics(Lot Lot, Counts Parts, Efficiency Metrics);
public sealed record Issue(string Category, int Count);

public sealed class ProductionReport
{
    public LotMetrics[] Rows { get; }
    public Counts AllParts { get; }
    public Efficiency Metrics { get; }
    public Issue[] Issues { get; }

    public ProductionReport(IEnumerable<Lot> history, string? source = null, int limit = int.MaxValue)
    {
        var lots = history.Where(l => source == null || l.Source == source)
            .OrderByDescending(l => l.StartedUtc).ThenBy(l => l.Id).Take(limit).ToArray();
        Rows = lots.Select(l => new LotMetrics(l, Counts.From(l.Readings), Efficiency.Calculate([l]))).ToArray();
        Metrics = Efficiency.Calculate(lots);
        var readings = lots.SelectMany(l => l.Readings).ToArray();
        AllParts = Counts.From(readings);
        Issues = readings.Where(r => r.Decision != "Accept").GroupBy(Category)
            .Select(g => new Issue(g.Key, g.Count())).OrderByDescending(g => g.Count).ThenBy(g => g.Category).ToArray();
    }

    private static string Category(Reading row)
    {
        if (row.Reason.StartsWith(Sorting.Pending, StringComparison.Ordinal))
            return row.Decision == "Reject" ? "Operator reject" : "Manual review";
        return row.Reason switch
        {
            "Scripted scratch" => "Scratch",
            "Scripted dent" => "Dent",
            "Scripted ambiguous mark" => "Ambiguous mark",
            "Simulated camera unavailable" => "Camera",
            "Inspection timed out" => "Timeout",
            "Stopped during inspection" or "Paused during inspection" => "Interrupted",
            _ when row.Reason.StartsWith("ONNX |", StringComparison.Ordinal) => "ONNX anomaly",
            _ when row.Reason.StartsWith("Unavailable |", StringComparison.Ordinal) => "Unavailable",
            _ => "Other"
        };
    }
}
