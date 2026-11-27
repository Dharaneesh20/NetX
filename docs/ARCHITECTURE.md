# NETX Architecture

NETX is a modular Windows 11 desktop application for application-level multi-network routing.

## Solution Structure

- `src/NETX.Contracts` — Shared domain models (`NetworkInterface`, `AppEntry`, `Preset`, `RoutingRule`, `NetworkStats`) and service interfaces.
- `src/NETX.Core` — Shared core utilities and constants.
- `src/NETX.Network` — Network adapter discovery (`WindowsNetworkDiscoveryService`) using .NET `NetworkInterface` and IP statistics.
- `src/NETX.ApplicationDiscovery` — Installed application discovery (`WindowsAppDiscoveryService`) scanning Registry Uninstall keys, Start Menu shortcuts, running processes, and extracting cached PNG icons.
- `src/NETX.Storage` — SQLite + Dapper persistence (`SqlitePresetRepository`) with schema migrations and built-in preset seeding.
- `src/NETX.Routing` — Routing engine abstraction (`UserModeRoutingEngine`) with capability reporting and phased WFP architecture.
- `src/NETX.App` — WinUI 3 / Windows App SDK 2.7 desktop UI with Fluent Design, Mica/Acrylic backdrop, MVVM (`CommunityToolkit.Mvvm`), and DI (`Microsoft.Extensions.Hosting`).
- `services/NETX.Service` — Privileged Windows Background Service skeleton for future WFP ALE bind-redirect enforcement via IPC.
- `tests/NETX.UnitTests` — xUnit test suite covering persistence, adapter discovery, app deduplication, and routing capabilities.

## Security Boundary

The WinUI 3 desktop app (`NETX.App`) runs with `asInvoker` (standard user privileges). Privileged networking operations (WFP engine session, ALE bind-redirect filters) are isolated to `NETX.Service`.
