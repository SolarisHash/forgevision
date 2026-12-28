using ForgeVision.Core;
using ForgeVision.Presentation;
using Microsoft.VisualBasic.FileIO;
using Xunit;

namespace ForgeVision.Storage.Tests;

public sealed class StorageTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    private LotStore Open() => new(Path.Combine(folder, "history.db"));
    private static Dashboard Connect(ILotWriter store)
    {
        var dashboard = new Dashboard(TimeProvider.System);
        dashboard.Checkpoint += store.Save;
        dashboard.Start.Execute(null);
        return dashboard;
    }

    [Fact]
    public void FullRunSurvivesRestartAndMatchesCsv()
    {
        using (var store = Open())
        {
            var dashboard = Connect(store);
            for (int i = 0; i < 10; i++)
                dashboard.Advance(TimeSpan.FromSeconds(3));
        }
        using var reopened = Open();
        Assert.Equal(0, reopened.Recovered);
        var lot = Assert.Single(reopened.History());
        Assert.Equal("Completed", lot.State);
        Assert.Equal(10, lot.Readings.Count);
        Assert.Equal(7, lot.Readings.Count(r => r.Decision == "Accept"));
        Assert.Equal(2, lot.Readings.Count(r => r.Decision == "Reject"));
        Assert.Single(lot.Readings, r => r.Decision == "Review");
        using var csv = new TextFieldParser(new StringReader(LotCsv.Render(lot)));
        csv.SetDelimiters(",");
        Assert.Equal(10, csv.ReadFields()!.Length);
        foreach (var row in lot.Readings)
        {
            var fields = csv.ReadFields()!;
            Assert.Equal(10, fields.Length);
            Assert.Equal(lot.Id.ToString(), fields[0]);
            Assert.Equal("Simulation/Scripted", fields[4]);
            Assert.Equal(row.Number.ToString(), fields[5]);
            Assert.EndsWith("Z", fields[6]);
            Assert.Equal(row.Decision, fields[7]);
            Assert.Equal(row.Reason, fields[8]);
        }
        Assert.True(csv.EndOfData);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InterruptedLotIsArchivedOnce(bool fault)
    {
        using (var store = Open())
        {
            var dashboard = Connect(store);
            if (fault)
                dashboard.Camera.Execute(null);
            else
                dashboard.Advance(TimeSpan.FromSeconds(3));
            Assert.Throws<IOException>(() => Open());
        }
        using (var reopened = Open())
        {
            Assert.Equal(1, reopened.Recovered);
            var lot = Assert.Single(reopened.History());
            Assert.Equal("Interrupted", lot.State);
            Assert.Equal(fault ? "Review" : "Accept", Assert.Single(lot.Readings).Decision);
            Connect(reopened).Stop.Execute(null);
        }
        using var final = Open();
        Assert.Equal(0, final.Recovered);
        Assert.Equal(2, final.History().Count);
        Assert.Empty(Assert.Single(final.History(), l => l.State == "Stopped").Readings);
    }

    [Fact]
    public void ReplayIsIdempotentAndConflictsCannotRewriteHistory()
    {
        using var store = Open();
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var reading = new Inspection(new(id, 1, now), Decision.Review, "Défaut, \"A\"\nB", TimeSpan.FromTicks(12345));
        var lot = new LotSnapshot(id, 2, now, LineState.Running, "Simulation", [reading]);
        store.Save(lot);
        store.Save(lot);
        Assert.Throws<InvalidOperationException>(() => store.Save(lot with { Results = [] }));
        Assert.Throws<InvalidOperationException>(() => store.Save(lot with
            { Results = [reading with { Decision = Decision.Accept }] }));
        var saved = Assert.Single(store.History());
        Assert.Single(saved.Readings);
        var csv = LotCsv.Render(saved);
        Assert.Contains("\"Défaut, \"\"A\"\"\nB\",1.2345", csv);
    }

    [Fact]
    public async Task EmptyStoppedLotExportsMetadataAndProtectsDatabase()
    {
        using var store = Open();
        Connect(store).Stop.Execute(null);
        var lot = Assert.Single(store.History());
        var path = Path.Combine(folder, "empty.csv");
        await LotCsv.ExportAsync(lot, path);
        var lines = await File.ReadAllLinesAsync(path);
        Assert.Equal(2, lines.Length);
        Assert.Equal(10, lines[1].Split(',').Length);
        Assert.Contains("Stopped", lines[1]);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            LotCsv.ExportAsync(lot, Path.Combine(folder, "history.db")));
        Assert.Single(store.History());
        Assert.Empty(Directory.GetFiles(folder, "*.tmp"));
    }

    [Theory]
    [InlineData(Decision.Accept)]
    [InlineData(Decision.Reject)]
    [InlineData(Decision.Review)]
    public void HeldReadingCanBeResolvedOnlyOnce(Decision decision)
    {
        using var store = Open();
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var row = new Inspection(new(id, 1, now), Decision.Review, Sorting.Pending + "ONNX | valid.png | score=1", TimeSpan.FromMilliseconds(85));
        var held = new LotSnapshot(id, 1, now, LineState.Paused, "Simulation/ONNX-metal-nut-v1", [row]);
        store.Save(held);
        var resolved = row with { Decision = decision, Reason = Sorting.Resolve(row.Reason, decision) };
        store.Save(held with { Results = [resolved] });
        store.Save(held with { Results = [resolved] });
        var forged = resolved with { Decision = Decision.Accept, Reason = Sorting.Resolve(resolved.Reason, Decision.Accept) };
        Assert.Throws<InvalidOperationException>(() => store.Save(held with { Results = [forged] }));
        Assert.Throws<InvalidOperationException>(() => store.Save(held));
        Assert.Equal(resolved.Reason, Assert.Single(Assert.Single(store.History()).Readings).Reason);
    }

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, true);
    }
}
