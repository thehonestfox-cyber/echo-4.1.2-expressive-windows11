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

    private bool _syncingTabs;

    protected override async void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadCommand.ExecuteAsync(null);
        SyncTabsBar();
    }

    /// <summary>Rebuilds SelectorBar items from ViewModel.Tabs and selects the current tab.</summary>
    private void SyncTabsBar()
    {
        _syncingTabs = true;
        try
        {
            TabsBar.Items.Clear();
            SelectorBarItem? selected = null;
            foreach (var tab in ViewModel.Tabs)
            {
                var item = new SelectorBarItem { Text = tab.Title, Tag = tab };
                TabsBar.Items.Add(item);
                if (tab == ViewModel.SelectedTab) selected = item;
            }
            TabsBar.SelectedItem = selected;
        }
        finally { _syncingTabs = false; }
    }

    private void TabsBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (_syncingTabs) return;
        if (sender.SelectedItem is SelectorBarItem { Tag: Tab tab } && tab != ViewModel.SelectedTab)
            ViewModel.SelectedTab = tab; // LibraryViewModel reloads the tab on change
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

    private void PlayPlaylist_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if ((sender as Button)?.DataContext is EchoMediaItem item)
            ViewModel.PlayItemCommand.Execute(item);
    }

    private void MorePlaylist_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if ((sender as Button)?.DataContext is EchoMediaItem item && item is not Track)
            App.MainWindowInstance?.NavigateToMediaDetails(item);
    }
}
