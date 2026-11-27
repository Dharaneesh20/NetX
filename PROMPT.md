# PROJECT NETX – WINDOWS 11 EDITION
## Advanced Application-Level Multi-Network Routing Manager

### ROLE

Act as a principal Windows systems architect, Windows networking engineer, senior C# developer, WinUI 3 developer, UI/UX designer and security engineer.

Your responsibility is to design and develop NETX, a professional Windows 11 desktop application that allows users to assign individual applications to different physical network interfaces.

Build an actual functional Windows desktop application, not a web dashboard.

The application must have an exceptional Windows 11-native visual experience inspired by the Windows Start Menu, Windows Settings, Fluent Design, Mica and Acrylic materials.

Prioritize genuine functionality, networking correctness, performance, security and polished UI.

---

# 1. PROJECT VISION

NETX is an application-level multi-network routing manager.

It allows users to connect multiple network interfaces simultaneously and independently assign applications to different networks.

Example:

- Games → Ethernet (minimum latency preferred).
- Chrome → Ethernet.
- Download Manager → Ethernet.
- Spotify → Wi-Fi.
- Netflix → Wi-Fi.
- Discord → Wi-Fi or Ethernet, user configurable.
- Other applications → User-selected network.

All applications must work simultaneously using their assigned network interfaces.

The user must be able to create custom application-to-network assignments and save them as presets.

NETX must not simply change the Windows default gateway or interface priority.

It must provide genuine per-application network control.

Target platform: Windows 11.

Support x64 Windows systems initially. Consider ARM64 compatibility separately.

Do not implement Linux or macOS functionality.

---

# 2. TECHNOLOGY STACK

Use the following preferred technologies:

## Desktop application

- C#.
- .NET 10.
- WinUI 3.
- Windows App SDK.
- XAML.
- MVVM architecture.
- CommunityToolkit.Mvvm.
- Fluent Design.
- Windows system backdrop APIs.

## Networking

Investigate:

- Windows Filtering Platform (WFP).
- Windows IP Helper API.
- GetAdaptersAddresses.
- GetIfTable2.
- GetIpForwardTable2.
- Windows network interface APIs.
- Windows Firewall APIs.
- WFP ALE layers.
- WFP callout drivers where necessary.
- Windows network compartments and supported isolation mechanisms.

Use native C++ components only when required by Windows networking APIs or driver development.

## Database

SQLite.

## UI architecture

MVVM with separate services, repositories and networking abstractions.

Keep the UI separate from privileged networking operations.

---

# 3. CRITICAL NETWORKING FEASIBILITY REQUIREMENT

Before implementing application-level routing, investigate the actual capabilities and limitations of Windows.

This is a critical engineering requirement.

Windows IP Helper can inspect and configure network interfaces and routing tables.

Windows Filtering Platform supports application-aware filtering and connection processing.

However, filtering an application's traffic is not automatically equivalent to forcing it through a particular physical network interface.

Do not assume that adding an application-specific WFP filter automatically selects an outgoing NIC.

Research and evaluate:

1. WFP application identity and ALE filtering.
2. WFP connection redirection.
3. WFP callout drivers.
4. Per-interface routing.
5. Source address selection.
6. Windows network compartments.
7. Per-application proxy or tunnel architectures.
8. Other legitimate Windows-supported approaches.

Produce a technical feasibility report before committing to a routing architecture.

Build a minimal proof of concept that demonstrates:

Application A → Ethernet.

Application B → Wi-Fi.

Verify the actual outgoing interfaces using packet captures and connection diagnostics.

If the desired routing requires a signed kernel driver, identify that requirement early.

Never use an unreliable technique and describe it as complete application-level isolation.

If an architecture cannot provide the required functionality, explain the limitation and propose the most reliable alternative.

---

# 4. DESIGN LANGUAGE – WINDOWS 11 FLUENT GLASS

The visual design is one of the highest priorities.

NETX must look like a premium Windows 11 application.

Use Windows 11's visual language.

## Design inspiration

Take inspiration from:

- Windows 11 Start Menu.
- Windows 11 Settings.
- Windows 11 Quick Settings.
- Windows 11 File Explorer.
- Fluent Design System.

## Visual requirements

- Acrylic blur surfaces.
- Mica-inspired backgrounds.
- Translucent panels.
- Rounded corners.
- Soft shadows.
- Subtle gradients.
- Smooth transitions.
- Fluent icons.
- Modern typography.
- Native Windows controls where appropriate.
- Consistent spacing.
- Beautiful hover states.
- Smooth selection animations.

