using Echo.Core.Models;
using Echo.Windows.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Echo.Windows.Views;

public sealed partial class SearchPage : Page
{
    public SearchViewModel ViewModel { get; private set; } = null!;

    public SearchPage()
    {
        InitializeComponent();
        ViewModel = App.Get<SearchViewModel>();
        DataContext = ViewModel;
    }

    private void QueryBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == global::Windows.System.VirtualKey.Enter)
            ViewModel.SearchCommand.Execute(null);
    }

    private void History_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is string q)
        {
            ViewModel.Query = q;
            ViewModel.SearchCommand.Execute(null);
        }
    }

    private async void Quick_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not QuickSearchItem item) return;
        var track = ViewModel.FindOfflineTrack(item.Id)
            ?? await ViewModel.LoadRemoteTrackAsync(item.Id);
        if (track is not null)
            ViewModel.PlayTrackCommand.Execute(track);
        else
            App.MainWindowInstance?.NavigateToMediaDetails(
                new Track { Id = item.Id, Title = item.Title, Cover = item.Cover });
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
