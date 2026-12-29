using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Echo.Core.Extensions;

namespace Echo.Windows.Services;

/// <summary>
/// Spotify OAuth for desktop (Authorization Code + PKCE, public client):
/// opens the SYSTEM BROWSER on accounts.spotify.com (Spotify forbids
/// embedded-webview OAuth), catches the loopback redirect
/// http://127.0.0.1:8765/callback with a minimal TCP listener, exchanges
/// the code for tokens and stores ONLY the refresh token, DPAPI-encrypted
/// (per-user), at %LOCALAPPDATA%\Echo\spotify-refresh.dpapi.
/// The user registers their own free Spotify app (developer.spotify.com)
/// and pastes its Client ID into the app — no client secret is involved
/// in the PKCE public-client flow, and no credentials ever touch this code
/// beyond Spotify's own login page.
/// </summary>
public sealed class SpotifyAuthService
{
    public const string RedirectUri = "http://127.0.0.1:8765/callback";
    private const int CallbackPort = 8765;
    private const string AuthorizeEndpoint = "https://accounts.spotify.com/authorize";
    private const string TokenEndpoint = "https://accounts.spotify.com/api/token";
    private const string Scopes =
        "playlist-read-private playlist-read-collaborative user-library-read user-read-private user-read-email";

    private static readonly byte[] DpapiEntropy = Encoding.UTF8.GetBytes("EchoSpotifyRefreshToken");
    private static readonly byte[] CookieEntropy = Encoding.UTF8.GetBytes("EchoSpotifySpDcCookie");
    private const string WebTokenEndpoint =
        "https://open.spotify.com/get_access_token?reason=transport&productType=web-player";
    private const string WebTokenEndpoint2 =
        "https://open.spotify.com/api/token?reason=transfer&productType=web-player";

    // Desktop device-flow (minting a token from the sp_dc session).
    // open.spotify.com's plain sp_dc token exchange is TOTP-gated and
    // rejects requests on current accounts (observed on a real user
    // machine, 2026-12-29), so cookie sessions mint tokens the same way
    // Spotify's desktop client does: device authorize -> approve the
    // user code with the logged-in session -> device_code exchange.
    // The client id below is Spotify desktop's public OAuth client id.
    private const string DesktopClientId = "65b708073fc0480ea92a077233ca87bd";
    private const string DesktopUserAgent = "Spotify/1266500510 Win32_x86_64/0 (PC laptop)";
    private const string DeviceAuthorizeUrl = "https://accounts.spotify.com/oauth2/device/authorize";
    private const string DeviceTokenUrl = "https://accounts.spotify.com/api/token";
    private const string PairResolveUrl = "https://accounts.spotify.com/pair/api/resolve";
    private const string DeviceScope =
        "app-remote-control,playlist-modify,playlist-modify-private,playlist-modify-public," +
        "playlist-read,playlist-read-collaborative,playlist-read-private,streaming," +
        "transfer-auth-session,ugc-image-upload,user-follow-modify,user-follow-read," +
        "user-library-modify,user-library-read,user-modify,user-modify-playback-state," +
        "user-modify-private,user-personalized,user-read-birthdate," +
        "user-read-currently-playing,user-read-email,user-read-play-history," +
        "user-read-playback-position,user-read-playback-state,user-read-private," +
        "user-read-recently-played,user-top-read";

    /// <summary>Last token-exchange failure detail (status + body snippet),
    /// shown on the login page so failures are diagnosable.</summary>
    public string? LastTokenError { get; private set; }

    private readonly Func<string> _clientIdProvider;
    private readonly HttpClient _http = new();

    private string? _accessToken;
    private DateTimeOffset _accessTokenExpiresAt = DateTimeOffset.MinValue;

    public SpotifyAuthService(Func<string> clientIdProvider) => _clientIdProvider = clientIdProvider;

    public static string RefreshTokenPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Echo", "spotify-refresh.dpapi");

    public static string SpotifyCookiePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Echo", "spotify-cookie.dpapi");

