using CommunityToolkit.Mvvm.ComponentModel;

namespace SmartMeter.Client.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial string Greeting { get; set; } = "Smart Meter Dashboard";
}
