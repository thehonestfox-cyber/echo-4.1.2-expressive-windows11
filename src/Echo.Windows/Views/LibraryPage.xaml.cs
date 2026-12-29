using Echo.Core.Models;
using Echo.Windows.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace Echo.Windows.Views;

public sealed partial class LibraryPage : Page
{
    public LibraryViewModel ViewModel { get; private set; } = null!;

    public LibraryPage()
    {
        InitializeComponent();
        ViewModel = App.Get<LibraryViewModel>();
        DataContext = ViewModel;
    }

    protected override async void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadCommand.ExecuteAsync(null);
    }

    private async void NewPlaylist_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        var box = new TextBox { PlaceholderText = "Playlist title" };
        var dialog = new ContentDialog
        {
            Title = "New playlist",
            Content = box,
            PrimaryButtonText = "Create",
            CloseButtonText = "Cancel",
            XamlRoot = Content.XamlRoot,
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            await ViewModel.CreatePlaylistAsync(box.Text);
    }

    private void Track_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is Track track)
            ViewModel.PlayTrackCommand.Execute(track);
    }

    private void Media_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is EchoMediaItem item && item is not Track)
            App.MainWindowInstance?.NavigateToMediaDetails(item);
    }
}
