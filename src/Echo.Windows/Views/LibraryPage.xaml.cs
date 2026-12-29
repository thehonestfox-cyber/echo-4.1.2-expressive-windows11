using Echo.Core.Models;
using Echo.Windows.ViewModels;
using Microsoft.UI.Xaml;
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
        ViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LibraryViewModel.SelectedTab))
                SyncTabsSelection();
        };
    }

    private bool _syncingTabs;

    protected override async void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadCommand.ExecuteAsync(null);
        SyncTabs();
    }

    /// <summary>
    /// Builds the top-pane NavigationView items from ViewModel.Tabs (official
    /// WinUI sample pattern, PaneDisplayMode="Top") and selects the current tab.
    /// The selected NavigationViewItem shows the horizontal accent line under
    /// its label — no background fill.
    /// </summary>
    private void SyncTabs()
    {
        _syncingTabs = true;
        try
        {
            TabsNav.MenuItems.Clear();
            NavigationViewItem? selected = null;
            foreach (var tab in ViewModel.Tabs)
            {
                var item = new NavigationViewItem { Content = tab.Title, Tag = tab };
                TabsNav.MenuItems.Add(item);
                if (tab == ViewModel.SelectedTab) selected = item;
            }
            TabsNav.SelectedItem = selected;
        }
        finally { _syncingTabs = false; }
    }

    private void SyncTabsSelection()
    {
        if (_syncingTabs) return;
        _syncingTabs = true;
        try
        {
            foreach (var obj in TabsNav.MenuItems)
            {
                if (obj is NavigationViewItem item && item.Tag is Tab t && t == ViewModel.SelectedTab)
                {
                    TabsNav.SelectedItem = item;
                    break;
                }
            }
        }
        finally { _syncingTabs = false; }
    }

    private void TabsNav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_syncingTabs) return;
        if (args.SelectedItemContainer is NavigationViewItem { Tag: Tab tab } && tab != ViewModel.SelectedTab)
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
