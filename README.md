# NETX – Windows 11 Application-Level Multi-Network Routing Manager

NETX is a native Windows 11 (WinUI 3 + .NET 10) desktop application designed to assign individual applications to specific network interfaces.

## Prerequisites

- Windows 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`10.0.404` or later)
- Visual Studio 2022/2026 or `dotnet` CLI with Windows App SDK 2.7.0 NuGet packages

## Building & Testing

```powershell
# Build entire solution (x64)
dotnet build NETX.sln -c Debug -p:Platform=x64

# Run unit tests
dotnet test tests\NETX.UnitTests\NETX.UnitTests.csproj -c Debug
```

## Documentation

- [Architecture](docs/ARCHITECTURE.md)
- [Networking Feasibility](docs/NETWORKING.md)
