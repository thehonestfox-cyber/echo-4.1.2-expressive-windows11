using Echo.Core.Clients;
using Echo.Core.Extensions;
using Echo.Core.Models;
using Echo.Core.Services;
using Echo.Windows.Services;
using System.IO.Compression;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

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
        // All network providers + Extensions/Settings UIs removed per user
        // request (2026-12-29): only the local Offline extension remains.
        // To be rebuilt from scratch in a future iteration if requested.
        unified.SetMusicExtensions(new IMusicExtensionClient[] { offline });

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
            var allExtensions = new IMusicExtensionClient[] { offline };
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
        services.AddSingleton(downloads);
        services.AddSingleton(player);
        services.AddTransient<ViewModels.PlayerViewModel>();
        services.AddTransient<ViewModels.HomeViewModel>();
        services.AddTransient<ViewModels.MediaDetailsViewModel>();
        services.AddTransient<ViewModels.DownloadsViewModel>();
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

        // K23: launched via the installer's .eapk file association
        // (shell passes the file as "%1"): copy it into the local
        // extensions folder and tell the user. Android DEX code cannot
        // run on Windows, so the package is stored, never executed.
        var eapkPath = FindEapkArgument(args.Arguments);
        if (eapkPath is not null)
        {
            StartupDiagnostics.Trace($"Eapk file association launch: {eapkPath}");
            _ = HandleEapkFileAsync(window, eapkPath);
        }
    }

    /// <summary>Finds an existing .eapk path in the launch arguments (shell
    /// association passes it quoted as "%1"; quoted paths keep spaces).</summary>
    private static string? FindEapkArgument(string? arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments)) return null;
        var candidates = new List<string>();
        candidates.AddRange(arguments.Split('"', StringSplitOptions.RemoveEmptyEntries));
        candidates.AddRange(arguments.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
        foreach (var raw in candidates)
        {
            var token = raw.Trim();
            if (token.EndsWith(".eapk", StringComparison.OrdinalIgnoreCase) && File.Exists(token))
                return token;
        }
        return null;
    }

    /// <summary>K23: copies a received .eapk into %LOCALAPPDATA%\Echo\extensions
    /// and shows a dialog. The package is stored, never executed: running
    /// extensions on Windows requires native (C#) ports.</summary>
    private static async Task HandleEapkFileAsync(Window window, string eapkPath)
    {
        try
        {
            var fileName = Path.GetFileName(eapkPath);
            var destDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Echo", "extensions");
            Directory.CreateDirectory(destDir);
            var dest = Path.Combine(destDir, fileName);
            File.Copy(eapkPath, dest, overwrite: true);

            string info;
            try
            {
                using var zip = new ZipArchive(File.OpenRead(eapkPath));
                info = $"Pacchetto ZIP valido: {zip.Entries.Count} file, {zip.Entries.Sum(e => e.Length) / 1024} KB.";
            }
            catch { info = "Il file non sembra un pacchetto .eapk valido (ZIP non leggibile)."; }

            StartupDiagnostics.Trace($"Eapk copied to {dest} ({info})");
            var dialog = new ContentDialog
            {
                Title = "File .eapk ricevuto",
                Content = $"\"{fileName}\" è stato copiato in:\n{dest}\n\n{info}\n\nNota: i pacchetti .eapk contengono codice Android (DEX) e non possono essere eseguiti su Windows. Echo per Windows carica solo estensioni native (C#): questo file è conservato nella cartella estensioni, ma non verrà eseguito finché non ne esiste una versione nativa.",
                PrimaryButtonText = "OK",
                XamlRoot = (window.Content as FrameworkElement)?.XamlRoot,
            };
            await dialog.ShowAsync();
        }
        catch (Exception ex) { StartupDiagnostics.LogError("HandleEapkFile", ex); }
    }

    public static T Get<T>() where T : notnull => Services.GetRequiredService<T>();
}
