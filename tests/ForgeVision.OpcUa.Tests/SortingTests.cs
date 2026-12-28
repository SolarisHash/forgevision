using System.Diagnostics;
using ForgeVision.Core;
using ForgeVision.Presentation;
using ForgeVision.Storage;
using ForgeVision.Vision;
using Xunit;

namespace ForgeVision.OpcUa.Tests;

public partial class EndpointTests
{
    private sealed class SortingFact : FactAttribute
    {
        public SortingFact()
        {
            foreach (var name in new[] { "FORGEVISION_PYTHON", "FORGEVISION_MODEL", "FORGEVISION_NUTS" })
                if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(name)))
                    Skip = $"Set {name} for the live batch test.";
        }
    }

    [SortingFact]
    public async Task SensorToOnnxToBinsAndDurableOperatorDecision()
    {
        string Env(string key) => Environment.GetEnvironmentVariable("FORGEVISION_" + key)!;
        var script = Path.GetFullPath("../../../../../simulator/plc.py", AppContext.BaseDirectory);
        var root = Path.Combine(Env("NUTS"), "test");
        using var batch = new ImageBatch(Env("MODEL"), new[]
        {
            Path.Combine(root, "good", "001.png"), Path.Combine(root, "bent", "000.png"),
            Path.Combine(root, "good", "006.png")
        });
        var folder = Directory.CreateTempSubdirectory("forgevision-");
        var db = Path.Combine(folder.FullName, "test.db");
        using var server = Process.Start(new ProcessStartInfo(Env("PYTHON"))
        {
            ArgumentList = { script }, UseShellExecute = false, RedirectStandardOutput = true
        })!;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            Assert.StartsWith("READY", await server.StandardOutput.ReadLineAsync().WaitAsync(timeout.Token));
            await using var plc = new LocalPlc();
            var screen = new Dashboard(TimeProvider.System);
            screen.Configure(batch);
            screen.SelectRemote(true);
            async Task Tick()
            {
                screen.Receive(await plc.ExchangeAsync(screen.Request, timeout.Token));
                await Task.Delay(150, timeout.Token);
            }
            using (var storage = new LotStore(db))
            {
                screen.Checkpoint += storage.Save;
                await Tick();
                screen.Start.Execute(null);
                while (screen.State == LineState.Running)
                    await Tick();
                Assert.True(screen.NeedsReview);
                Assert.Equal((1, 1, 1), (screen.Accepted, screen.Rejected, screen.Review));
                Assert.EndsWith("/sort:3:Hold", screen.Request.Token);
                await Tick();
                Assert.NotEmpty(screen.Preview!);
                screen.RejectPart.Execute(null);
                Assert.EndsWith("/sort:3:Reject", screen.Request.Token);
                await Tick();
                screen.Resume.Execute(null);
                await Tick();
                Assert.Equal(LineState.Completed, screen.State);
            }
            using var reopened = new LotStore(db);
            var lot = Assert.Single(reopened.History());
            Assert.Equal("OPC-UA/ONNX-metal-nut-v1", lot.Source);
            Assert.Equal(new[] { "Reject", "Accept", "Reject" }, lot.Readings.Select(r => r.Decision));
            var csv = LotCsv.Render(lot);
            Assert.Contains("006.png | score=", csv);
            Assert.Contains("Operator: Reject", csv);
        }
        finally
        {
            if (!server.HasExited)
                server.Kill();
            folder.Delete(true);
        }
    }
}
