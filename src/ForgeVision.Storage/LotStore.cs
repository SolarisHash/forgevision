using ForgeVision.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ForgeVision.Storage;

public sealed class Lot
{
    public Guid Id { get; init; }
    public int Quantity { get; init; }
    public DateTime StartedUtc { get; init; }
    public required string Source { get; init; }
    public required string State { get; set; }
    public LotTiming? Timing { get; set; }
    public List<Reading> Readings { get; } = [];
}

public sealed class LotTiming
{
    public Guid LotId { get; init; }
    public long RunningTicks { get; set; }
    public long PausedTicks { get; set; }
    public int PauseCount { get; set; }
    public long IdealCycleTicks { get; init; }
}

public sealed record Reading(Guid LotId, int Number, DateTime DetectedUtc,
    string Decision, string Reason, long DurationTicks)
{
    public double DurationMs => TimeSpan.FromTicks(DurationTicks).TotalMilliseconds;
}

internal sealed class HistoryContext(string connection) : DbContext
{
    public DbSet<Lot> Lots => Set<Lot>();

    protected override void OnConfiguring(DbContextOptionsBuilder options) =>
        options.UseSqlite(connection);

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<LotTiming>().ToTable("LotTimings").HasKey(t => t.LotId);
        model.Entity<Lot>().HasOne(l => l.Timing).WithOne().HasForeignKey<LotTiming>(t => t.LotId);
        model.Entity<EquipmentSample>().ToTable("EquipmentSamples").HasKey(s => new { s.LotId, s.Number });
        model.Entity<EquipmentSample>().HasOne<Lot>().WithMany().HasForeignKey(s => s.LotId);
        model.Entity<Lot>().HasIndex(l => l.StartedUtc);
        model.Entity<Lot>().HasMany(l => l.Readings).WithOne().HasForeignKey(r => r.LotId);
        model.Entity<Reading>().HasKey(r => new { r.LotId, r.Number });
    }
}

/// <summary>One desktop session per database. Dispose after all background work completes.</summary>
public sealed class LotStore : ILotWriter, IDisposable
{
    private readonly FileStream lease;
    private readonly string connection;

