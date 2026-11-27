using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;
using NETX.Contracts.Models;
using NETX.Contracts.Services;

namespace NETX.ApplicationDiscovery;

/// <summary>
/// Discovers installed Win32 and packaged (MSIX/AppX) applications
/// from registry uninstall keys, Start Menu shortcuts, and WMI.
/// Deduplicates by executable path hash / package family name.
/// </summary>
public sealed class WindowsAppDiscoveryService : IAppDiscoveryService
{
    private static readonly string[] _uninstallKeys =
    [
        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
        @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
    ];

    private static readonly string[] _startMenuFolders =
    [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs"),
    ];

    // Well-known process group patterns: main exe → canonical name
    private static readonly Dictionary<string, string> _processGroupMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "chrome.exe",       "Google Chrome" },
        { "msedge.exe",       "Microsoft Edge" },
        { "firefox.exe",      "Mozilla Firefox" },
        { "brave.exe",        "Brave Browser" },
        { "opera.exe",        "Opera" },
        { "steam.exe",        "Steam" },
        { "EpicGamesLauncher.exe", "Epic Games Launcher" },
        { "discord.exe",      "Discord" },
        { "spotify.exe",      "Spotify" },
        { "code.exe",         "Visual Studio Code" },
        { "devenv.exe",       "Visual Studio" },
        { "slack.exe",        "Slack" },
        { "teams.exe",        "Microsoft Teams" },
        { "zoom.exe",         "Zoom" },
        { "outlook.exe",      "Microsoft Outlook" },
    };

    // Category hints based on exe/publisher
    private static readonly Dictionary<string, AppCategory> _categoryHints = new(StringComparer.OrdinalIgnoreCase)
    {
        { "chrome.exe", AppCategory.Browser },
        { "msedge.exe", AppCategory.Browser },
        { "firefox.exe", AppCategory.Browser },
        { "brave.exe", AppCategory.Browser },
        { "opera.exe", AppCategory.Browser },
        { "steam.exe", AppCategory.GameLauncher },
        { "EpicGamesLauncher.exe", AppCategory.GameLauncher },
        { "discord.exe", AppCategory.Communication },
        { "spotify.exe", AppCategory.Entertainment },
        { "teams.exe", AppCategory.Communication },
        { "zoom.exe", AppCategory.Communication },
        { "slack.exe", AppCategory.Communication },
        { "code.exe", AppCategory.Development },
        { "devenv.exe", AppCategory.Development },
    };

    public async Task<IReadOnlyList<AppEntry>> ScanAsync(CancellationToken ct = default)
    {
        return await Task.Run(() => ScanInternal(ct), ct);
    }

    private List<AppEntry> ScanInternal(CancellationToken ct)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var apps = new List<AppEntry>();

        // 1. Registry uninstall keys
        foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
        {
            foreach (var keyPath in _uninstallKeys)
            {
                ct.ThrowIfCancellationRequested();
                TryReadUninstallKey(hive, keyPath, seen, apps);
            }
        }

        // 2. Start Menu shortcuts
        foreach (var folder in _startMenuFolders)
        {
            ct.ThrowIfCancellationRequested();
            if (Directory.Exists(folder))
                TryScanShortcuts(folder, seen, apps, ct);
        }

        // 3. Packaged MSIX / AppX / Microsoft Store apps
        ct.ThrowIfCancellationRequested();
        TryScanPackagedApps(seen, apps);

        // 4. Deduplicate: keep best entry per AppId
        return apps
            .GroupBy(a => a.AppId, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(x => x.DisplayName.Length).First())
            .OrderBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void TryScanPackagedApps(HashSet<string> seen, List<AppEntry> apps)
    {
        try
        {
            var pm = new Windows.Management.Deployment.PackageManager();
            foreach (var pkg in pm.FindPackagesForUser(string.Empty))
            {
                try
                {
                    if (pkg.IsFramework || pkg.IsResourcePackage) continue;
                    if (pkg.SignatureKind == Windows.ApplicationModel.PackageSignatureKind.System) continue;
                    var displayName = pkg.DisplayName;
                    if (string.IsNullOrWhiteSpace(displayName)) continue;

                    var appId = "msix:" + pkg.Id.FamilyName;
                    if (!seen.Add(appId)) continue;

                    string? installPath = null;
                    try { installPath = pkg.InstalledPath; } catch { }

                    string? logoPath = null;
                    try { logoPath = pkg.Logo?.LocalPath; } catch { }

                    apps.Add(new AppEntry
                    {
                        AppId = appId,
                        DisplayName = displayName,
                        Publisher = pkg.PublisherDisplayName,
                        PackageFamilyName = pkg.Id.FamilyName,
                        PackageDisplayName = displayName,
                        InstallLocation = installPath,
                        CachedIconPath = File.Exists(logoPath) ? logoPath : null,
                        AppType = AppType.MicrosoftStore,
                        Category = GuessCategory(displayName)
                    });
                }
                catch { }
            }
        }
        catch { }
    }

    private void TryReadUninstallKey(RegistryHive hive, string keyPath,
        HashSet<string> seen, List<AppEntry> apps)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = root.OpenSubKey(keyPath);
            if (key is null) return;

            foreach (var subName in key.GetSubKeyNames())
            {
                try
                {
                    using var sub = key.OpenSubKey(subName);
                    if (sub is null) continue;

                    var name = sub.GetValue("DisplayName") as string;
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    // Skip Windows components & updates
                    var sysComp = sub.GetValue("SystemComponent") as int?;
                    if (sysComp == 1) continue;
                    var releaseType = sub.GetValue("ReleaseType") as string;
                    if (releaseType is "Security Update" or "Update") continue;

                    var exePath = sub.GetValue("DisplayIcon") as string
                        ?? sub.GetValue("InstallLocation") as string;
                    exePath = SanitiseExePath(exePath);

                    var appId = BuildAppId(exePath, subName);
                    if (!seen.Add(appId)) continue;

                    var exe = Path.GetFileName(exePath ?? string.Empty);
                    apps.Add(new AppEntry
                    {
                        AppId = appId,
                        DisplayName = name,
                        Publisher = sub.GetValue("Publisher") as string,
                        ExecutablePath = exePath,
                        InstallLocation = sub.GetValue("InstallLocation") as string,
                        AppType = AppType.Win32,
                        Category = _categoryHints.TryGetValue(exe, out var cat) ? cat : GuessCategory(name),
                    });
                }
                catch (SecurityException) { }
                catch (Exception) { }
            }
        }
        catch { }
    }

    private void TryScanShortcuts(string folder, HashSet<string> seen,
        List<AppEntry> apps, CancellationToken ct)
    {
        try
        {
            foreach (var lnk in Directory.EnumerateFiles(folder, "*.lnk", SearchOption.AllDirectories))
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    // Resolve shortcut target via Shell32
                    var target = ResolveShortcut(lnk);
                    if (string.IsNullOrEmpty(target)) continue;
                    if (!File.Exists(target)) continue;
                    if (target.EndsWith(".msi", StringComparison.OrdinalIgnoreCase)) continue;

                    var appId = BuildAppId(target, null);
                    if (!seen.Add(appId)) continue;

                    var exe = Path.GetFileName(target);
                    var name = _processGroupMap.TryGetValue(exe, out var canonical)
                        ? canonical
                        : Path.GetFileNameWithoutExtension(lnk);

                    apps.Add(new AppEntry
                    {
                        AppId = appId,
                        DisplayName = name,
                        ExecutablePath = target,
                        AppType = AppType.Win32,
                        Category = _categoryHints.TryGetValue(exe, out var cat) ? cat : GuessCategory(name),
                    });
                }
                catch { }
            }
        }
        catch { }
    }

    private static string? ResolveShortcut(string lnkPath)
    {
        // Use WScript.Shell COM automation — always available on Windows
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type is null) return null;
            dynamic? shell = Activator.CreateInstance(type);
            if (shell is null) return null;
            dynamic shortcut = shell.CreateShortcut(lnkPath);
            return shortcut.TargetPath as string;
        }
        catch { return null; }
    }

    public async Task RefreshRunningStatusAsync(IEnumerable<AppEntry> apps, CancellationToken ct = default)
    {
        var appList = apps.ToList();
        var knownAppExes = appList
            .Where(a => !string.IsNullOrEmpty(a.ExecutablePath))
            .Select(a => a.ExecutablePath!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var parentMap = await Task.Run(ReadProcessParentMap, ct);
        var processes = await Task.Run(() => Process.GetProcesses(), ct);
        var running = new List<(int Pid, string Name, string? ExePath, int ParentPid)>();

        foreach (var p in processes)
        {
            try
            {
                string? path = null;
                try { path = p.MainModule?.FileName; } catch { }
                int ppid = parentMap.TryGetValue(p.Id, out var parent) ? parent : 0;
                running.Add((p.Id, p.ProcessName, path, ppid));
            }
            catch { }
            finally
            {
                try { p.Dispose(); } catch { }
            }
        }

        var byExe = running
            .Where(r => !string.IsNullOrEmpty(r.ExePath))
            .GroupBy(r => r.ExePath!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var childrenByParent = running
            .GroupBy(r => r.ParentPid)
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var app in appList)
        {
            var matched = new Dictionary<int, ProcessInfo>();

            // 1. Direct executable match
            if (!string.IsNullOrEmpty(app.ExecutablePath) &&
                byExe.TryGetValue(app.ExecutablePath, out var direct))
            {
                foreach (var r in direct)
                    matched[r.Pid] = new ProcessInfo(r.Pid, r.Name, r.ExePath, r.ParentPid);
            }

            // 2. Process ancestry (children/grandchildren) excluding other distinct registered apps
            var queue = new Queue<int>(matched.Keys);
            while (queue.Count > 0)
            {
                var pid = queue.Dequeue();
                if (!childrenByParent.TryGetValue(pid, out var children)) continue;
                foreach (var c in children)
                {
                    if (matched.ContainsKey(c.Pid)) continue;
                    // Never swallow another distinct registered application
                    if (!string.IsNullOrEmpty(c.ExePath) &&
                        knownAppExes.Contains(c.ExePath) &&
                        !c.ExePath.Equals(app.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                        continue;

                    matched[c.Pid] = new ProcessInfo(c.Pid, c.Name, c.ExePath, c.ParentPid);
                    queue.Enqueue(c.Pid);
                }
            }

            // 3. Helper executables in dedicated install directory (excluding other distinct apps)
            if (!string.IsNullOrEmpty(app.InstallLocation) && IsDedicatedInstallDir(app.InstallLocation))
            {
                var prefix = app.InstallLocation.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                foreach (var r in running)
                {
                    if (matched.ContainsKey(r.Pid) || string.IsNullOrEmpty(r.ExePath)) continue;
                    if (!r.ExePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                    if (knownAppExes.Contains(r.ExePath) &&
                        !r.ExePath.Equals(app.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                        continue;

                    matched[r.Pid] = new ProcessInfo(r.Pid, r.Name, r.ExePath, r.ParentPid);
                }
            }

            app.ActiveProcesses = matched.Values.OrderBy(p => p.Pid).ToList();
            app.ActiveProcessIds = app.ActiveProcesses.Select(p => p.Pid).ToList();
            app.IsRunning = app.ActiveProcessIds.Count > 0;
        }
    }

    private static Dictionary<int, int> ReadProcessParentMap()
    {
        var map = new Dictionary<int, int>();
        IntPtr snap = CreateToolhelp32Snapshot(0x00000002 /* TH32CS_SNAPPROCESS */, 0);
        if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return map;
        try
        {
            var entry = new PROCESSENTRY32W { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32W>() };
            if (Process32FirstW(snap, ref entry))
            {
                do
                {
                    map[(int)entry.th32ProcessID] = (int)entry.th32ParentProcessID;
                } while (Process32NextW(snap, ref entry));
            }
        }
        finally
        {
            CloseHandle(snap);
        }
        return map;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PROCESSENTRY32W
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    private static bool IsDedicatedInstallDir(string dir)
    {
        var norm = dir.TrimEnd(Path.DirectorySeparatorChar);
        if (norm.Length < 10) return false;
        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        return !norm.Equals(pf, StringComparison.OrdinalIgnoreCase)
            && !norm.Equals(pf86, StringComparison.OrdinalIgnoreCase)
            && !norm.StartsWith(win, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<string?> ExtractIconAsync(AppEntry app, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(app.ExecutablePath)) return null;
        if (!File.Exists(app.ExecutablePath)) return null;

        return await Task.Run(() =>
        {
            try
            {
                var cacheDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NETX", "IconCache");
                Directory.CreateDirectory(cacheDir);

                var hash = Convert.ToHexString(
                    System.Security.Cryptography.SHA256.HashData(
                        System.Text.Encoding.UTF8.GetBytes(app.ExecutablePath)))[..16];
                var iconPath = Path.Combine(cacheDir, hash + ".png");

                if (File.Exists(iconPath)) return iconPath;

                // Extract via Shell API
                using var icon = System.Drawing.Icon.ExtractAssociatedIcon(app.ExecutablePath);
                if (icon is null) return null;

                using var bmp = icon.ToBitmap();
                bmp.Save(iconPath, System.Drawing.Imaging.ImageFormat.Png);
                return iconPath;
            }
            catch { return null; }
        }, ct);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static string? SanitiseExePath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        raw = raw.Trim('"');
        // Strip parameters: take up to first .exe
        var idx = raw.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (idx >= 0) raw = raw[..(idx + 4)];
        return File.Exists(raw) ? raw : null;
    }

    private static string BuildAppId(string? exePath, string? fallback)
    {
        if (!string.IsNullOrEmpty(exePath))
        {
            var bytes = System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(exePath.ToLowerInvariant()));
            return "win32:" + Convert.ToHexString(bytes)[..16];
        }
        return "reg:" + (fallback ?? Guid.NewGuid().ToString("N"));
    }

    private static AppCategory GuessCategory(string name)
    {
        var n = name.ToLowerInvariant();
        if (n.Contains("game") || n.Contains("steam") || n.Contains("epic") || n.Contains("riot") || n.Contains("xbox"))
            return AppCategory.Game;
        if (n.Contains("browser") || n.Contains("chrome") || n.Contains("firefox") || n.Contains("edge"))
            return AppCategory.Browser;
        if (n.Contains("download") || n.Contains("torrent") || n.Contains("idm"))
            return AppCategory.Download;
        if (n.Contains("teams") || n.Contains("discord") || n.Contains("slack") || n.Contains("zoom"))
            return AppCategory.Communication;
        if (n.Contains("spotify") || n.Contains("netflix") || n.Contains("music") || n.Contains("player"))
            return AppCategory.Entertainment;
        return AppCategory.Other;
    }
}
