using ForgeVision.Core;
using Xunit;

namespace ForgeVision.Simulation.Tests;

public class MaintenanceTests
{
    [Theory]
    [InlineData(EquipmentScenario.Normal, Signal.None)]
    [InlineData(EquipmentScenario.BearingWear, Signal.Vibration)]
    [InlineData(EquipmentScenario.CoolingLoss, Signal.Temperature)]
    [InlineData(EquipmentScenario.Overload, Signal.Power)]
    [InlineData(EquipmentScenario.SensorLoss, Signal.Missing)]
    public void DemoProducesExpectedChannel(EquipmentScenario scenario, Signal channel)
    {
        var motor = new VirtualMotor(606, scenario);
        var monitor = new EquipmentMonitor();
        var rows = Enumerable.Range(1, 10).Select(n => monitor.Observe(motor.Read(n))).ToArray();
        Assert.Equal(channel, rows[^1].Alarm);
        Assert.Equal(channel == Signal.None ? 0 : 1, rows.Count(r => r.Incident));
        Assert.All(rows.Take(4), r => Assert.False(r.Incident));
    }

    [Fact]
    public void RequiresConsecutivePeaksOnSameChannel()
    {
        var monitor = new EquipmentMonitor();
        Signals hot = new(80, 1.6, 2.4);
        Assert.False(monitor.Observe(hot).Incident);
        Assert.False(monitor.Observe(new(48, 5, 2.4)).Incident);
        Assert.False(monitor.Observe(hot).Incident);
        Assert.False(monitor.Observe(new(48, 1.6, 2.4)).Incident);
        Assert.False(monitor.Observe(hot).Incident);
        Assert.True(monitor.Observe(hot).Incident);
        Assert.Equal(Signal.Temperature, monitor.Observe(new(48, 1.6, 2.4)).Alarm);
    }

    [Fact]
    public void InvalidDataHasNoHealthEstimate()
    {
        var monitor = new EquipmentMonitor();
        var status = monitor.Observe(new(double.NaN, 1, 1));
        Assert.True(status.Incident);
        Assert.Null(status.Score);
        Assert.Null(status.Health);
        Assert.Equal(Signal.Missing, status.Alarm);
        Assert.False(monitor.Observe(null).Incident);
    }

    [Fact]
    public void ReproducibleEvaluationCountsSilentLots()
    {
        var runs = MaintenanceEvaluation.Run().ToArray();
        Assert.Equal(runs, MaintenanceEvaluation.Run().ToArray());
        Assert.All(runs, r => Assert.Equal(200, r.Early + r.Triggered + r.Silent));
        Assert.Equal(200, runs.Single(r => r.Scenario == EquipmentScenario.Normal).Silent);
        Assert.Equal(500, runs.Where(r => r.Scenario != EquipmentScenario.SensorLoss).Sum(r => r.Triggered));
    }
}
