# NETX Networking Feasibility & Routing Architecture

## 1. Environment Baseline (Inspected)
- **OS**: Windows 11 x64
- **Available Adapters**:
  - `Ethernet` (`Intel(R) Ethernet Controller (3) I225-V`, `ifIndex 19`): **Up** (1 Gbps)
  - `Wi-Fi` (`Intel(R) Wi-Fi 6E AX211 160MHz`, `ifIndex 25`): **Disconnected**
  - `VMware Network Adapter VMnet1` (`ifIndex 23`), `VMnet8` (`ifIndex 20`): **Up** (local virtual)
  - `Tailscale` (`ifIndex 7`): **Up**
- **Packet Capture Tooling**: `PktMon.exe` (`C:\Windows\system32\PktMon.exe`) is available natively.
- **Privilege Context**: `NETX.App` runs un-elevated (`asInvoker`).

## 2. Windows Filtering Platform (WFP) Feasibility Findings

### What User-Mode WFP (`fwpuclnt.dll`) CAN Do (No Kernel Driver)
1. **Application Identification**: `FwpmGetAppIdFromFileName0` resolves an executable path to a `FWP_BYTE_BLOB` (`FWPM_CONDITION_ALE_APP_ID`).
2. **Per-App Interface Pinning / Kill Switch**: Using `FWPM_LAYER_ALE_AUTH_CONNECT_V4` and `FWPM_LAYER_ALE_AUTH_CONNECT_V6` inside an elevated `NETX.Service` session (`FWPM_SESSION_FLAG_DYNAMIC`), NETX can:
   - **Permit** outbound connections for `AppId` when `FWPM_CONDITION_IP_LOCAL_INTERFACE` matches the assigned adapter's `NET_LUID`.
   - **Block** (`FWP_ACTION_BLOCK`) outbound connections for `AppId` on all other interfaces (true per-application kill switch preventing traffic leakage).
3. **Automatic Cleanup**: Dynamic WFP sessions (`FWPM_SESSION_FLAG_DYNAMIC`) automatically remove all NETX-owned filters if `NETX.Service` stops or crashes, preventing permanent connectivity loss.

### What User-Mode WFP CANNOT Do Alone
- **Transparent Socket Source-IP / Interface Redirection**:
  - `FWPM_LAYER_ALE_BIND_REDIRECT_V4` / `_V6` and `FWPM_LAYER_ALE_CONNECT_REDIRECT_V4` / `_V6` **require a kernel-mode WFP callout driver** (`FwpsCalloutRegister`, `FwpsRedirectHandleCreate0`, `classifyFn` modifying `FWPS_BIND_REQUEST.localAddressAndPort`).
  - Adding a static user-mode `FwpmFilterAdd0` rule at `ALE_AUTH_CONNECT` *filters* (allows/blocks) traffic based on the interface Windows already chose via its routing table; it does **not** rewrite the source IP of an unbound `connect()` socket.
  - Modifying global interface metrics (`SetIpInterfaceEntry`) affects *all* applications system-wide and violates per-application isolation.

### Selected Architecture (Phased, Honest & Secure)
1. **Phase 1 — Elevated User-Mode WFP Enforcement (`NETX.Service` + `fwpuclnt.dll`)**:
   - Enforces per-app interface pinning and kill-switch (`ALE_AUTH_CONNECT_V4/_V6`) via `NETX.Service`.
   - Supports user-mode `Socket.Bind(localInterfaceIp)` verification and local interface-bound proxy forwarding for proxy-capable apps without requiring a kernel driver.
2. **Phase 2 — Native Kernel Callout Driver (`native/NETX.NetworkDriver`, future signed WDK component)**:
   - Required only for transparent `ALE_BIND_REDIRECT_V4/_V6` source-IP rewriting of arbitrary non-proxy Win32 TCP/UDP/QUIC applications when Windows' default route points to a different NIC.
   - **Signing Requirement**: Windows 11 x64 with Secure Boot requires an EV Code Signing Certificate + Microsoft Hardware Dev Center attestation signing (or Test Signing mode in an isolated test VM). NETX never bypasses driver-signing enforcement.

## 3. Protocol & Edge-Case Matrix (Milestone 10.4)
| Protocol / Scenario | User-Mode WFP (`ALE_AUTH_CONNECT`) | Kernel Driver (`NETX.NetworkDriver` `ALE_BIND_REDIRECT`) | Notes |
|---|---|---|---|
| **IPv4 / IPv6** | Independent `_V4` & `_V6` filters | Independent `SOCKADDR_IN` & `SOCKADDR_IN6` rewrite | Supported |
| **TCP / UDP / QUIC** | Filtered at connect/first-datagram | Redirected at bind time | QUIC (UDP/443) covered |
| **DNS (UDP/53, TCP/53, DoH, DoT)** | Blocks app-direct DNS on wrong NIC | Redirects app-direct DNS & DoH/DoT | System `svchost.exe` DNS Client follows OS NRPT/interface DNS |
| **VPN Adapters** | Matched by `InterfaceGuid` -> `NET_LUID` | Redirected to VPN local IP when up | Re-evaluated on `NetworkAddressChanged` |
| **Existing Connections** | Not migrated | Not migrated | App restart or new socket required |
| **Helper Processes** | Matched by each helper's `ExecutablePath` | Matched by `FWPS_METADATA_FIELD_PROCESS_PATH` | Process grouping maps helpers |

## 4. Live Routing Validation Procedure (Milestone 11)
To verify in a clean Windows 11 x64 environment with **both** Ethernet and Wi-Fi connected to the internet and **elevated** privileges:
1. Install `NETX-0.4.0-x64.msi` (or start `NETX.Service` as `LocalSystem`).
2. Start capture: `pktmon start --etw -p Microsoft-Windows-TCPIP -f netx_poc.etl`
3. Assign `chrome.exe` → Ethernet, `firefox.exe` → Wi-Fi; browse simultaneously in both.
4. Stop capture: `pktmon stop` and inspect source IPs / interface indexes with `pktmon etl2txt netx_poc.etl`.
5. Test adapter disconnect/reconnect, app restart, and `NETXService` restart.
