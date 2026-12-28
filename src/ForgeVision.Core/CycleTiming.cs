namespace ForgeVision.Core;

public sealed record CycleTiming(long RunningTicks, long PausedTicks, int PauseCount, long IdealCycleTicks);

/// <summary>Charge each interval to the state observed at its beginning.</summary>
public sealed class CycleTimer(TimeProvider clock, TimeSpan idealCycle)
{
    private long timestamp = clock.GetTimestamp();
    private LineState previous = LineState.Running;
    private CycleTiming totals = new(0, 0, 0, idealCycle.Ticks);

    public CycleTiming Capture(LineState state)
    {
        long now = clock.GetTimestamp();
        long elapsed = clock.GetElapsedTime(timestamp, now).Ticks;
        totals = new(
            totals.RunningTicks + (previous == LineState.Running ? elapsed : 0),
            totals.PausedTicks + (previous == LineState.Paused ? elapsed : 0),
            totals.PauseCount + (previous != LineState.Paused && state == LineState.Paused ? 1 : 0),
            totals.IdealCycleTicks);
        timestamp = now;
        previous = state;
        return totals;
    }
}
