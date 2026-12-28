namespace ForgeVision.Core;

public sealed record LotSnapshot(Guid Id, int Quantity, DateTimeOffset StartedUtc,
    LineState State, string Source, IReadOnlyList<Inspection> Results, CycleTiming? Timing = null,
    IReadOnlyList<EquipmentSample>? Equipment = null);

public interface ILotWriter
{
    void Save(LotSnapshot snapshot);
}
