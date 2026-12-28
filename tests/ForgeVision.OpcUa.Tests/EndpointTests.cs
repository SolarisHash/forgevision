using System.Diagnostics;
using ForgeVision.Core;
using ForgeVision.Presentation;
using Xunit;

namespace ForgeVision.OpcUa.Tests;

public partial class EndpointTests
{
    private sealed class LiveFact : FactAttribute
    {
        public LiveFact()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FORGEVISION_PYTHON")))
                Skip = "Set FORGEVISION_PYTHON to the simulator Python executable.";
        }
    }

    [LiveFact]
    public async Task SensorIsLatchedUntilNewPartAndLossFailsClosed()
    {
        var script = Path.GetFullPath("../../../../../simulator/plc.py", AppContext.BaseDirectory);
        using var server = Process.Start(new ProcessStartInfo(Environment.GetEnvironmentVariable("FORGEVISION_PYTHON")!)
        {
            ArgumentList = { script }, UseShellExecute = false, RedirectStandardOutput = true
        })!;
        try
        {
            Assert.StartsWith("READY", await server.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(75)));
            await using var plc = new LocalPlc();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(75));
            var part = new PlcRequest(LineState.Running, "lot-1");
            await plc.ExchangeAsync(part with { State = LineState.Idle }, timeout.Token);
            var sample = await plc.ExchangeAsync(part, timeout.Token);
            Assert.True(sample.Motor);
            while (!sample.Sensor)
            {
                await Task.Delay(150, timeout.Token);
                sample = await plc.ExchangeAsync(part, timeout.Token);
            }
            Assert.False(sample.Motor);
            Assert.True((await plc.ExchangeAsync(part, timeout.Token)).Sensor);
            Assert.False((await plc.ExchangeAsync(part with { Token = "lot-2" }, timeout.Token)).Sensor);
            Assert.False((await plc.ExchangeAsync(part with { State = LineState.Paused }, timeout.Token)).Motor);
            await plc.ExchangeAsync(part, timeout.Token);
            await Task.Delay(2300, timeout.Token);
            await Assert.ThrowsAsync<IOException>(() => plc.ExchangeAsync(part, timeout.Token));
            await plc.ExchangeAsync(part with { State = LineState.Paused }, timeout.Token);
            Assert.True((await plc.ExchangeAsync(part, timeout.Token)).Motor);
            server.Kill();
            await server.WaitForExitAsync(timeout.Token);
            await Assert.ThrowsAnyAsync<Exception>(() => plc.ExchangeAsync(part, timeout.Token));
            Assert.False(timeout.IsCancellationRequested);
            Assert.True(server.Start());
            Assert.StartsWith("READY", await server.StandardOutput.ReadLineAsync().WaitAsync(timeout.Token));
            await using var reconnected = new LocalPlc();
            var paused = await reconnected.ExchangeAsync(part with { State = LineState.Paused }, timeout.Token);
            Assert.False(paused.Motor);
            Assert.False(paused.Sensor);
            var screen = new Dashboard(TimeProvider.System);
            screen.SelectRemote(true);
            screen.Receive(await reconnected.ExchangeAsync(screen.Request, timeout.Token));
            screen.Start.Execute(null);
            while (screen.State == LineState.Running)
            {
                screen.Receive(await reconnected.ExchangeAsync(screen.Request, timeout.Token));
                await Task.Delay(150, timeout.Token);
            }
            Assert.Equal(LineState.Completed, screen.State);
            Assert.Equal((7, 2, 1), (screen.Accepted, screen.Rejected, screen.Review));
            Assert.False((await reconnected.ExchangeAsync(screen.Request, timeout.Token)).Motor);
        }
        finally
        {
            if (!server.HasExited)
                server.Kill();
        }
    }
}