Use native Windows backdrop materials when supported.

Provide sensible fallback materials when Acrylic or Mica is unavailable.

Do not simulate the entire interface with simple transparent black rectangles.

Avoid excessive blur because it can affect readability and performance.

## Theme support

Implement:

- Dark mode.
- Light mode.
- Follow Windows theme.
- Optional accent color customization.

The application should respect Windows accessibility settings, including reduced motion where practical.

## Window design

Create:

- Modern custom title bar.
- NETX application logo.
- Sidebar navigation.
- Main content area.
- Consistent navigation transitions.
- Windows-native window behavior.

The result must look like a native Windows 11 product.

---

# 5. APPLICATION STRUCTURE

Create the following main navigation pages:

1. Dashboard.
2. Configuration.
3. Presets.
4. Monitoring.
5. Settings.

Use a modern sidebar.

The Dashboard is the default landing page.

---

# 6. DASHBOARD

The dashboard should immediately show the user's current networking situation.

## A. Connected Networks

Display all detected connected network interfaces as attractive cards.

Every network card must contain:

- Correct Windows network-type icon.
- Friendly network name.
- Connection type.
- IPv4 address.
- IPv6 address where available.
- Default gateway.
- DNS servers.
- Connection status.
- Upload speed.
- Download speed.
- Number of assigned applications.

Use appropriate Windows-style icons.

Examples:

Ethernet:
Use an Ethernet/network adapter icon.

Wi-Fi:
Use a Wi-Fi signal icon.

VPN:
Use a VPN/shield icon.

USB Tethering:
Use an appropriate USB/network icon.

Other adapters:
Use a suitable fallback icon.

Do not use random icons.

## B. Friendly Network Names

Do not make technical interface names the primary user-facing names.

Avoid displaying names such as:

- Ethernet 3
- Wi-Fi 2
- Local Area Connection
- vEthernet
- Unknown adapter

Instead, use meaningful names.

Examples:

Office Ethernet
Home Wi-Fi
College Network
Secondary LAN
USB Internet
Gaming Ethernet
VPN Connection

Allow users to rename network devices.

Keep the original interface name available in a technical details section.

Display actual IP addresses and DNS information.

Do not hardcode any network information.

## C. Active Preset

Display the currently active preset.

Examples:

Gaming Mode
Work Mode
Custom Profile

Show how many application assignments are active.

Allow switching presets directly from the dashboard.

## D. Assigned Applications

Show a compact list of applications and their assigned networks.

Example:

Chrome → Ethernet.

Steam → Ethernet.

Spotify → Wi-Fi.

Netflix → Wi-Fi.

Show actual application icons.

Provide a button to open the complete configuration page.

## E. Network Overview

Display:

- Connected networks.
- Total detected applications.
- Assigned applications.
- Unassigned applications.
- Current active preset.
- Total network activity.

Use visually attractive cards and charts.

---

# 7. APPLICATION DISCOVERY ENGINE

This is a major feature.

NETX must automatically scan the computer and discover installed applications.

Do not require users to manually add every application.

Investigate these Windows sources:

- Start Menu shortcuts.
- Common Start Menu.
- User Start Menu.
- Installed application registry entries.
- Uninstall registry keys.
- Windows Package Manager metadata where appropriate.
- MSIX and packaged applications.
- AppX package information.
- Windows Shell APIs.
- Executable metadata.
- File associations where useful.

Discover common desktop applications, games, utilities and entertainment applications.

Support:

- Win32 applications.
- Packaged applications.
- Microsoft Store applications.
- Installed games.
- Launchers.
- Portable applications where possible.

## Application identity

Every application should have:

- Stable application identifier.
- Display name.
- Executable path or package identity.
- Application icon.
- Publisher where available.
- Installation location.
- Application type.
- Running status.

## REAL APPLICATION ICONS – CRITICAL

Display the actual application logo.

Do not generate random icons.

Do not use generic browser icons for every browser.

Do not use random logos from icon libraries.

Use actual application resources through:

- Windows Shell icon extraction.
- Associated executable icons.
- Shortcut icon locations.
- Package visual assets.
- AppUserModelID.
- Windows package metadata.

Use an appropriate fallback only when an actual icon cannot be retrieved.

Cache extracted icons to avoid repeatedly extracting them.

Preserve transparency and image quality.

## Duplicate detection

Do not display the same application multiple times because it has multiple shortcuts.

Deduplicate using application identity, package identity and executable metadata.

Allow users to inspect application details.

---

# 8. APPLICATION PROCESS GROUPING

