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
                RefreshTabIndicators();
        };
    }

    private readonly List<(Border Indicator, TextBlock Label, Tab Tab)> _tabItems = new();

    protected override async void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.LoadCommand.ExecuteAsync(null);
        SyncTabs();
    }

    /// <summary>
    /// Builds the tab row: transparent ghost buttons (label + indicator slot).
    /// The active tab shows ONLY a small blue line under its label — no
    /// background fill — matching the reference top-navigation style.
    /// </summary>
    private void SyncTabs()
    {
        TabsPanel.Children.Clear();
        _tabItems.Clear();
        var accent = new Microsoft.UI.Xaml.Media.SolidColorBrush(
            global::Windows.UI.Color.FromArgb(255, 0x4F, 0xB3, 0xFF));
        var transparent = new Microsoft.UI.Xaml.Media.SolidColorBrush(
            global::Windows.UI.Color.FromArgb(0, 0, 0, 0));
        foreach (var tab in ViewModel.Tabs)
        {
            var captured = tab;
            var label = new TextBlock { Text = tab.Title, Opacity = 0.7 };
            var indicator = new Border
            {
                Width = 24,
                Height = 3,
                CornerRadius = new CornerRadius(2),
                HorizontalAlignment = HorizontalAlignment.Center,
                Background = accent,
                Visibility = Visibility.Collapsed,
            };
            var content = new StackPanel { Spacing = 4 };
            content.Children.Add(label);
            content.Children.Add(indicator);
            var button = new Button
            {
                Content = content,
                Background = transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4, 6, 4, 2),
            };
            button.Click += (_, _) =>
            {
                if (ViewModel.SelectedTab != captured)
                    ViewModel.SelectedTab = captured; // LibraryViewModel reloads the tab on change
            };
            TabsPanel.Children.Add(button);
            _tabItems.Add((indicator, label, tab));
        }
        RefreshTabIndicators();
    }

    private void RefreshTabIndicators()
    {
        foreach (var (indicator, label, tab) in _tabItems)
        {
            bool selected = tab == ViewModel.SelectedTab;
            indicator.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
            label.Opacity = selected ? 1.0 : 0.7;
        }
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
