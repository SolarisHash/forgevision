using ForgeVision.Core;
using ForgeVision.Presentation;
using Microsoft.Data.Sqlite;
using Xunit;

namespace ForgeVision.Storage.Tests;

public class ProductionReportTests
{
    private sealed class Clock : TimeProvider
    {
        public long Seconds { get; set; }
        public override long TimestampFrequency => 1;
        public override long GetTimestamp() => Seconds;
    }

    private static Lot Sample(int running, int pause, int accepted, int rejected, string state = "Completed")
    {
        var lot = new Lot
        {
            Id = Guid.NewGuid(), State = state, Quantity = accepted + rejected,
            Source = "Simulation/Scripted", StartedUtc = DateTime.UnixEpoch.AddMinutes(running),
            Timing = new LotTiming
            {
                RunningTicks = TimeSpan.FromSeconds(running).Ticks, PausedTicks = TimeSpan.FromSeconds(pause).Ticks,
                IdealCycleTicks = TimeSpan.FromSeconds(3).Ticks, PauseCount = pause > 0 ? 1 : 0
            }
        };
        for (int i = 0; i < lot.Quantity; i++)
            lot.Readings.Add(new(lot.Id, i + 1, lot.StartedUtc, i < accepted ? "Accept" : "Reject",
                i < accepted ? "Scripted pass" : "Scripted scratch", 10));
        return lot;
    }

    [Fact]
    public void AggregateUsesSummedDurationsAndVolumes()
    {
        var report = new ProductionReport([Sample(4, 0, 1, 0), Sample(36, 10, 7, 2, "Stopped")]);
        var m = report.Metrics;
        Assert.Equal(.8, m.Availability!.Value, 6);
        Assert.Equal(.75, m.Performance!.Value, 6);
        Assert.Equal(.8, m.Parts.Quality!.Value, 6);
        Assert.Equal(.48, m.Oee!.Value, 6);
        Assert.Equal(900, m.RatePerHour!.Value, 6);
        Assert.Equal(new Issue("Scratch", 2), Assert.Single(report.Issues));
    }

    [Fact]
    public void IncompleteOrLegacyLotsContributeOnlyToCounts()
    {
        var legacy = Sample(3, 0, 0, 1);
        legacy.Timing = null;
        var report = new ProductionReport([legacy, Sample(3, 0, 1, 0, "Interrupted"),
            Sample(9, 1, 0, 1, "Paused"), Sample(4, 0, 1, 0)]);
        Assert.Equal(4, report.AllParts.Total);
        Assert.Equal(1, report.Metrics.LotCount);
        Assert.Equal(.75, report.Metrics.Oee);
        Assert.Null(report.Rows.Single(r => r.Lot == legacy).Metrics.Availability);
    }

    [Fact]
    public void InvalidCycleFlagsAggregateInsteadOfClamping()
    {
        var report = new ProductionReport([Sample(2, 0, 1, 0), Sample(10, 0, 1, 0)]);
        Assert.True(report.Metrics.CycleConflict);
        Assert.Null(report.Metrics.Oee);
        Assert.Equal(1.5, report.Rows.Last().Metrics.Performance);
    }

    [Fact]
    public void EmptyHistoryAndZeroOutputHaveNoQualityOrOee()
    {
        foreach (var report in new[] { new ProductionReport([]), new ProductionReport([Sample(4, 1, 0, 0, "Stopped")]) })
        {
            Assert.Null(report.AllParts.Quality);
            Assert.Null(report.Metrics.Oee);
            Assert.Empty(report.Issues);
        }
    }

    [Fact]
    public void SourceFilterRunsBeforeLatestLotLimit()
    {
        var image = Sample(15, 0, 0, 0);
        image.Readings.Add(new(image.Id, 1, image.StartedUtc, "Review", "Unavailable | x.png | Decode error", 1));
        var report = new ProductionReport([Sample(5, 0, 1, 0), image], "Simulation/Scripted", 1);
        Assert.Same(image, Assert.Single(report.Rows).Lot);
        Assert.Equal(new Issue("Unavailable", 1), Assert.Single(report.Issues));
        Assert.Empty(new ProductionReport([image], "OPC-UA/Scripted").Rows);
    }

    [Fact]
    public void PauseAndCameraRecoveryAreTimedOnceAcrossCheckpoints()
    {
        var clock = new Clock();
        var d = new Dashboard(clock);
        LotSnapshot? last = null;
        d.Checkpoint += snapshot => last = snapshot;
        d.Start.Execute(null);
        clock.Seconds = 4;
        d.Camera.Execute(null);
        clock.Seconds = 9;
        d.Camera.Execute(null);
        clock.Seconds = 12;
        d.Resume.Execute(null);
        clock.Seconds = 15;
        d.Pause.Execute(null);
        clock.Seconds = 19;
        d.Stop.Execute(null);
        Assert.Equal(new CycleTiming(7 * TimeSpan.TicksPerSecond, 12 * TimeSpan.TicksPerSecond, 2,
            3 * TimeSpan.TicksPerSecond), last!.Timing);
        d.Start.Execute(null);
        Assert.Equal(0, last.Timing!.RunningTicks);
        Assert.Equal(0, last.Timing.PauseCount);
    }

    [Fact]
    public void LegacyDatabaseUpgradesWithoutChangingHistoryAndNewTimesSurviveReopen()
    {
        var folder = Directory.CreateTempSubdirectory("forgevision-metrics-");
        try
        {
            var path = Path.Combine(folder.FullName, "history.db");
            using (var db = new LotStore(path))
                db.Save(new(Guid.NewGuid(), 1, DateTimeOffset.UtcNow, LineState.Stopped, "legacy", []));
            using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "DROP TABLE LotTimings; DROP TABLE EquipmentSamples";
                command.ExecuteNonQuery();
            }
            using (var db = new LotStore(path))
            {
                var clock = new Clock();
                var d = new Dashboard(clock);
                d.Checkpoint += db.Save;
                d.Start.Execute(null);
                clock.Seconds = 3;
                d.Advance(TimeSpan.FromSeconds(3));
                d.Pause.Execute(null);
                clock.Seconds = 5;
                d.Stop.Execute(null);
            }
            using var reopened = new LotStore(path);
            var report = new ProductionReport(reopened.History());
            Assert.Equal(2, report.Rows.Length);
            Assert.Equal(.6, report.Metrics.Oee!.Value, 6);
            Assert.Equal(1, report.Metrics.Stops);
            Assert.Null(report.Rows.Single(r => r.Lot.Source == "legacy").Lot.Timing);
        }
        finally { folder.Delete(true); }
    }
}