Applications such as Chrome, Edge, Firefox and modern games create multiple processes.

NETX must display the logical application as a single entry rather than showing every process separately.

For example:

Google Chrome
12 active processes.

Do not display 12 separate Chrome entries.

Investigate:

- Process executable paths.
- Process ancestry.
- Package identity.
- Application User Model IDs.
- Process creation information.
- Job objects.
- Application launch ownership.

Applications launched through NETX must have reliable process lifecycle tracking.

Where necessary, use Windows Job Objects to manage application process groups.

Be careful with unrelated helper processes and shared system services.

Do not group unrelated processes merely because they share a parent process.

Allow users to expand an application entry and inspect its active processes.

---

# 9. CONFIGURATION PAGE

This is the main application-routing workspace.

Design a clean, visually polished configuration screen.

The user should be able to assign applications to any available network interface.

## Section A: Network Selection

Display all detected interfaces.

Each selectable network item must include:

- Friendly name.
- Windows network icon.
- Network type.
- IPv4 address.
- Connection state.
- DNS information.

Allow the user to select the desired network.

Support multiple Ethernet and Wi-Fi interfaces.

Disconnected interfaces should remain visible but disabled for new active assignments unless the user is editing a saved preset.

## Section B: Application Selection

Display discovered applications.

Each application entry must show:

- Actual application logo.
- Application name.
- Publisher or category where available.
- Running status.
- Current network assignment.
- Selection checkbox.

Implement:

- Multi-select.
- Select all.
- Deselect all.
- Search.
- Category filters.
- Assigned filter.
- Unassigned filter.
- Running applications filter.
- Recently used applications filter.

## Section C: Bulk Assignment

Allow users to select multiple applications and assign them to a selected network.

Example:

Selected:

- Chrome.
- Steam.
- Epic Games Launcher.
- Download Manager.

Selected network:

Gaming Ethernet.

Action:

Assign selected applications.

Apply the operation safely and show the actual result.

Support reassignment and removal of existing rules.

## Section D: Save Configuration

After assigning applications, allow the user to:

- Save as a new preset.
- Update an existing preset.
- Apply without saving.
- Discard changes.

The user must not be forced to save every configuration as a preset.

---

# 10. PRESET MANAGEMENT

Provide built-in presets and custom presets.

The initial built-in presets should be:

## A. Gaming Preset

Purpose:

Prioritize gaming applications on the preferred low-latency network.

Suggested initial application categories:

- Steam games.
- Epic Games games.
- Riot games.
- EA games.
- Ubisoft games.
- Xbox games.
- Other installed games.

Default network:

Preferred Gaming Ethernet.

The user must be able to modify every assignment.

Important:

Do not claim that Ethernet automatically provides lower ping than Wi-Fi in every situation.

Implement network latency, jitter and packet-loss measurement where practical.

Allow users to select their preferred gaming network based on measured connection quality.

A gaming preset must not automatically divert all gaming-related traffic without user approval.

## B. Work Preset

Purpose:

Route work-related applications through a preferred stable connection.

Suggested initial applications:

- Google Chrome.
- Microsoft Edge.
- Firefox.
- Microsoft Teams.
- Zoom.
- Outlook.
- Visual Studio Code.
- Remote Desktop.
- Download managers.

Default network:

Preferred Work Ethernet.

Users must be able to change every assignment.

## C. Entertainment Preset

Purpose:

Use Wi-Fi for entertainment and streaming applications when preferred.

Suggested applications:

- Spotify.
- Netflix.
- YouTube applications where installed.
- Music services.
- Video streaming applications.
- Entertainment launchers.

Default network:

Preferred Wi-Fi.

## D. Custom Presets

Allow users to create unlimited custom presets.

Each preset should have:

- Name.
- Description.
- Optional icon.
- Assigned applications.
- Network assignments.
- Creation date.
- Last modified date.
- Active state.

## Preset actions

- Create.
- Edit.
- Duplicate.
- Rename.
- Delete.
- Activate.
- Deactivate.
- Save current configuration.
- Import and export where practical.

Presets must persist after restarting NETX and Windows.

## Preset switching

When a user activates another preset:

1. Load the preset.
2. Validate all network assignments.
3. Identify unavailable adapters.
4. Validate application identities.
5. Apply the new rules safely.
6. Remove or replace previous NETX-owned rules as appropriate.
7. Display success or failure.

Never silently assign an application to a different network when its intended interface is unavailable.

---

# 11. NETWORK INTERFACE DISCOVERY

