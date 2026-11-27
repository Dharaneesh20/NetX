using NETX.Contracts.Ipc;

namespace NETX.Routing;

/// <summary>
/// Strictly validates incoming IPC requests before any privileged operation is executed.
/// </summary>
public static class IpcRequestValidator
{
    public const int MaxRulesPerRequest = 500;

    public static (bool IsValid, string? Error) Validate(IpcRequest? request)
    {
        if (request is null)
            return (false, "Request cannot be null.");

        if (request.Version != IpcConstants.ProtocolVersion)
            return (false, $"Unsupported IPC protocol version {request.Version}.");

        if (!Enum.IsDefined(request.Command))
            return (false, $"Unknown IPC command: {request.Command}.");

        if (request.Command == IpcCommandType.ApplyRules)
        {
            if (request.Rules is null)
                return (false, "Rules list cannot be null.");

            if (request.Rules.Count > MaxRulesPerRequest)
                return (false, $"Rule count ({request.Rules.Count}) exceeds maximum ({MaxRulesPerRequest}).");

            foreach (var rule in request.Rules)
            {
                if (string.IsNullOrWhiteSpace(rule.AppId))
                    return (false, "Every routing rule must specify a non-empty AppId.");

                if (rule.InterfaceGuid == Guid.Empty)
                    return (false, $"Rule for '{rule.AppId}' has an empty InterfaceGuid.");

                if (!Enum.IsDefined(rule.Action))
                    return (false, $"Rule for '{rule.AppId}' has an invalid Action.");

                if (!string.IsNullOrWhiteSpace(rule.ExecutablePath))
                {
                    if (!Path.IsPathFullyQualified(rule.ExecutablePath))
                        return (false, $"ExecutablePath '{rule.ExecutablePath}' must be a fully qualified path.");

                    if (rule.ExecutablePath.Contains("..", StringComparison.Ordinal))
                        return (false, $"ExecutablePath '{rule.ExecutablePath}' contains invalid traversal segments.");
                }
            }
        }

        return (true, null);
    }
}
