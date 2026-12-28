namespace ForgeVision.Core;

public sealed record PlcRequest(LineState State, string Token);
public sealed record PlcSample(PlcRequest Request, bool Motor, bool Sensor, double Progress);

public interface IPlc : IAsyncDisposable
{
    Task<PlcSample> ExchangeAsync(PlcRequest request, CancellationToken cancellation);
}
