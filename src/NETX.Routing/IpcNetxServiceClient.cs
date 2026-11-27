using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using NETX.Contracts.Ipc;
using NETX.Contracts.Models;
using NETX.Contracts.Services;

namespace NETX.Routing;

/// <summary>
/// Named-pipe IPC client for communicating with NETX.Service.
/// </summary>
public sealed class IpcNetxServiceClient : INetxServiceClient
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly string _pipeName;

    public bool IsConnected { get; private set; }

    public IpcNetxServiceClient(string pipeName = IpcConstants.PipeName)
    {
        _pipeName = pipeName;
    }

    public async Task<ServiceStatusDto?> GetStatusAsync(CancellationToken ct = default)
    {
        var resp = await SendAsync(new IpcRequest { Command = IpcCommandType.GetStatus }, ct);
        return resp.Success ? resp.Status : null;
    }

    public Task<IpcResponse> ApplyRulesAsync(IEnumerable<RoutingRule> rules, bool enableKillSwitch, CancellationToken ct = default)
        => SendAsync(new IpcRequest
        {
            Command = IpcCommandType.ApplyRules,
            Rules = rules.ToList(),
            EnableKillSwitch = enableKillSwitch
        }, ct);

    public Task<IpcResponse> ClearRulesAsync(CancellationToken ct = default)
        => SendAsync(new IpcRequest { Command = IpcCommandType.ClearRules }, ct);

    public async Task<IReadOnlyList<RoutingRule>> GetActiveRulesAsync(CancellationToken ct = default)
    {
        var resp = await SendAsync(new IpcRequest { Command = IpcCommandType.GetActiveRules }, ct);
        return resp.Success ? resp.ActiveRules : [];
    }

    private async Task<IpcResponse> SendAsync(IpcRequest request, CancellationToken ct)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(3));

            await client.ConnectAsync(timeoutCts.Token);
            IsConnected = true;

            var payload = JsonSerializer.SerializeToUtf8Bytes(request, JsonOpts);
            var lenBytes = BitConverter.GetBytes(payload.Length);
            await client.WriteAsync(lenBytes, timeoutCts.Token);
            await client.WriteAsync(payload, timeoutCts.Token);
            await client.FlushAsync(timeoutCts.Token);

            var respLenBuf = new byte[4];
            await client.ReadExactlyAsync(respLenBuf, timeoutCts.Token);
            int respLen = BitConverter.ToInt32(respLenBuf, 0);
            if (respLen <= 0 || respLen > 4 * 1024 * 1024)
            {
                return new IpcResponse { RequestId = request.RequestId, Success = false, ErrorMessage = "Invalid IPC response length." };
            }

            var respBuf = new byte[respLen];
            await client.ReadExactlyAsync(respBuf, timeoutCts.Token);
            return JsonSerializer.Deserialize<IpcResponse>(respBuf, JsonOpts)
                ?? new IpcResponse { RequestId = request.RequestId, Success = false, ErrorMessage = "Empty IPC response." };
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or OperationCanceledException)
        {
            IsConnected = false;
            return new IpcResponse
            {
                RequestId = request.RequestId,
                Success = false,
                ErrorMessage = $"NETX.Service is not reachable ({ex.Message})."
            };
        }
    }
}
