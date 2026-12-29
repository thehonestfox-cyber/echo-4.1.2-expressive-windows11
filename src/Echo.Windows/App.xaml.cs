using Echo.Core.Clients;
using Echo.Core.Extensions;
using Echo.Core.Models;
using Echo.Core.Services;
using Echo.Windows.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace Echo.Windows;

/// <summary>F28 theme bootstrap + DI (mirror of di/DI.kt + App.kt Koin graph).</summary>
public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;
    public static MainWindow? MainWindowInstance { get; private set; }

    public App()
    {
        StartupDiagnostics.Trace("App ctor start");
        UnhandledException += (_, e) =>
        {
            // Never die silently: log + tell the user, keep the app alive.
            StartupDiagnostics.ReportUnhandled(e.Exception);
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            StartupDiagnostics.LogError("AppDomain", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            StartupDiagnostics.LogError("UnobservedTask", e.Exception.Flatten().InnerException ?? e.Exception);
            e.SetObserved();
        };
        InitializeComponent();
        StartupDiagnostics.Trace("App ctor done");
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try { Launch(args); }
        catch (Exception ex) { StartupDiagnostics.Fatal(ex); }
    }

    private void Launch(LaunchActivatedEventArgs args)
    {
        var settings = new SettingsService();
        var unified = new UnifiedExtensionClient();
        var offline = new OfflineExtensionClient(settings)
        {
            AudioFolders = new[]
            {
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Music"),
            },
        };
        var itunes = new ItunesPreviewExtension();
        var deezer = new DeezerPreviewExtension();
        var radio = new RadioBrowserExtension();
        var ytmusic = new YoutubeMusicExtension();
        // Combine (native port of dutixlf/echo-combine-extension): Deezer
        // metadata + YouTube Music audio streams.
        var combine = new CombineExtension(deezer, new IMusicExtensionClient[] { ytmusic });
        // Spotify: USER's own account metadata (playlists/library) via OAuth
        // PKCE with their registered app client id; audio via Combine+YouTube
        // Music (Deezer previews as fallback).
        var spotifyAuth = new SpotifyAuthService(() => settings.SpotifyClientId);
        var spotify = new SpotifyMetadataExtension(
            () => spotifyAuth.GetAccessTokenAsync(), onLogout: () => spotifyAuth.Logout());
        var combineSpotify = new CombineExtension(
            spotify, new IMusicExtensionClient[] { ytmusic, deezer }, combineId: "combine-spotify");
        unified.SetMusicExtensions(new IMusicExtensionClient[] { offline, itunes, deezer, radio, ytmusic, combine, spotify, combineSpotify });

        var extensions = new ExtensionManager();
        extensions.Discover();
        StartupDiagnostics.Trace("extensions discovered");

        var downloads = new DownloadService();
        var player = new PlayerService(new QueueStateStore());
        player.KeepQueueEnabled = () => settings.KeepQueue;

        // Download pipeline hooks (F13): unified registration + offline stream resolution.
        downloads.OnSavedToUnified = (track, path) =>
            unified.RegisterDownload((Track)track.WithExtension(track.ExtensionId.Length > 0 ? track.ExtensionId : "offline"), path);
        downloads.MediaResolver = track =>
            offline.LoadStreamableMedia(track.Streamables.FirstOrDefault()
                ?? throw ClientException.NotSupported("Download (track has no streamable)"));

        // Playback stream resolution (F06): owner extension by extras.extension_id,
        // otherwise local file path (Offline), otherwise first music extension.
        player.StreamResolver = async track =>
        {
            var allExtensions = new IMusicExtensionClient[] { offline, itunes, deezer, radio, ytmusic, combine, spotify, combineSpotify };
            if (!string.IsNullOrEmpty(track.ExtensionId) && track.ExtensionId != "unified")
            {
                var owner = allExtensions.FirstOrDefault(e => e.Metadata.Id == track.ExtensionId);
                if (owner is not null)
                {
                    var owned = track.Streamables.FirstOrDefault()
                        ?? new Streamable(track.Id, 0, StreamableMediaType.Server);
                    try { return await owner.LoadStreamableMedia(owned); }
                    catch (Exception) { /* fall through to generic resolution */ }
                }
            }
            if (File.Exists(track.Id))
                return await offline.LoadStreamableMedia(new Streamable(track.Id, 0, StreamableMediaType.Server));
            var streamable = track.Streamables.FirstOrDefault()
                ?? throw ClientException.NotSupported("Track has no streamable media");
            string? lastError = null;
            foreach (var ext in allExtensions)
            {
                try { return await ext.LoadStreamableMedia(streamable); }
                catch (Exception ex)
                {
                    lastError = $"{ext.Metadata.Name}: {ex.Message}";
                    /* try next extension */
                }
            }
            throw ClientException.NotSupported("No extension can resolve this track"
                + (lastError is null ? "" : $" (last error: {lastError})"));
        };
        player.TrackChangedHook = track => track is null
            ? Task.CompletedTask
            : unified.OnTrackChanged(track);

        var services = new ServiceCollection();
        services.AddSingleton(settings);
        services.AddSingleton(unified);
        services.AddSingleton(offline);
        services.AddSingleton(itunes);
        services.AddSingleton(deezer);
        services.AddSingleton(radio);
        services.AddSingleton(ytmusic);
        services.AddSingleton<CombineExtension>(combine);
        services.AddSingleton<CombineExtension>(combineSpotify);
        services.AddSingleton(spotifyAuth);
        services.AddSingleton(spotify);
        services.AddSingleton(extensions);
        services.AddSingleton(downloads);
        services.AddSingleton(player);
        services.AddTransient<ViewModels.PlayerViewModel>();
        services.AddTransient<ViewModels.HomeViewModel>();
        services.AddTransient<ViewModels.SearchViewModel>();
        services.AddTransient<ViewModels.LibraryViewModel>();
        services.AddTransient<ViewModels.MediaDetailsViewModel>();
        services.AddTransient<ViewModels.DownloadsViewModel>();
        services.AddTransient<ViewModels.ExtensionsViewModel>();
        services.AddTransient<ViewModels.SettingsViewModel>();
        services.AddTransient<ViewModels.MainViewModel>();
        Services = services.BuildServiceProvider();
        StartupDiagnostics.Trace("DI ready");

        StartupDiagnostics.Trace("creating MainWindow");
        var window = new MainWindow();
        MainWindowInstance = window;

        // F28: light/dark/system from settings (Android THEME_KEY).
        // NOTE: Application.RequestedTheme setter throws COMException
        // (0x80131515) in unpackaged WinUI 3 on some machines once a
        // non-system theme is persisted — apply the theme to the window's
        // root element instead (same mechanism as SettingsPage live apply).
        try
        {
            var theme = settings.Theme switch
            {
                "light" => ElementTheme.Light,
                "dark" => ElementTheme.Dark,
                _ => ElementTheme.Default, // "system": follow OS
            };
            if (theme != ElementTheme.Default && window.Content is FrameworkElement root)
                root.RequestedTheme = theme;
            StartupDiagnostics.Trace($"theme applied: {settings.Theme}");
        }
        catch (Exception ex) { StartupDiagnostics.LogError("ApplyTheme", ex); }

        window.Activate();
        StartupDiagnostics.Trace("MainWindow activated");
    }

    public static T Get<T>() where T : notnull => Services.GetRequiredService<T>();
}
