using System.IO;
using ForgeVision.Core;
using ForgeVision.Presentation;
using ForgeVision.Storage;

namespace ForgeVision.Desktop;

internal static class DemoCheck
{
    internal static string Database(string local, bool demo) =>
        Path.Combine(local, "ForgeVision", demo ? "Demo" : "", "history.db");

    private sealed class DemoClock : TimeProvider
    {
        public long Seconds { get; set; }
        public override long TimestampFrequency => 1;
        public override long GetTimestamp() => Seconds;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddSeconds(Seconds);
    }

    internal static (Dashboard Screen, List<Lot> Lots, List<EquipmentSample> Alerts) Run()
    {
        var folder = Directory.CreateTempSubdirectory("ForgeVision-check-");
        try
        {
            var path = Database(folder.FullName, true);
            var clock = new DemoClock();
            var screen = new Dashboard(clock);
            screen.SelectScenario(EquipmentScenario.BearingWear);
            using (var db = new LotStore(path))
            {
                screen.Checkpoint += db.Save;
                screen.Start.Execute(null);
                for (int i = 0; i < 10; i++)
                {
                    if (i == 4)
                    {
                        screen.Pause.Execute(null);
                        clock.Seconds += 5;
                        screen.Advance(TimeSpan.FromSeconds(5));
                        if (screen.Processed != 4 || screen.State != LineState.Paused)
                            throw new InvalidOperationException("Pause check failed.");
                        screen.Resume.Execute(null);
                    }
                    clock.Seconds += 3;
                    screen.Advance(TimeSpan.FromSeconds(3));
                }
                screen.Checkpoint -= db.Save;
            }
            using var reopened = new LotStore(path);
            var lots = reopened.History();
            var alerts = reopened.Incidents();
            var lot = lots.Single();
            var report = new ProductionReport(lots);
            if (lot.State != "Completed" || report.AllParts != new Counts(10, 7, 2, 1) ||
                report.Metrics.Running != TimeSpan.FromSeconds(30) || report.Metrics.Paused != TimeSpan.FromSeconds(5) ||
                alerts.Single().Alarm != Signal.Vibration || reopened.EquipmentHistory(lot.Id).Count != 10)
                throw new InvalidOperationException("Lot, timing or maintenance check failed.");
            var file = Path.Combine(folder.FullName, "lot.csv");
            LotCsv.ExportAsync(lot, file).GetAwaiter().GetResult();
            if (File.ReadAllLines(file).Length != 11)
                throw new InvalidOperationException("CSV check failed.");
            return (screen, lots, alerts);
        }
        finally { folder.Delete(true); }
    }
}
