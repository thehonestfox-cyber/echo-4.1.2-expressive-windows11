using Echo.Windows.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Echo.Windows.Views;

/// <summary>
/// Spotify "normal login" for Windows Echo: the REAL accounts.spotify.com
/// login page inside WebView2 (email/password typed only on Spotify —
/// Echo never receives the password). After Spotify completes login it
/// sets the sp_dc session cookie; we read that cookie from the WebView2
/// cookie store, DPAPI-store it (SpotifyAuthService.SaveSpDcCookie) and
/// exchange it for an access token. Mirrors the Android extension
/// TheWinner02/echo-spotify-extension (LoginClient.WebView capturing
/// sp_dc) WITHOUT its unofficial internal-APIs/audio-decryption parts:
/// metadata goes through the standard Web API, audio through Combine.
/// Cookie polling runs on navigation completion + a 2s timer, because
/// the login redirect chain varies (accounts.spotify.com → open.spotify.com).
/// </summary>
public sealed partial class SpotifyLoginPage : Page
{
    private const string LoginUrl = "https://accounts.spotify.com/en/login?allow_password=1";

    private readonly DispatcherTimer _timer;
    private bool _checking;
    private bool _done;

    public SpotifyLoginPage()
    {
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += async (_, _) => await CheckLoginAsync();
        Browser.NavigationCompleted += (_, _) => _ = CheckLoginAsync();
    }

    protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        StatusLabel.Text = "Waiting for login on Spotify…";
        Browser.Source = new Uri(LoginUrl);
        _timer.Start();
    }

    protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        _timer.Stop();
        base.OnNavigatedFrom(e);
    }

    private async void Continue_Click(object sender, RoutedEventArgs e) => await CheckLoginAsync();

    private async Task CheckLoginAsync()
    {
        if (_done || _checking) return;
        var core = Browser.CoreWebView2;
        if (core is null) return; // WebView2 runtime not ready yet
        _checking = true;
        try
        {
            string? spDc = null;
            foreach (var url in new[] { "https://accounts.spotify.com", "https://open.spotify.com" })
            {
                var cookies = await core.CookieManager.GetCookiesAsync(url);
                foreach (var c in cookies)
                {
                    if (c.Name == "sp_dc" && !string.IsNullOrWhiteSpace(c.Value))
                    {
                        spDc = c.Value;
                        break;
                    }
                }
                if (spDc is not null) break;
            }
            if (spDc is null) return;

            var auth = App.Get<SpotifyAuthService>();
            auth.SaveSpDcCookie(spDc);
            StatusLabel.Text = "Session found — verifying with Spotify…";
            var token = await auth.GetCookieAccessTokenAsync();
            if (token is null)
            {
                _timer.Stop();
                StatusLabel.Text = "Spotify session captured, but the token exchange failed. " +
                    "Details: " + (auth.LastTokenError ?? "unknown error") +
                    " — press 'I have logged in — continue' to retry, or use the official " +
                    "Client ID method on the Extensions page.";
                _done = false;
                return;
            }
            _done = true;
            _timer.Stop();
            StatusLabel.Text = "Connected to Spotify. Returning…";
            if (Frame.CanGoBack) Frame.GoBack();
            else if (App.MainWindowInstance is { } w) w.ContentFrameNavigate(typeof(ExtensionsPage));
        }
        catch (Exception ex)
        {
            StatusLabel.Text = $"Spotify login check failed: {ex.Message}";
        }
        finally
        {
            _checking = false;
        }
    }
}
