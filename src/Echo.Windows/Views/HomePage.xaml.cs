using Echo.Core.Models;
using Echo.Windows.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace Echo.Windows.Views;

public sealed partial class HomePage : Page
{
    public HomeViewModel ViewModel { get; private set; } = null!;

    public HomePage()
    {
        InitializeComponent();
        ViewModel = App.Get<HomeViewModel>();
        DataContext = ViewModel;
    }

    protected override async void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadCommand.ExecuteAsync(null);
    }

    private void TrackList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is Track track)
            ViewModel.PlayTrackCommand.Execute(track);
    }

    private void PlayButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Track track })
            ViewModel.PlayTrackCommand.Execute(track);
    }

    private void MediaList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is EchoMediaItem item && item is not Track)
            App.MainWindowInstance?.NavigateToMediaDetails(item);
    }
}
