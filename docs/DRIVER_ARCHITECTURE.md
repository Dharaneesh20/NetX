# NETX Native WFP Callout Driver Architecture (Phase 2 Roadmap)

## Why a Kernel-Mode Driver Is Required for Transparent Redirection
User-mode WFP (`fwpuclnt.dll`) can **filter** traffic (`FWPM_LAYER_ALE_AUTH_CONNECT_V4/_V6`), but cannot rewrite a socket's bound source IP or target interface when an application calls `connect()` without binding to a specific local IP.

Transparent per-application interface selection requires a **WFP Callout Driver** (`NETX.NetworkDriver.sys`) using:
- `FWPM_LAYER_ALE_BIND_REDIRECT_V4` and `FWPM_LAYER_ALE_BIND_REDIRECT_V6`
- `FwpsCalloutRegister3` + `FwpsRedirectHandleCreate0`
- `classifyFn` modifying `FWPS_BIND_REQUEST0->localAddressAndPort` to the assigned interface's IPv4/IPv6 unicast address.

## WDK & Signing Requirements
1. **Toolchain**: Visual Studio 2022/2026 + Windows Driver Kit (WDK) for Windows 11 (`10.0.26100+`), Spectre-mitigated libraries.
2. **Code Signing**:
   - Production Windows 11 x64 with Secure Boot requires an **EV Code Signing Certificate** and **Microsoft Hardware Dev Center Attestation Signing** (WHQL/HLK).
   - Development/testing may use a test-signed `.cat`/`.sys` only in an isolated VM with `bcdedit /set testsigning on`.
   - NETX **never** bypasses driver-signing enforcement or disables Secure Boot / DSE.
3. **Isolation**: All kernel code must remain isolated under `native/NETX.NetworkDriver/` and communicate only via a restricted `IOCTL` device interface opened by `NETX.Service` (`LocalSystem`).
