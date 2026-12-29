using System.Text.Json;
using System.Text.RegularExpressions;
using Echo.Core.Clients;

namespace Echo.Core.Extensions;

/// <summary>Device-authorization response (RFC 8628 style endpoints on
/// accounts.spotify.com, as used by Spotify's own desktop/web clients).</summary>
public sealed record SpotifyDeviceAuthorization(
    string DeviceCode, string UserCode, string VerificationUriComplete);

/// <summary>
/// Pure parsing helpers for the Spotify device-flow token minting used
/// when the user has an sp_dc session cookie (in-app WebView login):
/// authorize → open verification page (with the session) → approve the
/// user code via /pair/api/resolve → exchange device_code for a token.
/// The open.spotify.com get_access_token endpoint now rejects plain
/// sp_dc exchanges (TOTP-gated), which is why the reference Android
/// extension mints desktop device-flow tokens instead. Only parsing
/// lives here (unit-tested); HTTP lives in Echo.Windows SpotifyAuthService.
/// </summary>
public static class SpotifyDeviceFlow
{
    public static SpotifyDeviceAuthorization ParseDeviceAuthorization(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.String)
            throw new EchoException($"Spotify device authorization failed: {err.GetString()}");
        string Required(string name)
        {
            if (root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(v.GetString()))
                return v.GetString()!;
            throw new EchoException($"Spotify device authorization response missing '{name}'");
        }
        return new SpotifyDeviceAuthorization(
            Required("device_code"),
            Required("user_code"),
            Required("verification_uri_complete"));
    }

    /// <summary>flow_ctx query value of the verification URL, without the
    /// ":timestamp" suffix Spotify appends when resolving.</summary>
    public static string? ExtractFlowContext(string? verificationUrl)
    {
        if (string.IsNullOrWhiteSpace(verificationUrl)) return null;
        int i = verificationUrl.IndexOf("flow_ctx=", StringComparison.Ordinal);
        if (i < 0) return null;
        var rest = verificationUrl[(i + "flow_ctx=".Length)..];
        int amp = rest.IndexOf('&');
        if (amp >= 0) rest = rest[..amp];
        var value = Uri.UnescapeDataString(rest);
        int colon = value.IndexOf(':');
        if (colon >= 0) value = value[..colon];
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    /// <summary>CSRF token embedded in the verification page as
    /// __NEXT_DATA__ JSON (props.initialToken).</summary>
    public static string? ExtractInitialToken(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return null;
        var m = Regex.Match(html,
            "<script id=\"__NEXT_DATA__\"[^>]*>(.*?)</script>",
            RegexOptions.Singleline);
        if (!m.Success) return null;
        try
        {
            using var doc = JsonDocument.Parse(m.Groups[1].Value);
            if (doc.RootElement.TryGetProperty("props", out var props)
                && props.TryGetProperty("initialToken", out var tok)
                && tok.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(tok.GetString()))
                return tok.GetString();
        }
        catch { /* malformed NEXT_DATA: treated as missing */ }
        return null;
    }

    /// <summary>True when /pair/api/resolve answered {"result":"ok"}.</summary>
    public static bool ParsePairResolve(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("result", out var r)
                && r.ValueKind == JsonValueKind.String
                && r.GetString() == "ok";
        }
        catch { return false; }
    }
}
