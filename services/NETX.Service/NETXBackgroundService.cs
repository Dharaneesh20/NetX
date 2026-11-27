using System.IO.Pipes;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NETX.Contracts.Ipc;
using NETX.Contracts.Models;
using NETX.Routing;

namespace NETX.Service;

/// <summary>
/// Privileged Windows Background Service for NETX.
/// Exposes a restricted Named-Pipe IPC endpoint for NETX.App, enforces WFP
/// ALE_AUTH_CONNECT interface pinning &amp; kill-switch, forwards redirect rules
/// to NETX.NetworkDriver when installed, and re-applies rules on adapter changes.
/// </summary>
public sealed class NETXBackgroundService : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private readonly ILogger<NETXBackgroundService> _logger;
    private readonly WfpFirewallEngine _wfp = new();
    private readonly DriverIoctlClient _driver = new();
    private readonly List<RoutingRule> _activeRules = [];
    private readonly object _stateLock = new();
    private readonly DateTime _startedAtUtc = DateTime.UtcNow;
    private bool _lastKillSwitch;
    private string? _lastError;

    public NETXBackgroundService(ILogger<NETXBackgroundService> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("NETX.Service starting (Elevated={Elevated})…", IsElevated());

        if (IsElevated())
        {
            if (!_wfp.TryOpenSession(out var wfpErr))
            {
                _lastError = wfpErr;
                _logger.LogWarning("WFP session could not be opened: {Error}", wfpErr);
            }
            else
            {
                _logger.LogInformation("WFP dynamic session opened successfully.");
            }
        }
        else
        {
            _lastError = "NETX.Service is not running elevated; WFP enforcement is inactive.";
            _logger.LogWarning("{Error}", _lastError);
        }

        NetworkChange.NetworkAddressChanged += OnNetworkChanged;
        NetworkChange.NetworkAvailabilityChanged += OnNetworkChanged;

        var pipeSecurity = CreatePipeSecurity();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var server = NamedPipeServerStreamAcl.Create(
                    IpcConstants.PipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous,
                    inBufferSize: 65536,
                    outBufferSize: 65536,
                    pipeSecurity);

                await server.WaitForConnectionAsync(stoppingToken);
                await HandleClientAsync(server, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in IPC listener loop.");
                await Task.Delay(500, stoppingToken);
            }
        }

        NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkChanged;
        _driver.ClearRules();
        _driver.Dispose();
        _wfp.ClearAllFilters();
        _wfp.Dispose();
        _logger.LogInformation("NETX.Service stopped and WFP filters cleaned up.");
    }

    private void OnNetworkChanged(object? sender, EventArgs e)
    {
        lock (_stateLock)
        {
            if (_activeRules.Count == 0 || !_wfp.IsSessionOpen) return;
            _logger.LogInformation("Network change detected; re-applying {Count} active rules.", _activeRules.Count);
            _wfp.ApplyRules(_activeRules, _lastKillSwitch);
            SyncDriverIfLoaded();
        }
    }

    private async Task HandleClientAsync(NamedPipeServerStream server, CancellationToken ct)
    {
        try
        {
            var lenBuf = new byte[4];
            await server.ReadExactlyAsync(lenBuf, ct);
            int len = BitConverter.ToInt32(lenBuf, 0);
            if (len <= 0 || len > 4 * 1024 * 1024)
            {
                await WriteResponseAsync(server, new IpcResponse { Success = false, ErrorMessage = "Invalid message length." }, ct);
                return;
            }

            var reqBuf = new byte[len];
            await server.ReadExactlyAsync(reqBuf, ct);
            var request = JsonSerializer.Deserialize<IpcRequest>(reqBuf, JsonOpts);
            var response = ProcessRequest(request);
            await WriteResponseAsync(server, response, ct);
        }
        catch (Exception ex) when (ex is IOException or JsonException or EndOfStreamException)
        {
            _logger.LogDebug(ex, "Client disconnected or sent malformed IPC message.");
        }
    }

    private IpcResponse ProcessRequest(IpcRequest? request)
    {
        var (isValid, validationError) = IpcRequestValidator.Validate(request);
        if (!isValid || request is null)
        {
            return new IpcResponse
            {
                RequestId = request?.RequestId ?? string.Empty,
                Success = false,
                ErrorMessage = validationError
            };
        }

        switch (request.Command)
        {
            case IpcCommandType.Ping:
            case IpcCommandType.GetStatus:
                return new IpcResponse
                {
                    RequestId = request.RequestId,
                    Success = true,
                    Status = BuildStatus()
                };

            case IpcCommandType.GetActiveRules:
                lock (_stateLock)
                {
                    return new IpcResponse
                    {
                        RequestId = request.RequestId,
                        Success = true,
                        ActiveRules = [.. _activeRules],
                        Status = BuildStatus()
                    };
                }

            case IpcCommandType.ValidateRules:
                return new IpcResponse
                {
                    RequestId = request.RequestId,
                    Success = true,
                    Status = BuildStatus()
                };

            case IpcCommandType.ApplyRules:
                return ApplyRulesInternal(request);

            case IpcCommandType.ClearRules:
                lock (_stateLock)
                {
                    _wfp.ClearAllFilters();
                    _activeRules.Clear();
                    return new IpcResponse
                    {
                        RequestId = request.RequestId,
                        Success = true,
                        Status = BuildStatus()
                    };
                }

            default:
                return new IpcResponse
                {
                    RequestId = request.RequestId,
                    Success = false,
                    ErrorMessage = "Unsupported command."
                };
        }
    }

    private IpcResponse ApplyRulesInternal(IpcRequest request)
    {
        if (!_wfp.IsSessionOpen)
        {
            return new IpcResponse
            {
                RequestId = request.RequestId,
                Success = false,
                ErrorMessage = _lastError ?? "WFP session is not open (NETX.Service requires administrator/LocalSystem privileges).",
                Status = BuildStatus()
            };
        }

        lock (_stateLock)
        {
            var (success, warnings, error) = _wfp.ApplyRules(request.Rules, request.EnableKillSwitch);
            if (!success)
            {
                _lastError = error;
                return new IpcResponse
                {
                    RequestId = request.RequestId,
                    Success = false,
                    ErrorMessage = error,
                    Warnings = warnings,
                    Status = BuildStatus()
                };
            }

            _activeRules.Clear();
            _activeRules.AddRange(request.Rules);
            _lastKillSwitch = request.EnableKillSwitch;
            _lastError = null;
            SyncDriverIfLoaded();

            return new IpcResponse
            {
                RequestId = request.RequestId,
                Success = true,
                Warnings = warnings,
                ActiveRules = [.. _activeRules],
                Status = BuildStatus()
            };
        }
    }

    private void SyncDriverIfLoaded()
    {
        if (!_driver.IsDriverAvailable) return;
        var map = new Dictionary<Guid, (ulong Luid, IPAddress? Ipv4, IPAddress? Ipv6)>();
        foreach (var nic in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
        {
            if (!Guid.TryParse(nic.Id, out var g)) continue;
            var props = nic.GetIPProperties();
            var v4 = props.UnicastAddresses.FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork)?.Address;
            var v6 = props.UnicastAddresses.FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetworkV6)?.Address;
            map[g] = (0, v4, v6);
        }
        _driver.TrySyncRules(_activeRules, map);
    }

    private ServiceStatusDto BuildStatus()
    {
        lock (_stateLock)
        {
            return new ServiceStatusDto
            {
                IsRunning = true,
                IsElevated = IsElevated(),
                WfpSessionActive = _wfp.IsSessionOpen,
                KernelDriverLoaded = _driver.IsDriverAvailable,
                ActiveRuleCount = _activeRules.Count,
                ActiveWfpFilterCount = _wfp.ActiveFilterCount,
                StartedAtUtc = _startedAtUtc,
                LastError = _lastError
            };
        }
    }

    private static async Task WriteResponseAsync(NamedPipeServerStream server, IpcResponse response, CancellationToken ct)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(response, JsonOpts);
        var lenBuf = BitConverter.GetBytes(payload.Length);
        await server.WriteAsync(lenBuf, ct);
        await server.WriteAsync(payload, ct);
        await server.FlushAsync(ct);
    }

    private static PipeSecurity CreatePipeSecurity()
    {
        var ps = new PipeSecurity();
        ps.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            PipeAccessRights.FullControl,
            AccessControlType.Allow));
        ps.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            PipeAccessRights.FullControl,
            AccessControlType.Allow));
        // Allow interactive authenticated local users (NETX.App running asInvoker)
        ps.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null),
            PipeAccessRights.ReadWrite,
            AccessControlType.Allow));
        return ps;
    }

    private static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }
}
