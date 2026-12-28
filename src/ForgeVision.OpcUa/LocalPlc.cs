using ForgeVision.Core;
using Workstation.ServiceModel.Ua;
using Workstation.ServiceModel.Ua.Channels;

namespace ForgeVision.OpcUa;

public sealed class LocalPlc : IPlc
{
    private readonly ClientSessionChannel channel = new(
        new ApplicationDescription
        {
            ApplicationName = "ForgeVision",
            ApplicationUri = $"urn:{Environment.MachineName}:ForgeVision",
            ApplicationType = ApplicationType.Client
        }, null, new AnonymousIdentity(), "opc.tcp://127.0.0.1:4840/forgevision/", SecurityPolicyUris.None);
    private bool opened;

    public async Task<PlcSample> ExchangeAsync(PlcRequest request, CancellationToken cancellation)
    {
        if (!opened)
        {
            await channel.OpenAsync().WaitAsync(TimeSpan.FromSeconds(5), cancellation);
            opened = true;
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(TimeSpan.FromMilliseconds(1500));
        var call = await channel.CallAsync(new CallRequest
        {
            MethodsToCall = [new CallMethodRequest
            {
                ObjectId = NodeId.Parse("ns=2;s=Line"),
                MethodId = NodeId.Parse("ns=2;s=Exchange"),
                InputArguments = [new Variant(request.State.ToString()), new Variant(request.Token)]
            }]
        }, limit.Token).WaitAsync(limit.Token);
        if (call.Results is not [ { } result ] || !StatusCode.IsGood(result.StatusCode) ||
            result.OutputArguments is not [ { Value: true } ])
            throw new IOException("PLC command rejected.");

        var segments = request.Token.Split("/sort:", 2);
        var expectedRoute = segments.Length == 2 ? segments[0].Split('/')[0] + "/" + segments[1] : "";
        string[] names = ["Token", "Motor", "Sensor", "Progress", "Route"];
        var response = await channel.ReadAsync(new ReadRequest
        {
            NodesToRead = names.Select(name => new ReadValueId
            {
                NodeId = NodeId.Parse("ns=2;s=" + name), AttributeId = AttributeIds.Value
            }).ToArray()
        }, limit.Token).WaitAsync(limit.Token);
        var values = response.Results;
        if (values is not [ { } id, { } drive, { } trigger, { } travel, { } route ] || values.Any(v => !StatusCode.IsGood(v!.StatusCode)) ||
            route.Value is not string destination || destination != expectedRoute ||
            id.Value is not string key || key != request.Token ||
            drive.Value is not bool motor || trigger.Value is not bool sensor ||
            travel.Value is not double position || !double.IsFinite(position) || position is < 0 or > 1 ||
            (request.State == LineState.Running ? motor == sensor : motor || sensor) ||
            sensor != (position == 1))
            throw new IOException("Invalid or stale PLC sample.");
        return new(request, motor, sensor, position);
    }

    public async ValueTask DisposeAsync()
    {
        try { await channel.AbortAsync().WaitAsync(TimeSpan.FromSeconds(1)); }
        catch (Exception) { /* A disconnected channel may already be closed. */ }
    }
}
