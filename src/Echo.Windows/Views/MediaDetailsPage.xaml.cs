using Echo.Core.Models;
using Echo.Windows.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Echo.Windows.Views;

public sealed partial class MediaDetailsPage : Page
{
    public MediaDetailsViewModel ViewModel { get; private set; } = null!;

    public MediaDetailsPage()
    {
        InitializeComponent();
        ViewModel = App.Get<MediaDetailsViewModel>();
        DataContext = ViewModel;
    }

    protected override async void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is EchoMediaItem item)
            await ViewModel.LoadAsync(item);
    }

    private void Track_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is Track track)
            ViewModel.PlayTrackCommand.Execute(track);
    }

    private void EditPlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.Item is Playlist playlist)
            App.MainWindowInstance?.ContentFrameNavigate(typeof(PlaylistEditPage), playlist.Id);
    }

    private async void SaveToPlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: Track track }) return;
        if (ViewModel.Playlists.Count == 0)
        {
            var empty = new ContentDialog
            {
                Title = "Save to playlist",
                Content = new TextBlock { Text = "No playlists yet. Create one from the Library page." },
                CloseButtonText = "OK",
                XamlRoot = Content.XamlRoot,
            };
            await empty.ShowAsync();
            return;
        }
        var list = new ListView
        {
            ItemsSource = ViewModel.Playlists,
            SelectionMode = SelectionMode.Single,
        };
        list.ItemTemplate = new Microsoft.UI.Xaml.DataTemplate(() =>
        {
            var tb = new TextBlock();
            tb.SetBinding(TextBlock.TextProperty, new Microsoft.UI.Xaml.Data.Binding { Path = new PropertyPath(nameof(Playlist.Title)) });
            return tb;
        });
        var dialog = new ContentDialog
        {
            Title = "Save to playlist",
            Content = list,
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
            XamlRoot = Content.XamlRoot,
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && list.SelectedItem is Playlist target)
            await ViewModel.SaveTrackToPlaylistAsync(track, target.Id);
    }

    private void DownloadTrack_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Track track })
            ViewModel.DownloadTrackCommand.Execute(track);
    }
}
