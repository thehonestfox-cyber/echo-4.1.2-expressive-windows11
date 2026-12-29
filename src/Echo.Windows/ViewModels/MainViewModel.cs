using CommunityToolkit.Mvvm.ComponentModel;
using Echo.Core.Services;
using Echo.Windows.Services;

namespace Echo.Windows.ViewModels;

/// <summary>Shell state: current title + shared player/settings.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    public MainViewModel(PlayerService player, SettingsService settings, PlayerViewModel playerVm)
    {
        Player = player;
        Settings = settings;
        PlayerVm = playerVm;
        player.CurrentTrackChanged += _ => { /* mini-player binds via PlayerVm */ };
    }

    public PlayerService Player { get; }
    public SettingsService Settings { get; }
    public PlayerViewModel PlayerVm { get; }

    [ObservableProperty] private string _pageTitle = "Home";
}