    /// <summary>True when the official OAuth (PKCE) refresh token exists.</summary>
    public bool HasOAuthSession => File.Exists(RefreshTokenPath);

    /// <summary>True when an sp_dc session cookie exists (in-app login path).</summary>
    public bool HasCookieSession => File.Exists(SpotifyCookiePath);

    public bool IsConnected => HasOAuthSession || HasCookieSession;

    /// <summary>
    /// Stores the sp_dc session cookie (DPAPI-encrypted, this user only).
    /// Accepts a raw value, a "sp_dc=..." pair, or a full Cookie header.
    /// The user's password is NEVER handled by Echo: login happens on
    /// accounts.spotify.com (system browser or the in-app WebView2 page,
    /// SpotifyLoginPage) and only the resulting session cookie is kept —
    /// same model as the Android Echo Spotify extension's WebView login.
    /// </summary>
    public void SaveSpDcCookie(string input)
    {
        var spDc = SpotifyMetadataExtension.ExtractSpDcCookie(input)
            ?? throw new ArgumentException(
                "No sp_dc cookie found. Paste the sp_dc value (or a Cookie header containing sp_dc=...).");
        Directory.CreateDirectory(Path.GetDirectoryName(SpotifyCookiePath)!);
        var encrypted = ProtectedData.Protect(
            Encoding.UTF8.GetBytes(spDc), CookieEntropy, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(SpotifyCookiePath, encrypted);
        _accessToken = null;
        _accessTokenExpiresAt = DateTimeOffset.MinValue;
    }

    private string? LoadSpDcCookie()
    {
        try
        {
            if (!File.Exists(SpotifyCookiePath)) return null;
            var plain = ProtectedData.Unprotect(
                File.ReadAllBytes(SpotifyCookiePath), CookieEntropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
        catch { return null; }
    }

    /// <summary>Exchanges the stored sp_dc cookie for an access token:
    /// first tries the plain web-player token endpoints, then falls back
    /// to desktop device-flow minting. Null (with LastTokenError set)
    /// when Spotify rejects both.</summary>
    public async Task<string?> GetCookieAccessTokenAsync()
    {
        var spDc = LoadSpDcCookie();
        if (spDc is null)
        {
            LastTokenError = "no sp_dc session cookie stored";
            return null;
        }

        foreach (var endpoint in new[] { WebTokenEndpoint, WebTokenEndpoint2 })
        {
            var web = await TryWebPlayerTokenAsync(endpoint, spDc);
            if (web is not null) return web;
        }

        try
        {
            return await CreateDesktopDeviceTokenAsync(spDc);
        }
        catch (Exception ex)
        {
            LastTokenError = $"desktop device flow: {ex.Message}";
            return null;
        }
    }

    private async Task<string?> TryWebPlayerTokenAsync(string endpoint, string spDc)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, endpoint);
            req.Headers.TryAddWithoutValidation("Cookie", "sp_dc=" + spDc);
            req.Headers.TryAddWithoutValidation("User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
            req.Headers.TryAddWithoutValidation("Referer", "https://open.spotify.com/");
            req.Headers.TryAddWithoutValidation("Origin", "https://open.spotify.com");
            using var resp = await _http.SendAsync(req);
            var body = await resp.Content.ReadAsStringAsync();
            if (!resp.IsSuccessStatusCode)
            {
                LastTokenError = $"web token {(int)resp.StatusCode} @ {new Uri(endpoint).PathAndQuery}: {Snippet(body)}";
                return null;
            }
            var token = SpotifyMetadataExtension.ParseWebPlayerTokenResponse(body);
            _accessToken = token.AccessToken;
            _accessTokenExpiresAt = DateTimeOffset.FromUnixTimeMilliseconds(token.ExpiresAtMs).AddSeconds(-30);
            if (_accessTokenExpiresAt <= DateTimeOffset.UtcNow) _accessTokenExpiresAt = DateTimeOffset.UtcNow.AddMinutes(5);
            LastTokenError = null;
            return _accessToken;
        }
        catch (Exception ex)
        {
            LastTokenError = $"web token: {ex.Message}";
            return null;
        }
    }

    private async Task<string> CreateDesktopDeviceTokenAsync(string spDc)
    {
        var container = new CookieContainer();
        container.Add(new Cookie("sp_dc", spDc, "/", "accounts.spotify.com"));
        container.Add(new Cookie("sp_dc", spDc, "/", "open.spotify.com"));
        using var handler = new HttpClientHandler { CookieContainer = container };
        using var client = new HttpClient(handler);
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", DesktopUserAgent);

        // 1) Device authorization.
        using (var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = DesktopClientId,
            ["scope"] = DeviceScope,
        }))
        using (var resp = await client.PostAsync(DeviceAuthorizeUrl, content))
        {
            var body = await resp.Content.ReadAsStringAsync();
            if (!resp.IsSuccessStatusCode)
                throw new InvalidOperationException(
                    $"device authorize {(int)resp.StatusCode}: {Snippet(body)}");
            var auth = SpotifyDeviceFlow.ParseDeviceAuthorization(body);

            // 2) Verification page with the logged-in session: flow_ctx + CSRF.
            // flow_ctx is set by Spotify's redirect chain: the INITIAL
            // verification_uri_complete does not contain it — the FINAL
            // request URI (after redirects, like the reference extension
            // reads response.request.url) does. Fallbacks: initial URL,
            // then a raw flow_ctx= occurrence in the page HTML.
            string html;
            string? finalUri = null;
            using (var verResp = await client.GetAsync(auth.VerificationUriComplete))
            {
                finalUri = verResp.RequestMessage?.RequestUri?.ToString();
                html = await verResp.Content.ReadAsStringAsync();
                if (!verResp.IsSuccessStatusCode)
                    throw new InvalidOperationException(
                        $"verification page {(int)verResp.StatusCode}: {Snippet(html)}");
            }
            var flowContext = SpotifyDeviceFlow.ExtractFlowContext(finalUri)
                ?? SpotifyDeviceFlow.ExtractFlowContext(auth.VerificationUriComplete)
                ?? SpotifyDeviceFlow.ExtractFlowContext(html);
            if (flowContext is null)
            {
                string finalPath = "unknown page";
                try
                {
                    if (finalUri is not null)
                    {
                        var u = new Uri(finalUri);
                        finalPath = u.Host + u.AbsolutePath;
                    }
                }
                catch { }
                throw new InvalidOperationException(
                    $"verification flow_ctx missing (final page: {finalPath})");
            }
            var csrf = SpotifyDeviceFlow.ExtractInitialToken(html)
                ?? throw new InvalidOperationException("verification page missing CSRF token (props.initialToken)");

            // 3) Approve the user code with the session.
            var resolveUrl = PairResolveUrl + "?flow_ctx="
                + Uri.EscapeDataString(flowContext + ":" + DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            using var resolveReq = new HttpRequestMessage(HttpMethod.Post, resolveUrl);
            resolveReq.Headers.TryAddWithoutValidation("x-csrf-token", csrf);
            resolveReq.Headers.TryAddWithoutValidation("Referer", auth.VerificationUriComplete);
            resolveReq.Headers.TryAddWithoutValidation("Origin", "https://accounts.spotify.com");
            resolveReq.Content = new StringContent(
                JsonSerializer.Serialize(new Dictionary<string, string> { ["code"] = auth.UserCode }),
                Encoding.UTF8, "application/json");
            using var resolveResp = await client.SendAsync(resolveReq);
            var resolveBody = await resolveResp.Content.ReadAsStringAsync();
            if (!SpotifyDeviceFlow.ParsePairResolve(resolveBody))
                throw new InvalidOperationException(
                    $"pair resolve {(int)resolveResp.StatusCode}: {Snippet(resolveBody)}");

            // 4) Exchange device_code (brief polling in case approval lags).
            for (int attempt = 0; attempt < 6; attempt++)
            {
                using var tokenContent = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["client_id"] = DesktopClientId,
                    ["device_code"] = auth.DeviceCode,
                    ["grant_type"] = "urn:ietf:params:oauth:grant-type:device_code",
                });
                using var tokenResp = await client.PostAsync(DeviceTokenUrl, tokenContent);
                var tokenBody = await tokenResp.Content.ReadAsStringAsync();
                if (tokenResp.IsSuccessStatusCode)
                {
                    var tokens = SpotifyMetadataExtension.ParseTokenResponse(tokenBody);
                    _accessToken = tokens.AccessToken;
                    _accessTokenExpiresAt = DateTimeOffset.UtcNow
                        .AddSeconds(Math.Max(30, tokens.ExpiresInSeconds - 30));
                    LastTokenError = null;
                    return tokens.AccessToken;
                }
                if (tokenBody.Contains("authorization_pending") && attempt < 5)
                {
                    await Task.Delay(2000);
                    continue;
                }
                throw new InvalidOperationException(
                    $"device token {(int)tokenResp.StatusCode}: {Snippet(tokenBody)}");
            }
            throw new InvalidOperationException("device token: timed out waiting for approval");
        }
    }

    private static string Snippet(string s) => s.Length <= 200 ? s : s[..200];

    /// <summary>Full login: browser → loopback code → token exchange → DPAPI store.</summary>
    public async Task LoginAsync(CancellationToken cancellationToken = default)
    {
        var clientId = _clientIdProvider().Trim();
        if (clientId.Length == 0)
            throw new InvalidOperationException(
                "Enter your Spotify Client ID first (create a free app at developer.spotify.com, then add the redirect URI http://127.0.0.1:8765/callback).");

        var verifier = SpotifyPkce.CreateCodeVerifier();
        var challenge = SpotifyPkce.CreateCodeChallenge(verifier);
        var state = SpotifyPkce.CreateState();

        var query =
            $"?client_id={Uri.EscapeDataString(clientId)}" +
            $"&response_type=code" +
            $"&redirect_uri={Uri.EscapeDataString(RedirectUri)}" +
            $"&scope={Uri.EscapeDataString(Scopes)}" +
            $"&code_challenge_method=S256" +
            $"&code_challenge={Uri.EscapeDataString(challenge)}" +
            $"&state={state}";
        var authorizeUrl = AuthorizeEndpoint + query;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        var callbackTask = WaitForCallbackAsync(timeout.Token);

        Process.Start(new ProcessStartInfo(authorizeUrl) { UseShellExecute = true });

        var (code, returnedState, error) = await callbackTask;
        if (!string.IsNullOrEmpty(error))
            throw new InvalidOperationException($"Spotify login failed: {error}");
        if (returnedState != state)
            throw new InvalidOperationException("Spotify login failed: state mismatch (possible CSRF) — retry.");
        if (string.IsNullOrEmpty(code))
            throw new InvalidOperationException("Spotify login failed: no authorization code returned.");

        var tokens = await ExchangeCodeAsync(code, verifier, clientId);
        StoreRefreshToken(tokens.RefreshToken
            ?? throw new InvalidOperationException("Spotify did not return a refresh token — retry the login."));
        _accessToken = tokens.AccessToken;
        _accessTokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(30, tokens.ExpiresInSeconds - 30));
    }

    /// <summary>Current access token, refreshing transparently; null when not connected.</summary>
    public async Task<string?> GetAccessTokenAsync()
    {
        if (_accessToken is not null && DateTimeOffset.UtcNow < _accessTokenExpiresAt)
            return _accessToken;

        var refresh = LoadRefreshToken();
        if (refresh is null) return await GetCookieAccessTokenAsync();

        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refresh,
            ["client_id"] = _clientIdProvider().Trim(),
        };
        var tokens = await PostTokenAsync(form);
        _accessToken = tokens.AccessToken;
        _accessTokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(30, tokens.ExpiresInSeconds - 30));
        if (tokens.RefreshToken is not null)
            StoreRefreshToken(tokens.RefreshToken);
        return _accessToken;
    }

    public void Logout()
    {
        _accessToken = null;
        _accessTokenExpiresAt = DateTimeOffset.MinValue;
        try { if (File.Exists(RefreshTokenPath)) File.Delete(RefreshTokenPath); } catch { }
        try { if (File.Exists(SpotifyCookiePath)) File.Delete(SpotifyCookiePath); } catch { }
    }

    // ---------- loopback callback listener ----------

    private static async Task<(string? Code, string? State, string? Error)> WaitForCallbackAsync(CancellationToken ct)
    {
        var listener = new TcpListener(IPAddress.Loopback, CallbackPort);
        listener.Start();
        try
        {
            using var client = await listener.AcceptTcpClientAsync(ct);
            await using var stream = client.GetStream();
            var buffer = new byte[8192];
            int read = await stream.ReadAsync(buffer, ct);
            var request = Encoding.ASCII.GetString(buffer, 0, read);

            // Respond quickly so the browser shows a friendly page.
            const string html = "<html><body style='font-family:sans-serif;text-align:center;margin-top:18vh'>" +
                "<h2>Echo for Windows</h2><p>Spotify connected. You can close this tab and return to the app.</p></body></html>";
            var response = "HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\n" +
                           $"Content-Length: {Encoding.UTF8.GetByteCount(html)}\r\nConnection: close\r\n\r\n{html}";
            await stream.WriteAsync(Encoding.UTF8.GetBytes(response), ct);

            return ParseCallbackRequest(request);
        }
        finally
        {
            listener.Stop();
        }
    }

    private static (string? Code, string? State, string? Error) ParseCallbackRequest(string request)
    {
        // Request line: GET /callback?code=...&state=... HTTP/1.1
        var firstLine = request.Split('\n', 2)[0].Trim();
        var parts = firstLine.Split(' ');
        if (parts.Length < 2) return (null, null, "malformed redirect request");
        var target = parts[1];
        var q = target.IndexOf('?');
        if (q < 0) return (null, null, "no query in redirect");
        string? code = null, state = null, error = null;
        foreach (var pair in target[(q + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(kv[0]);
            var val = kv.Length > 1 ? Uri.UnescapeDataString(kv[1]) : "";
            switch (key)
            {
                case "code": code = val; break;
                case "state": state = val; break;
                case "error": error = val; break;
            }
        }
        return (code, state, error);
    }

    // ---------- token endpoint ----------

    private async Task<SpotifyTokenResponse> ExchangeCodeAsync(string code, string verifier, string clientId)
    {
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = RedirectUri,
            ["client_id"] = clientId,
            ["code_verifier"] = verifier,
        };
        return await PostTokenAsync(form);
    }

    private async Task<SpotifyTokenResponse> PostTokenAsync(Dictionary<string, string> form)
    {
        using var content = new FormUrlEncodedContent(form);
        using var resp = await _http.PostAsync(TokenEndpoint, content);
        var body = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"Spotify token request failed ({(int)resp.StatusCode}): {body}");
        return SpotifyMetadataExtension.ParseTokenResponse(body);
    }

    // ---------- DPAPI refresh-token storage ----------

    private void StoreRefreshToken(string refreshToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(RefreshTokenPath)!);
        var encrypted = ProtectedData.Protect(
            Encoding.UTF8.GetBytes(refreshToken), DpapiEntropy, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(RefreshTokenPath, encrypted);
    }

    private string? LoadRefreshToken()
    {
        try
        {
            if (!File.Exists(RefreshTokenPath)) return null;
            var plain = ProtectedData.Unprotect(
                File.ReadAllBytes(RefreshTokenPath), DpapiEntropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
        catch
        {
            // Corrupt / other-user DPAPI blob: treat as disconnected.
            return null;
        }
    }
}
