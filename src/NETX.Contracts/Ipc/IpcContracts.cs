using NETX.Contracts.Models;

namespace NETX.Contracts.Ipc;

public static class IpcConstants
{
    public const string PipeName = "NETX.Service.Ipc.v1";
    public const int ProtocolVersion = 1;
}

public enum IpcCommandType
{
    Ping = 0,
    GetStatus = 1,
    ApplyRules = 2,
    ClearRules = 3,
    GetActiveRules = 4,
    ValidateRules = 5
}

public sealed class IpcRequest
{
    public int Version { get; set; } = IpcConstants.ProtocolVersion;
    public string RequestId { get; set; } = Guid.NewGuid().ToString("N");
    public IpcCommandType Command { get; set; }
    public List<RoutingRule> Rules { get; set; } = [];
    public bool EnableKillSwitch { get; set; }
}

public sealed class IpcResponse
{
    public int Version { get; set; } = IpcConstants.ProtocolVersion;
    public string RequestId { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public ServiceStatusDto? Status { get; set; }
    public List<RoutingRule> ActiveRules { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
}

public sealed class ServiceStatusDto
{
    public bool IsRunning { get; set; }
    public bool IsElevated { get; set; }
    public bool WfpSessionActive { get; set; }
    public bool KernelDriverLoaded { get; set; }
    public int ActiveRuleCount { get; set; }
    public int ActiveWfpFilterCount { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public string? LastError { get; set; }
}
