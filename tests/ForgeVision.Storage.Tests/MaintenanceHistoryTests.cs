using ForgeVision.Core;
using ForgeVision.Presentation;
using Xunit;

namespace ForgeVision.Storage.Tests;

public class MaintenanceHistoryTests
{
    [Fact]
    public void AlarmSurvivesReopeningWithoutChangingProductionOrDuplicatingSamples()
    {
        var folder = Directory.CreateTempSubdirectory("forgevision-motor-");
        try
        {
            var path = Path.Combine(folder.FullName, "history.db");
            var d = new Dashboard(TimeProvider.System);
            using (var db = new LotStore(path))
            {
                d.Checkpoint += db.Save;
                d.SelectScenario(EquipmentScenario.BearingWear);
                d.Start.Execute(null);
                for (int i = 0; i < 9; i++)
                    d.Advance(TimeSpan.FromSeconds(3));
                d.Pause.Execute(null);
                Assert.Throws<InvalidOperationException>(() => d.SelectScenario(EquipmentScenario.Normal));
                Assert.True(d.HasAlarm);
                d.Resume.Execute(null);
                d.Advance(TimeSpan.FromSeconds(3));
                Assert.Equal(LineState.Completed, d.State);
                Assert.Equal(10, d.Samples.Count);
                d.SelectScenario(EquipmentScenario.Normal);
                d.Start.Execute(null);
                Assert.False(d.HasAlarm);
                Assert.Empty(d.Samples);
                d.Stop.Execute(null);
            }
            using var reopened = new LotStore(path);
            var alert = Assert.Single(reopened.Incidents());
            Assert.Equal(Signal.Vibration, alert.Alarm);
            Assert.Equal(10, reopened.EquipmentHistory(alert.LotId).Count);
            var readings = reopened.History().Single(l => l.Id == alert.LotId).Readings;
            Assert.Equal(7, readings.Count(r => r.Decision == "Accept"));
        }
        finally { folder.Delete(true); }
    }
}
