using Echo.Core.Models;
using Echo.Windows.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace Echo.Windows.Views;

public sealed partial class ExtensionsPage : Page
{
    public ExtensionsViewModel ViewModel { get; private set; } = null!;

    public ExtensionsPage()
    {
        InitializeComponent();
        ViewModel = App.Get<ExtensionsViewModel>();
        DataContext = ViewModel;
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.RefreshSpotifyStatus();
        FoldersBox.Text = string.Join("\n", ViewModel.Offline.AudioFolders);
    }

    private void SpotifyLogin_Click(object sender, RoutedEventArgs e)
    {
        if (App.MainWindowInstance is { } w)
            w.ContentFrameNavigate(typeof(SpotifyLoginPage));
    }

    private void SaveSpDc_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            App.Get<Echo.Windows.Services.SpotifyAuthService>().SaveSpDcCookie(SpDcBox.Password);
            SpDcBox.Password = "";
            ViewModel.RefreshSpotifyStatus();
            ViewModel.StatusText = "Spotify session cookie saved";
        }
        catch (Exception ex)
        {
            ViewModel.SpotifyStatusText = $"Spotify: {ex.Message}";
        }
    }

    private static ExtensionMetadata? MetaOf(object? sender) =>
        (sender as Button)?.Tag as ExtensionMetadata;

    private void Toggle_Click(object sender, RoutedEventArgs e) =>
        ViewModel.ToggleEnabledCommand.Execute(MetaOf(sender));

    private void Uninstall_Click(object sender, RoutedEventArgs e) =>
        ViewModel.UninstallCommand.Execute(MetaOf(sender));

    private void Login_Click(object sender, RoutedEventArgs e)
    {
        if (MetaOf(sender) is { } meta && App.MainWindowInstance is { } w)
            w.ContentFrameNavigate(typeof(LoginPage), meta);
    }

    private async void Import_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".json");
        picker.FileTypeFilter.Add(".eapk"); // selectable so ImportManifest can explain why Android packages cannot run on Windows
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindowInstance!));
        var file = await picker.PickSingleFileAsync();
        if (file is not null)
            ViewModel.ImportManifestFile(file.Path);
    }

    private void SaveFolders_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.Offline.AudioFolders = FoldersBox.Text
            .Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
        ViewModel.Offline.Reload();
        ViewModel.StatusText = "Offline folders saved. Library will rescan on next load.";
        ViewModel.RefreshAllCommand.Execute(null);
    }
}
