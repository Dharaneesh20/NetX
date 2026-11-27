using CommunityToolkit.Mvvm.ComponentModel;
namespace NETX.App.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    [ObservableProperty] private string _title = "NETX";
    [ObservableProperty] private bool _serviceConnected;
    [ObservableProperty] private string _serviceStatus = "Service: Disconnected";
}
