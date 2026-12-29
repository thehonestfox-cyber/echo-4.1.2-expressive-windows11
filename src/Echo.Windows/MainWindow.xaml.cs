using Echo.Windows.Services;
using Echo.Windows.ViewModels;
using Echo.Windows.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinRT.Interop;

namespace Echo.Windows;

/// <summary>Shell: NavigationView (F41 Mica) + mini-player; mirrors fragment_main + collapsed player.</summary>
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        // Window has no DataContext in WinUI 3: set it on the root element.
        if (Content is FrameworkElement rootElement)
            rootElement.DataContext = App.Get<MainViewModel>();
        ExtendsContentIntoTitleBar = true;
        // Only the dedicated 48px strip is the drag region — NOT the whole
        // NavigationView (that would make the whole window draggable).
        SetTitleBar(AppTitleBar);
        try { WindowBackdropHelper.ApplyMica(this); }
        catch (Exception ex) { StartupDiagnostics.LogError("MicaBackdrop", ex); }
        var player = App.Get<PlayerService>();
        try { player.AttachSmtc(WindowNative.GetWindowHandle(this)); }
        catch (Exception ex) { StartupDiagnostics.LogError("AttachSmtc", ex); }
        try { player.RestoreSavedQueue(); }
        catch (Exception ex) { StartupDiagnostics.LogError("RestoreSavedQueue", ex); }
        try
        {
            StartupDiagnostics.Trace("navigating to HomePage");
            ContentFrame.Navigate(typeof(HomePage));
            StartupDiagnostics.Trace("HomePage navigated");
        }
        catch (Exception ex) { StartupDiagnostics.LogError("NavigateHome", ex); }
        NavView.SelectedItem = NavView.MenuItems[0];
    }

    private void SetTitleBarTitle()
    {
        // AppWindow title is set in XAML Title; content extends into title bar area.
        try { AppWindow.Title = "ECHO FOR WINDOWS 11"; } catch { }
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer is not NavigationViewItem item) return;
        var tag = item.Tag?.ToString() ?? "home";
        var page = tag switch
        {
            "search" => typeof(SearchPage),
            "library" => typeof(LibraryPage),
            "downloads" => typeof(DownloadsPage),
            "extensions" => typeof(ExtensionsPage),
            "player" => typeof(PlayerPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(HomePage),
        };
        if (ContentFrame.CurrentSourcePageType != page)
            ContentFrame.Navigate(page);
    }

    /// <summary>Used by pages to open media details.</summary>
    public bool NavigateToMediaDetails(object item)
    {
        ContentFrame.Navigate(typeof(MediaDetailsPage), item);
        return true;
    }

    /// <summary>Generic page navigation used by ExtensionsPage (Login) etc.</summary>
    public bool ContentFrameNavigate(Type pageType, object? parameter = null)
    {
        ContentFrame.Navigate(pageType, parameter);
        return true;
    }
}

internal static class WindowBackdropHelper
{
    public static void ApplyMica(Window window)
    {
        // Mica is the default backdrop for WinUI 3 windows on Windows 11 when
        // SystemBackdrop is set in XAML/code; kept explicit for clarity.
        window.SystemBackdrop = new Microsoft.UI.Xaml.Media.MicaBackdrop();
    }
}
