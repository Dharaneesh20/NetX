# NETX Packaging & Release Guide (0.4.0)

## Standalone Windows Installer (WiX Toolset)
NETX uses **WiX Toolset** (`installer/NETX.Installer/Package.wxs`) to build a per-machine Windows 11 x64 MSI (`NETX-0.4.0-x64.msi`).

### What the Installer Does
- Installs `NETX.App` to `C:\Program Files\NETX\App\` (runs as standard user `asInvoker`).
- Installs `NETX.Service` to `C:\Program Files\NETX\Service\` and registers `NETXService` (`LocalSystem`, auto-start).
- Creates Start Menu and Desktop shortcuts for `NETX`.
- Preserves `%LOCALAPPDATA%\NETX\netx.db` on upgrade/uninstall.
- Stops and removes `NETXService` cleanly on uninstall.
- Does **not** bundle any unsigned kernel driver and does **not** alter Windows Firewall or routing tables.

### Building the Release Package & MSI
```powershell
powershell -ExecutionPolicy Bypass -File scripts\package-release.ps1 -Version "0.4.0"
```
Outputs in `artifacts\`:
- `NETX-0.4.0-x64.msi` + `NETX-0.4.0-x64.msi.sha256`
- `NETX-0.4.0-win-x64.zip` + `NETX-0.4.0-win-x64.zip.sha256`

### Installing & Uninstalling
- **Install**: Double-click `NETX-0.4.0-x64.msi` (or `msiexec /i NETX-0.4.0-x64.msi`) and approve UAC for service registration.
- **Uninstall**: Windows Settings → Apps → Installed apps → **NETX Network Router** → Uninstall (or `msiexec /x NETX-0.4.0-x64.msi`).
