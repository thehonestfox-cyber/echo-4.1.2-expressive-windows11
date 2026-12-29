using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Echo.Core.Extensions;
using Echo.Core.Models;
using Echo.Core.Services;
using Echo.Windows.Services;

namespace Echo.Windows.ViewModels;

/// <summary>F14/F15/F31 — extensions list: builtin (Offline/Unified) + discovered .echoext.json manifests.</summary>
public sealed partial class ExtensionsViewModel : ObservableObject
{
    private readonly ExtensionManager _manager;
    private readonly OfflineExtensionClient _offline;
    private readonly UnifiedExtensionClient _unified;

    private readonly ItunesPreviewExtension? _itunes;
    private readonly DeezerPreviewExtension? _deezer;
    private readonly RadioBrowserExtension? _radio;
    private readonly YoutubeMusicExtension? _ytmusic;
    private readonly List<CombineExtension> _combines;
    private readonly SpotifyAuthService? _spotifyAuth;
    private readonly SpotifyMetadataExtension? _spotify;
    private readonly SettingsService? _settings;

    public ExtensionsViewModel(ExtensionManager manager, OfflineExtensionClient offline, UnifiedExtensionClient unified,
        ItunesPreviewExtension? itunes = null, DeezerPreviewExtension? deezer = null, RadioBrowserExtension? radio = null,
        YoutubeMusicExtension? ytmusic = null, IEnumerable<CombineExtension>? combines = null,
        SpotifyMetadataExtension? spotify = null, SpotifyAuthService? spotifyAuth = null,
        SettingsService? settings = null)
    {
        _manager = manager;
        _offline = offline;
        _unified = unified;
        _itunes = itunes;
        _deezer = deezer;
        _radio = radio;
        _ytmusic = ytmusic;
        _combines = combines?.ToList() ?? new List<CombineExtension>();
        _spotify = spotify;
        _spotifyAuth = spotifyAuth;
        _settings = settings;
        _spotifyClientId = settings?.SpotifyClientId ?? "";
        // Persist the client id into settings (autosaved by SettingsService).
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SpotifyClientId) && _settings is not null
                && _settings.SpotifyClientId != SpotifyClientId)
                _settings.SpotifyClientId = SpotifyClientId;
        };
        Refresh();
        RefreshSpotifyStatus();
    }

    [ObservableProperty] private string _errorText = "";
    [ObservableProperty] private string _statusText = "";

    public ObservableCollection<ExtensionMetadata> Builtin { get; } = new();
    public ObservableCollection<ExtensionMetadata> Discovered => _manager.Discovered;
    public ExtensionManager Manager => _manager;
    public OfflineExtensionClient Offline => _offline;

    public void Refresh()
    {
        Builtin.Clear();
        Builtin.Add(_offline.Metadata);
        Builtin.Add(_unified.Metadata);
        if (_itunes is not null) Builtin.Add(_itunes.Metadata);
        if (_deezer is not null) Builtin.Add(_deezer.Metadata);
        if (_radio is not null) Builtin.Add(_radio.Metadata);
        if (_ytmusic is not null) Builtin.Add(_ytmusic.Metadata);
        foreach (var c in _combines) Builtin.Add(c.Metadata);
        if (_spotify is not null) Builtin.Add(_spotify.Metadata);
        _manager.Discover();
    }

    [RelayCommand]
    private void ToggleEnabled(ExtensionMetadata? meta)
    {
        if (meta is null) return;
        _manager.SetEnabled(meta, !meta.IsEnabled);
        StatusText = $"{meta.Name}: {(meta.IsEnabled ? "enabled" : "disabled")}";
    }

    [RelayCommand]
    private void Uninstall(ExtensionMetadata? meta)
    {
        if (meta is null) return;
        _manager.Uninstall(meta);
        StatusText = $"{meta.Name} uninstalled";
    }

    /// <summary>Imports a manifest file chosen in the UI (file picker in ExtensionsPage).</summary>
    public void ImportManifestFile(string path)
    {
        try
        {
            var meta = _manager.ImportManifest(path);
            StatusText = $"{meta.Name} imported";
            ErrorText = "";
        }
        catch (Exception ex) { ErrorText = ex.Message; }
    }

    [RelayCommand]
    private void RefreshAll() => Refresh();

    // --- Spotify connection (user's own account, OAuth PKCE in browser) ---

    [ObservableProperty] private string _spotifyClientId = "";
    [ObservableProperty] private string _spotifyStatusText = "";
    [ObservableProperty] private bool _isSpotifyConnected;

    public void RefreshSpotifyStatus()
    {
        IsSpotifyConnected = _spotifyAuth?.IsConnected ?? false;
        SpotifyStatusText = _spotifyAuth is null
            ? "Spotify unavailable in this build."
            : IsSpotifyConnected
                ? _spotifyAuth.HasCookieSession && !_spotifyAuth.HasOAuthSession
                    ? "Connected via in-app Spotify login. Your playlists/liked songs are available as metadata; play them via Combine (Spotify + YouTube Music)."
                    : "Connected. Your Spotify playlists/liked songs are available as metadata; play them via Combine (Spotify + YouTube Music)."
                : "Not connected. Use 'Log in to Spotify (in-app browser)' below, or the Client ID + Connect method.";
    }

    [RelayCommand]
    private async Task ConnectSpotifyAsync()
    {
        if (_spotifyAuth is null) { ErrorText = "Spotify auth unavailable"; return; }
        try
        {
            SpotifyStatusText = "Opening your browser — log in to Spotify…";
            await _spotifyAuth.LoginAsync();
            RefreshSpotifyStatus();
            Refresh();
            StatusText = "Spotify connected";
        }
        catch (Exception ex)
        {
            SpotifyStatusText = $"Spotify: {ex.Message}";
        }
    }

    [RelayCommand]
    private void DisconnectSpotify()
    {
        _spotifyAuth?.Logout();
        RefreshSpotifyStatus();
        Refresh();
        StatusText = "Spotify disconnected";
    }
}