Use Windows networking APIs to discover real network interfaces.

Retrieve:

- Interface GUID.
- Interface index.
- Adapter name.
- Friendly name.
- Description.
- Hardware address.
- IPv4 addresses.
- IPv6 addresses.
- Gateway.
- DNS servers.
- Interface type.
- Connection status.
- Network category.
- Link speed where available.

Distinguish physical adapters from virtual adapters.

Detect:

- Ethernet.
- Wi-Fi.
- USB tethering.
- VPN.
- Virtual adapters.
- Other supported interfaces.

Use stable interface identifiers where possible.

Do not rely exclusively on interface indexes because they can change.

Do not rely exclusively on IP addresses because DHCP can change them.

Allow users to rename network devices.

Refresh information when the Windows network configuration changes.

---

# 12. NETWORK ROUTING ENGINE

Implement a dedicated Windows networking engine.

Investigate the most appropriate architecture using:

- WFP.
- Windows IP Helper.
- Windows routing APIs.
- Connection redirection.
- Kernel callout drivers where necessary.
- Appropriate interface-specific routing.
- Supported proxy or tunnel techniques.

Requirements:

- Application-specific outbound routing.
- TCP support.
- UDP support.
- IPv4 support.
- IPv6 support.
- DNS handling.
- Network failure handling.
- Per-application kill switch.
- Explicit fallback policies.
- Cleanup and rollback.

The selected network must be enforced rather than merely displayed in the UI.

Existing applications must be handled carefully.

Explain when applications need to restart to apply a new network assignment.

Do not claim that established sockets have migrated when they have not.

Do not silently fall back to another network.

---

# 13. GAMING NETWORK OPTIMIZATION

Implement a network quality monitoring component.

Measure where possible:

- Latency.
- Jitter.
- Packet loss.
- Connection stability.
- Upload and download throughput.

Allow users to select a preferred gaming network.

The Gaming preset should prioritize the chosen network based on user preference and measured connection quality.

Do not promise that routing alone will reduce ping.

Do not automatically combine interfaces or perform load balancing unless explicitly configured.

Display actual network measurements rather than invented performance statistics.

---

# 14. DATABASE DESIGN

Use SQLite.

Create tables for:

- Applications.
- Application identities.
- Application categories.
- Process tracking.
- Network interfaces.
- Network identity metadata.
- Routing assignments.
- Presets.
- Preset assignments.
- Monitoring history.
- User preferences.

Use database migrations.

Persist all custom presets.

Store stable application and network identifiers.

Avoid using temporary process IDs as permanent application identities.

Avoid treating IP addresses or interface indexes as permanent device identifiers.

Use transactions when applying preset changes.

---

# 15. WINDOWS SERVICE AND SECURITY ARCHITECTURE

Do not run the complete desktop application as administrator.

Separate:

1. NETX WinUI desktop application.
2. NETX background service.
3. Networking enforcement component.
4. Driver component, only if genuinely required.

Use a restricted IPC interface.

Validate all requests.

Never allow the UI to submit arbitrary privileged shell commands.

Do not disable Windows Defender Firewall.

Do not modify system routing configuration without a clear reason.

Preserve the original Windows networking configuration.

Implement:

- Backup.
- Rollback.
- Error recovery.
- Service health monitoring.
- Safe uninstall cleanup.

If kernel drivers are necessary, document signing, installation, update and compatibility requirements.

Do not bypass Windows driver-signing or security mechanisms.

---

# 16. MONITORING PAGE

Create a dedicated monitoring screen.

Display:

- All connected interfaces.
- Upload and download speeds.
- Total traffic.
- Application network assignments.
- Application connection status.
- Network latency.
- Packet loss.
- Routing errors.
- Blocked traffic.

Provide useful real-time charts.

Allow users to select an interface and inspect its performance.

Distinguish measured statistics from estimates.

---

# 17. SETTINGS PAGE

Include:

- Launch NETX on startup.
- Minimize to system tray.
- Follow Windows theme.
- Dark mode.
- Light mode.
- Accent color.
- Application scanning interval.
- Network refresh interval.
- Kill switch settings.
- Fallback policies.
- Notification preferences.
- Logging.
- Database backup.
- Reset configuration.

---

# 18. PROJECT ARCHITECTURE

Create a clean modular solution.

Suggested structure:

