namespace ForgeVision.Core;

public enum LineState { Idle, Running, Paused, Stopped, Completed }
public enum Decision { Accept, Reject, Review }

public sealed record Part(Guid LotId, int Number, DateTimeOffset DetectedUtc);
public sealed record Inspection(Part Part, Decision Decision, string Reason, TimeSpan Duration);

/// <summary>One lot, driven by a single event loop. Serialize all commands and replies.</summary>
public sealed class ProductionLine
{
    private readonly TimeProvider clock;
    private readonly TimeSpan timeout;
    private readonly List<Inspection> results = [];
    private long detectedAt;

    public ProductionLine(int quantity, TimeProvider clock, TimeSpan timeout)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        ArgumentNullException.ThrowIfNull(clock);
        if (timeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(timeout));

        Quantity = quantity;
        this.clock = clock;
        this.timeout = timeout;
        Results = results.AsReadOnly();
    }

    public Guid LotId { get; } = Guid.NewGuid();
    public int Quantity { get; }
    public LineState State { get; private set; }
    public Part? Pending { get; private set; }
    public IReadOnlyList<Inspection> Results { get; }
    public int Count(Decision decision) => results.Count(r => r.Decision == decision);

    public void Start()
    {
        Require(LineState.Idle);
        State = LineState.Running;
    }

    public void Pause()
    {
        Require(LineState.Running);
        Interrupt("Paused during inspection");
        State = LineState.Paused;
    }

    public bool AwaitingReview { get; private set; }

    public void Hold(Part part, string evidence)
    {
        if (Pending != part || Pending is null || CheckTimeout())
            return;
        FailInspection(Sorting.Pending + evidence);
        AwaitingReview = true;
    }

    public void Resolve(Decision decision)
    {
        Require(LineState.Paused);
        if (!AwaitingReview || !Enum.IsDefined(decision))
            throw new InvalidOperationException("No matching review.");
        var row = results[^1];
        results[^1] = row with { Decision = decision, Reason = Sorting.Resolve(row.Reason, decision) };
        AwaitingReview = false;
    }

    public void Resume()
    {
        Require(LineState.Paused);
        if (AwaitingReview)
            throw new InvalidOperationException("Resolve the current part before resuming.");
        State = results.Count == Quantity ? LineState.Completed : LineState.Running;
    }

    public void Stop()
    {
        if (State is not (LineState.Running or LineState.Paused))
            throw new InvalidOperationException($"Cannot stop from {State}.");

        Interrupt("Stopped during inspection");
        AwaitingReview = false;
        State = LineState.Stopped;
    }

    public Part Detect()
    {
        Require(LineState.Running);
        if (Pending is not null)
            throw new InvalidOperationException("An inspection is already pending.");

        detectedAt = clock.GetTimestamp();
        return Pending = new Part(LotId, results.Count + 1, clock.GetUtcNow());
    }

    public bool TryReport(Part part, Decision decision, string reason)
    {
        if (Pending is null || Pending != part)
            return false;

        var elapsed = clock.GetElapsedTime(detectedAt);
        if (Expire(elapsed))
            return false;

        if (!Enum.IsDefined(decision) || string.IsNullOrWhiteSpace(reason))
        {
            FailInspection("Invalid inspection response");
            return false;
        }

        Record(decision, reason, elapsed);
        if (results.Count == Quantity)
            State = LineState.Completed;
        return true;
    }

    public bool CheckTimeout() => Pending is not null && Expire(clock.GetElapsedTime(detectedAt));

    public void FailInspection(string reason)
    {
        Require(LineState.Running);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Interrupt(reason);
        State = LineState.Paused;
    }

    private bool Expire(TimeSpan elapsed)
    {
        if (elapsed < timeout)
            return false;

        Record(Decision.Review, "Inspection timed out", elapsed);
        State = LineState.Paused;
        return true;
    }

    private void Interrupt(string reason)
    {
        if (Pending is not null)
            Record(Decision.Review, reason, clock.GetElapsedTime(detectedAt));
    }

    private void Record(Decision decision, string reason, TimeSpan elapsed)
    {
        results.Add(new Inspection(Pending!, decision, reason, elapsed));
        Pending = null;
    }

    private void Require(LineState expected)
    {
        if (State != expected)
            throw new InvalidOperationException($"Expected {expected}, found {State}.");
    }
}
