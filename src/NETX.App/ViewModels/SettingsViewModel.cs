using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;

namespace NETX.App.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private const string RegKey = @"SOFTWARE\NETX";

    [ObservableProperty] private bool _launchOnStartup;
    [ObservableProperty] private bool _minimizeToTray;
    [ObservableProperty] private bool _followWindowsTheme = true;
    [ObservableProperty] private bool _darkMode;
    [ObservableProperty] private int _appScanIntervalSeconds = 60;
    [ObservableProperty] private int _networkRefreshIntervalSeconds = 5;
    [ObservableProperty] private bool _enableKillSwitch;
    [ObservableProperty] private bool _enableNotifications = true;
    [ObservableProperty] private bool _enableLogging;
    [ObservableProperty] private string _statusMessage = string.Empty;

    [RelayCommand]
    public void Load()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegKey);
            if (key is null) return;
            LaunchOnStartup = (key.GetValue("LaunchOnStartup") as int?) == 1;
            MinimizeToTray = (key.GetValue("MinimizeToTray") as int?) == 1;
            FollowWindowsTheme = (key.GetValue("FollowWindowsTheme") as int? ?? 1) == 1;
            DarkMode = (key.GetValue("DarkMode") as int?) == 1;
            AppScanIntervalSeconds = (key.GetValue("AppScanInterval") as int? ?? 60);
            NetworkRefreshIntervalSeconds = (key.GetValue("NetworkRefreshInterval") as int? ?? 5);
            EnableKillSwitch = (key.GetValue("EnableKillSwitch") as int?) == 1;
            EnableNotifications = (key.GetValue("EnableNotifications") as int? ?? 1) == 1;
            EnableLogging = (key.GetValue("EnableLogging") as int?) == 1;
        }
        catch { }
    }

    [RelayCommand]
    public void Save()
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RegKey);
            key.SetValue("LaunchOnStartup", LaunchOnStartup ? 1 : 0, RegistryValueKind.DWord);
            key.SetValue("MinimizeToTray", MinimizeToTray ? 1 : 0, RegistryValueKind.DWord);
            key.SetValue("FollowWindowsTheme", FollowWindowsTheme ? 1 : 0, RegistryValueKind.DWord);
            key.SetValue("DarkMode", DarkMode ? 1 : 0, RegistryValueKind.DWord);
            key.SetValue("AppScanInterval", AppScanIntervalSeconds, RegistryValueKind.DWord);
            key.SetValue("NetworkRefreshInterval", NetworkRefreshIntervalSeconds, RegistryValueKind.DWord);
            key.SetValue("EnableKillSwitch", EnableKillSwitch ? 1 : 0, RegistryValueKind.DWord);
            key.SetValue("EnableNotifications", EnableNotifications ? 1 : 0, RegistryValueKind.DWord);
            key.SetValue("EnableLogging", EnableLogging ? 1 : 0, RegistryValueKind.DWord);

            // Startup registry entry
            using var startupKey = Registry.CurrentUser.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", writable: true);
            if (LaunchOnStartup)
                startupKey?.SetValue("NETX", $"\"{Environment.ProcessPath}\"");
            else
                startupKey?.DeleteValue("NETX", throwOnMissingValue: false);

            StatusMessage = "Settings saved.";
        }
        catch (Exception ex) { StatusMessage = $"Error: {ex.Message}"; }
    }
}