    public LotStore(string path)
    {
        path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        connection = new SqliteConnectionStringBuilder
        {
            DataSource = path, Pooling = false, DefaultTimeout = 5
        }.ToString();
        lease = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        try
        {
            using var db = new HistoryContext(connection);
            db.Database.EnsureCreated();
            // EnsureCreated skips existing databases. Older lots deliberately have no timing row.
            db.Database.ExecuteSqlRaw("""
                CREATE TABLE IF NOT EXISTS "LotTimings" (
                    "LotId" TEXT PRIMARY KEY NOT NULL REFERENCES "Lots" ("Id") ON DELETE CASCADE,
                    "RunningTicks" INTEGER NOT NULL,
                    "PausedTicks" INTEGER NOT NULL,
                    "PauseCount" INTEGER NOT NULL,
                    "IdealCycleTicks" INTEGER NOT NULL
                )
                """);
            db.Database.ExecuteSqlRaw("""
                CREATE TABLE IF NOT EXISTS "EquipmentSamples" (
                    "LotId" TEXT NOT NULL REFERENCES "Lots" ("Id") ON DELETE CASCADE,
                    "Number" INTEGER NOT NULL,
                    "ObservedUtc" TEXT NOT NULL,
                    "Scenario" INTEGER NOT NULL,
                    "TemperatureC" REAL, "VibrationMmS" REAL, "PowerKw" REAL,
                    "Score" REAL, "Health" INTEGER,
                    "Suspect" INTEGER NOT NULL, "Alarm" INTEGER NOT NULL, "Incident" INTEGER NOT NULL,
                    PRIMARY KEY ("LotId", "Number")
                )
                """);
            Recovered = db.Lots.Where(l => l.State == "Running" || l.State == "Paused")
                .ExecuteUpdate(u => u.SetProperty(l => l.State, "Interrupted"));
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    public int Recovered { get; }

    public void Save(LotSnapshot snapshot)
    {
        ObjectDisposedException.ThrowIf(lease.SafeFileHandle.IsClosed, this);
        using var db = new HistoryContext(connection);
        var lot = db.Lots.Include(l => l.Timing).Include(l => l.Readings).SingleOrDefault(l => l.Id == snapshot.Id);
        if (lot is null)
        {
            lot = new Lot
            {
                Id = snapshot.Id, StartedUtc = snapshot.StartedUtc.UtcDateTime,
                Quantity = snapshot.Quantity, Source = snapshot.Source, State = "Running"
            };
            db.Lots.Add(lot);
        }

        if (lot.Quantity != snapshot.Quantity || lot.Source != snapshot.Source ||
            lot.StartedUtc != snapshot.StartedUtc.UtcDateTime ||
            snapshot.Results.Count < lot.Readings.Count || snapshot.Results.Count > lot.Quantity ||
            (snapshot.State == LineState.Completed && snapshot.Results.Count != lot.Quantity) ||
            (lot.State is "Interrupted" or "Completed" or "Stopped" && (
                lot.State != snapshot.State.ToString() || lot.Readings.Count != snapshot.Results.Count)))
            throw new InvalidOperationException("Incompatible or stale lot checkpoint.");

        var saved = lot.Readings.OrderBy(r => r.Number).ToArray();
        for (int i = 0; i < snapshot.Results.Count; i++)
        {
            var result = snapshot.Results[i];
            var part = result.Part;
            var row = new Reading(part.LotId, part.Number, part.DetectedUtc.UtcDateTime,
                result.Decision.ToString(), result.Reason, result.Duration.Ticks);
            if (part.LotId != lot.Id || part.Number != i + 1)
                throw new InvalidOperationException("Inspection identity or content changed.");
            if (i >= saved.Length)
                lot.Readings.Add(row);
            else if (saved[i] != row)
            {
                var old = saved[i];
                // A manual disposition may only append the operator's choice to the last held reading.
                if (lot.State != "Paused" || snapshot.State != LineState.Paused ||
                    i != saved.Length - 1 || saved.Length != snapshot.Results.Count ||
                    old.Decision != "Review" || !old.Reason.StartsWith(Sorting.Pending, StringComparison.Ordinal) ||
                    old.Reason.Contains(" | Operator:", StringComparison.Ordinal) || !Enum.IsDefined(result.Decision) ||
                    row != (old with { Decision = row.Decision, Reason = Sorting.Resolve(old.Reason, result.Decision) }))
                    throw new InvalidOperationException("Inspection content changed.");
                db.Entry(old).CurrentValues.SetValues(row);
            }
        }
        if (snapshot.Timing is { } time)
        {
            var stored = lot.Timing ??= new LotTiming { LotId = lot.Id, IdealCycleTicks = time.IdealCycleTicks };
            if (time.IdealCycleTicks <= 0 || time.IdealCycleTicks != stored.IdealCycleTicks ||
                time.RunningTicks < stored.RunningTicks || time.PausedTicks < stored.PausedTicks ||
                time.PauseCount < stored.PauseCount ||
                (lot.State is "Stopped" or "Completed" && (time.RunningTicks != stored.RunningTicks ||
                    time.PausedTicks != stored.PausedTicks || time.PauseCount != stored.PauseCount)))
                throw new InvalidOperationException("Incompatible or stale timing checkpoint.");
            stored.RunningTicks = time.RunningTicks;
            stored.PausedTicks = time.PausedTicks;
            stored.PauseCount = time.PauseCount;
        }
        else if (lot.Timing != null)
            throw new InvalidOperationException("Missing timing checkpoint.");
        if (snapshot.Equipment is { } samples)
        {
            var history = db.Set<EquipmentSample>();
            var prior = history.Where(s => s.LotId == snapshot.Id).OrderBy(s => s.Number).ToArray();
            if (samples.Count != snapshot.Results.Count || prior.Length != saved.Length)
                throw new InvalidOperationException("Equipment and part counts disagree.");
            for (int i = 0; i < samples.Count; i++)
            {
                var sample = samples[i];
                if (sample.LotId != lot.Id || sample.Number != i + 1 || sample.Scenario != samples[0].Scenario ||
                    (i < prior.Length && prior[i] != sample))
                    throw new InvalidOperationException("Invalid equipment history.");
                if (i >= prior.Length)
                    history.Add(sample);
            }
        }
        lot.State = snapshot.State.ToString();
        db.SaveChanges();
    }

    public List<Lot> History()
    {
        using var db = new HistoryContext(connection);
        return db.Lots.AsNoTracking().Include(l => l.Timing).Include(l => l.Readings.OrderBy(r => r.Number))
            .OrderByDescending(l => l.StartedUtc).ThenBy(l => l.Id).ToList();
    }

    public List<EquipmentSample> Incidents()
    {
        using var db = new HistoryContext(connection);
        return db.Set<EquipmentSample>().AsNoTracking().Where(s => s.Incident)
            .OrderByDescending(s => s.ObservedUtc).ThenBy(s => s.LotId).ToList();
    }

    public List<EquipmentSample> EquipmentHistory(Guid lotId)
    {
        using var db = new HistoryContext(connection);
        return db.Set<EquipmentSample>().AsNoTracking().Where(s => s.LotId == lotId)
            .OrderBy(s => s.Number).ToList();
    }

    public void Dispose() => lease.Dispose();
}
