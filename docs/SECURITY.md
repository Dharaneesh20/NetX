# NETX Security Architecture

## 1. Privilege Separation
- **`NETX.App` (WinUI 3 UI)**: Runs with `requestedExecutionLevel level="asInvoker"` (standard user). It never requests UAC elevation and never executes privileged networking commands directly.
- **`NETX.Service` (Windows Background Service)**: Runs as `LocalSystem` (or an Administrator-privileged service account) solely to open a dynamic WFP session (`FwpmEngineOpen0`) and manage NETX-owned filters.

## 2. Named-Pipe IPC Security
- **Pipe Name**: `NETX.Service.Ipc.v1`
- **Access Control (`PipeSecurity`)**:
  - `LocalSystem`: `FullControl`
  - `BuiltinAdministrators`: `FullControl`
  - `AuthenticatedUserSid`: `ReadWrite` (allows the local interactive user running `NETX.App` to communicate without elevating the UI; anonymous/network callers are excluded).
- **Strict Request Validation (`IpcRequestValidator`)**:
  - Enforces protocol version (`1`), known `IpcCommandType` enum values, bounded rule count (`<= 500`), non-empty `AppId` and `InterfaceGuid`, and fully qualified `ExecutablePath` without `..` traversal segments.
  - Arbitrary shell commands are never accepted or executed.

## 3. Fail-Safe WFP Session & Rollback
- `WfpFirewallEngine` opens its WFP session with `FWPM_SESSION_FLAG_DYNAMIC`. If `NETX.Service` terminates or crashes, Windows automatically purges all NETX WFP filters so the host cannot be left without network connectivity.
- Rule updates run inside `FwpmTransactionBegin0` / `FwpmTransactionCommit0` with `FwpmTransactionAbort0` rollback on any failure.
- Windows Defender Firewall is never disabled.

## 4. Driver Signing Compliance
- If a future phase adds `native/NETX.NetworkDriver` (WFP `ALE_BIND_REDIRECT` kernel callout), it must be signed with an EV Code Signing Certificate and Microsoft Hardware Dev Center attestation signing for Windows 11 x64 Secure Boot.
