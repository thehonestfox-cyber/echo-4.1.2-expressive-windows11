using Echo.Core.Models;
using Echo.Windows.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Echo.Windows.Views;

public sealed partial class PlaylistEditPage : Page
{
    public PlaylistEditViewModel ViewModel { get; private set; } = null!;

    public PlaylistEditPage()
    {
        InitializeComponent();
        ViewModel = new PlaylistEditViewModel(
            App.Get<Echo.Core.Extensions.UnifiedExtensionClient>(),
            App.Get<Echo.Core.Extensions.OfflineExtensionClient>());
        DataContext = ViewModel;
    }

    protected override async void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        var id = e.Parameter switch
        {
            string s => s,
            Playlist p => p.Id,
            _ => "",
        };
        if (id.Length > 0) await ViewModel.LoadAsync(id);
    }

    private static Track? TrackOf(object? sender) => (sender as Button)?.Tag as Track;

    private void Up_Click(object sender, RoutedEventArgs e) => ViewModel.MoveUpCommand.Execute(TrackOf(sender));
    private void Down_Click(object sender, RoutedEventArgs e) => ViewModel.MoveDownCommand.Execute(TrackOf(sender));
    private void Remove_Click(object sender, RoutedEventArgs e) => ViewModel.RemoveTrackCommand.Execute(TrackOf(sender));
    private void Add_Click(object sender, RoutedEventArgs e) => ViewModel.AddTrackCommand.Execute(TrackOf(sender));
}