NETX/
│
├── src/
│   ├── NETX.App/
│   │   ├── Views/
│   │   ├── ViewModels/
│   │   ├── Controls/
│   │   ├── Themes/
│   │   ├── Assets/
│   │   └── Services/
│   │
│   ├── NETX.Core/
│   │
│   ├── NETX.Network/
│   │
│   ├── NETX.ApplicationDiscovery/
│   │
│   ├── NETX.ProcessManager/
│   │
│   ├── NETX.Routing/
│   │
│   ├── NETX.Presets/
│   │
│   ├── NETX.Monitoring/
│   │
│   ├── NETX.Storage/
│   │
│   └── NETX.Contracts/
│
├── services/
│   └── NETX.Service/
│
├── native/
│   └── NETX.NetworkDriver/
│
├── tests/
│   ├── NETX.UnitTests/
│   └── NETX.IntegrationTests/
│
├── docs/
│   ├── ARCHITECTURE.md
│   ├── NETWORKING.md
│   ├── SECURITY.md
│   ├── UI_DESIGN.md
│   └── DEVELOPMENT.md
│
├── README.md
└── NETX.sln

Adjust the structure if required.

Do not create an unnecessary driver project if user-mode APIs are sufficient for the implemented feature set.

---

# 19. TESTING REQUIREMENTS

Test the actual functionality.

Application discovery:

- Chrome is detected.
- Chrome uses its real icon.
- Chrome subprocesses are grouped.
- Firefox is detected independently.
- Installed games are discovered.
- Microsoft Store applications are handled.
- Duplicate shortcuts are deduplicated.

Network discovery:

- Ethernet is detected.
- Wi-Fi is detected.
- Multiple Ethernet adapters are detected.
- Multiple Wi-Fi adapters are detected where hardware supports them.
- DNS servers are displayed.
- Gateways are displayed.
- Friendly names are displayed.
- Disconnected adapters are handled.
- Interface changes are detected.

Presets:

- Gaming preset can be activated.
- Work preset can be activated.
- Entertainment preset can be activated.
- Custom presets can be created.
- Custom presets persist after restarting NETX.
- Missing network devices are reported.

Routing:

- One application uses Ethernet.
- Another application uses Wi-Fi.
- Both operate simultaneously.
- TCP is tested.
- UDP is tested.
- DNS is tested.
- IPv4 is tested.
- IPv6 is tested.
- Network disconnection is tested.
- Kill switch is tested.
- No unintended fallback occurs.

Use isolated test environments and dedicated virtual networking hardware where practical.

Never perform destructive networking tests on the user's production network without explicit permission.

---

# 20. DEVELOPMENT MILESTONES

Work in the following order.

MILESTONE 1:
Research Windows networking feasibility and finalize architecture.

MILESTONE 2:
Create the WinUI 3 project and implement the Fluent Design interface.

MILESTONE 3:
Implement actual network adapter discovery and dashboard cards.

MILESTONE 4:
Implement automatic installed application discovery and real icon extraction.

MILESTONE 5:
Implement application process grouping and multi-selection.

MILESTONE 6:
Implement SQLite persistence and preset management.

MILESTONE 7:
Build and verify the application-specific networking proof of concept.

MILESTONE 8:
Integrate the actual routing engine and privileged service.

MILESTONE 9:
Implement monitoring, gaming network quality measurements and kill switches.

MILESTONE 10:
Security testing, installer packaging and release preparation.

---

# 21. CODEX / CLAUDE EXECUTION RULES

Inspect the existing repository first.

Do not unnecessarily delete or recreate existing working components.

Do not stop after presenting an architecture plan.

Create the project and implement actual functionality.

Build and test after each milestone.

Fix build errors before proceeding.

Do not fill the interface with fake data and claim the feature is complete.

Use mock data only for explicitly identified UI prototypes.

Clearly distinguish implemented features from planned features.

Do not perform administrator-level operations without user approval.

If a feature requires a signed driver, explain the implications before implementation.

Maintain the documentation as the architecture develops.

At the end of every milestone report:

- Features completed.
- Files created or modified.
- Build results.
- Tests performed.
- Known limitations.
- Next milestone.

---

# FINAL OBJECTIVE

NETX must become a premium Windows 11 application that combines the visual quality of native Fluent Design applications with powerful application-level network control.

The primary demonstration must be:

Gaming applications → Ethernet.

Chrome and download applications → Ethernet.

Music and entertainment applications → Wi-Fi.

Custom applications → User-selected network.

Users must be able to discover installed applications automatically, view their actual logos, select multiple applications, assign networks, save presets and switch between configurations.

The final product must be reliable, secure, visually exceptional and genuinely functional.

Start by inspecting the environment and researching Windows networking feasibility. Then create the project and begin implementation milestone by milestone.