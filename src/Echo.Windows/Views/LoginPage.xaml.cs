using Echo.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Echo.Windows.Views;

/// <summary>F16 — LoginClient.WebView mirror: WebView2 browsing only.
/// No credential harvesting, no auth bypass: the user logs in on the real site.</summary>
public sealed partial class LoginPage : Page
{
    public LoginPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is ExtensionMetadata meta)
        {
            ExtensionLabel.Text = meta.Name;
            if (!string.IsNullOrWhiteSpace(meta.AuthorUrl) && Uri.TryCreate(meta.AuthorUrl, UriKind.Absolute, out _))
                UrlBox.Text = meta.AuthorUrl;
        }
    }

    private async void ClearSession_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            // Clear session cookies (logout). Full browsing-data wipe needs a
            // newer WebView2 SDK than 1.0.2739 (no Profile.DeleteBrowsingDataAsync).
            Browser.CoreWebView2?.CookieManager.DeleteAllCookies();
        }
        catch { /* WebView2 not initialized yet or runtime missing */ }
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (Uri.TryCreate(UrlBox.Text?.Trim(), UriKind.Absolute, out var uri))
            Browser.Source = uri;
    }
}
