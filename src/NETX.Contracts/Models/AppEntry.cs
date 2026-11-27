namespace NETX.Contracts.Models;

/// <summary>Represents a discovered application entry.</summary>
public class AppEntry
{
    /// <summary>Stable identifier: package family name for packaged apps, or normalized exe path hash for Win32.</summary>
    public string AppId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string? Publisher { get; init; }
    public string? ExecutablePath { get; init; }      // null for MSIX-only apps
    public string? PackageFamilyName { get; init; }   // null for plain Win32
    public string? PackageDisplayName { get; init; }
    public string? InstallLocation { get; init; }
    public AppType AppType { get; init; }
    public AppCategory Category { get; set; }
    public bool IsRunning { get; set; }
    public DateTime? LastUsed { get; set; }
    public List<int> ActiveProcessIds { get; set; } = [];
    public List<ProcessInfo> ActiveProcesses { get; set; } = [];
    public int ProcessCount => ActiveProcessIds.Count;

    // Icon is not serialised – fetched at runtime and cached separately
    public string? CachedIconPath { get; set; }

    // Network assignment (resolved at runtime)
    public Guid? AssignedInterfaceGuid { get; set; }
    public string? AssignedInterfaceDisplayName { get; set; }
    public RoutingEnforcementState RoutingState { get; set; } = RoutingEnforcementState.Unassigned;
}

public enum RoutingEnforcementState
{
    Unassigned,
    Pending,
    VerifiedEnforced,
    ServiceUnavailable,
    NetworkDisconnected,
    Failed
}

public enum AppType
{
    Win32,
    Packaged,       // MSIX / AppX
    MicrosoftStore,
    Game,
    Portable
}

public enum AppCategory
{
    Unknown,
    Browser,
    Game,
    GameLauncher,
    Communication,
    Entertainment,
    Development,
    Productivity,
    Download,
    Security,
    System,
    Other
}

/// <summary>Represents an active OS process grouped under a logical AppEntry.</summary>
public sealed record ProcessInfo(
    int Pid,
    string ProcessName,
    string? ExecutablePath,
    int ParentPid);
