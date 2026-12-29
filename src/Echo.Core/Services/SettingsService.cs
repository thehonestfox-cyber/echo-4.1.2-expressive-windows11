using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Echo.Core.Services;

/// <summary>
/// Mirror of the Android SharedPreferences keys (SETTINGS_NAME) — property
/// names are the exact Android keys so imports/exports stay compatible.
/// Persisted as settings.json in the app-local folder (F28-F30, F41-F42).
/// </summary>
public sealed partial class SettingsService : ObservableObject
{
    private readonly string _filePath;
    private readonly object _lock = new();
    private Dictionary<string, JsonElement> _raw = new();
    private bool _suppressSave = true; // until ctor finished initializing/loading

    public SettingsService(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Echo", "settings.json");
        Load();
        _suppressSave = false;
    }

    // --- Look & Feel (MainActivity keys) ---
    [ObservableProperty] private string _theme = "system";            // theme: light|dark|system
    [ObservableProperty] private bool _amoled;
    [ObservableProperty] private bool _big_cover;
    [ObservableProperty] private bool _custom_theme;
    [ObservableProperty] private string _color = "";                   // custom accent hex
    [ObservableProperty] private bool _back_anim = true;
    [ObservableProperty] private bool _bg_gradient = true;
    [ObservableProperty] private bool _navbar_gradient = true;
    [ObservableProperty] private bool _dynamic_player = true;
    [ObservableProperty] private string _player_app_color = "";
    [ObservableProperty] private bool _scroll_bar = true;
    [ObservableProperty] private bool _animations = true;
    [ObservableProperty] private bool _shared_element = true;          // SCROLL_ANIMATIONS_KEY
    [ObservableProperty] private bool _show_background = true;

    // --- Player (PlayerService keys) ---
    [ObservableProperty] private string _stream_quality = "auto";
    [ObservableProperty] private string _unmetered_stream_quality = "auto";
    [ObservableProperty] private int _cache_size = 512;                // MB
    [ObservableProperty] private bool _skip_silence;
    [ObservableProperty] private bool _close_player;
    [ObservableProperty] private bool _offload;                        // MORE_BRAIN_CAPACITY
    [ObservableProperty] private bool _keep_queue = true;
    [ObservableProperty] private bool _auto_start_radio;

    // --- Audio FX (EffectsListener keys) ---
    [ObservableProperty] private double _playback_speed = 1.0;
    [ObservableProperty] private bool _change_pitch = true;
    [ObservableProperty] private int _bass_boost;
    [ObservableProperty] private bool _global_fx;
    [ObservableProperty] private bool _custom_effects;

    // --- Other / state ---
    [ObservableProperty] private bool _check_for_updates = true;
    [ObservableProperty] private string _language = "system";
    [ObservableProperty] private string _last_extension = "unified";
    [ObservableProperty] private string _last_lyrics_client = "";
    [ObservableProperty] private bool _refresh_library_on_reload = true;
    [ObservableProperty] private int _duration_filter;                 // seconds, 0 = off (Offline)
    [ObservableProperty] private string _blacklist_folders = "";
    [ObservableProperty] private string _blacklist_folder_keywords = "";
    [ObservableProperty] private string _artist_exclusions = "";
    [ObservableProperty] private bool _show_tabs = true;               // Unified tabs

    public string FilePath => _filePath;
    public IReadOnlyDictionary<string, JsonElement> Raw => _raw;

    partial void OnThemeChanged(string value) { if (!_suppressSave) Save(); }
    partial void OnAmoledChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnBigCoverChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnCustomThemeChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnColorChanged(string value) { if (!_suppressSave) Save(); }
    partial void OnBackAnimChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnBgGradientChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnNavbarGradientChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnDynamicPlayerChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnPlayerAppColorChanged(string value) { if (!_suppressSave) Save(); }
    partial void OnScrollBarChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnAnimationsChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnSharedElementChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnShowBackgroundChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnStreamQualityChanged(string value) { if (!_suppressSave) Save(); }
    partial void OnUnmeteredStreamQualityChanged(string value) { if (!_suppressSave) Save(); }
    partial void OnCacheSizeChanged(int value) { if (!_suppressSave) Save(); }
    partial void OnSkipSilenceChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnClosePlayerChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnOffloadChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnKeepQueueChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnAutoStartRadioChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnPlaybackSpeedChanged(double value) { if (!_suppressSave) Save(); }
    partial void OnChangePitchChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnBassBoostChanged(int value) { if (!_suppressSave) Save(); }
    partial void OnGlobalFxChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnCustomEffectsChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnCheckForUpdatesChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnLanguageChanged(string value) { if (!_suppressSave) Save(); }
    partial void OnLastExtensionChanged(string value) { if (!_suppressSave) Save(); }
    partial void OnLastLyricsClientChanged(string value) { if (!_suppressSave) Save(); }
    partial void OnRefreshLibraryOnReloadChanged(bool value) { if (!_suppressSave) Save(); }
    partial void OnDurationFilterChanged(int value) { if (!_suppressSave) Save(); }
    partial void OnBlacklistFoldersChanged(string value) { if (!_suppressSave) Save(); }
    partial void OnBlacklistFolderKeywordsChanged(string value) { if (!_suppressSave) Save(); }
    partial void OnArtistExclusionsChanged(string value) { if (!_suppressSave) Save(); }
    partial void OnShowTabsChanged(bool value) { if (!_suppressSave) Save(); }
    // Every property setter persists immediately (SharedPreferences parity).
    public void Save()
    {
        lock (_lock)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            var dict = new Dictionary<string, object?>
            {
                ["theme"] = Theme, ["amoled"] = Amoled, ["big_cover"] = BigCover,
                ["custom_theme"] = CustomTheme, ["color"] = Color, ["back_anim"] = BackAnim,
                ["bg_gradient"] = BgGradient, ["navbar_gradient"] = NavbarGradient,
                ["dynamic_player"] = DynamicPlayer, ["player_app_color"] = PlayerAppColor,
                ["scroll_bar"] = ScrollBar, ["animations"] = Animations,
                ["shared_element"] = SharedElement, ["show_background"] = ShowBackground,
                ["stream_quality"] = StreamQuality, ["unmetered_stream_quality"] = UnmeteredStreamQuality,
                ["cache_size"] = CacheSize, ["skip_silence"] = SkipSilence,
                ["close_player"] = ClosePlayer, ["offload"] = Offload,
                ["keep_queue"] = KeepQueue, ["auto_start_radio"] = AutoStartRadio,
                ["playback_speed"] = PlaybackSpeed, ["change_pitch"] = ChangePitch,
                ["bass_boost"] = BassBoost, ["global_fx"] = GlobalFx, ["custom_effects"] = CustomEffects,
                ["check_for_updates"] = CheckForUpdates, ["language"] = Language,
                ["last_extension"] = LastExtension, ["last_lyrics_client"] = LastLyricsClient,
                ["refresh_library_on_reload"] = RefreshLibraryOnReload,
                ["duration_filter"] = DurationFilter, ["blacklist_folders"] = BlacklistFolders,
                ["blacklist_folder_keywords"] = BlacklistFolderKeywords,
                ["artist_exclusions"] = ArtistExclusions, ["show_tabs"] = ShowTabs,
            };
            File.WriteAllText(_filePath, JsonSerializer.Serialize(dict, JsonOpts));
        }
    }

    public void Load()
    {
        _suppressSave = true;
        lock (_lock)
        {
            if (!File.Exists(_filePath)) { _suppressSave = false; return; }
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(_filePath));
                _raw = doc.RootElement.EnumerateObject()
                    .ToDictionary(p => p.Name, p => p.Value.Clone());
                string S(string k, string d) => _raw.TryGetValue(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? d : d;
                bool B(string k, bool d) => _raw.TryGetValue(k, out var v) && (v.ValueKind is JsonValueKind.True or JsonValueKind.False) ? v.GetBoolean() : d;
                int I(string k, int d) => _raw.TryGetValue(k, out var v) && v.TryGetInt32(out var i) ? i : d;
                double D(string k, double d) => _raw.TryGetValue(k, out var v) && v.TryGetDouble(out var x) ? x : d;
                Theme = S("theme", Theme); Amoled = B("amoled", Amoled); BigCover = B("big_cover", BigCover);
                CustomTheme = B("custom_theme", CustomTheme); Color = S("color", Color);
                BackAnim = B("back_anim", BackAnim); BgGradient = B("bg_gradient", BgGradient);
                NavbarGradient = B("navbar_gradient", NavbarGradient); DynamicPlayer = B("dynamic_player", DynamicPlayer);
                PlayerAppColor = S("player_app_color", PlayerAppColor); ScrollBar = B("scroll_bar", ScrollBar);
                Animations = B("animations", Animations); SharedElement = B("shared_element", SharedElement);
                ShowBackground = B("show_background", ShowBackground);
                StreamQuality = S("stream_quality", StreamQuality);
                UnmeteredStreamQuality = S("unmetered_stream_quality", UnmeteredStreamQuality);
                CacheSize = I("cache_size", CacheSize); SkipSilence = B("skip_silence", SkipSilence);
                ClosePlayer = B("close_player", ClosePlayer); Offload = B("offload", Offload);
                KeepQueue = B("keep_queue", KeepQueue); AutoStartRadio = B("auto_start_radio", AutoStartRadio);
                PlaybackSpeed = D("playback_speed", PlaybackSpeed); ChangePitch = B("change_pitch", ChangePitch);
                BassBoost = I("bass_boost", BassBoost); GlobalFx = B("global_fx", GlobalFx);
                CustomEffects = B("custom_effects", CustomEffects);
                CheckForUpdates = B("check_for_updates", CheckForUpdates); Language = S("language", Language);
                LastExtension = S("last_extension", LastExtension);
                LastLyricsClient = S("last_lyrics_client", LastLyricsClient);
                RefreshLibraryOnReload = B("refresh_library_on_reload", RefreshLibraryOnReload);
                DurationFilter = I("duration_filter", DurationFilter);
                BlacklistFolders = S("blacklist_folders", BlacklistFolders);
                BlacklistFolderKeywords = S("blacklist_folder_keywords", BlacklistFolderKeywords);
                ArtistExclusions = S("artist_exclusions", ArtistExclusions);
                ShowTabs = B("show_tabs", ShowTabs);
            }
            catch { /* corrupt settings file: keep defaults, next Save overwrites */ }
            finally { _suppressSave = false; }
        }
        _suppressSave = false;
    }

    /// <summary>F30: export/import settings as JSON (Android Other settings).</summary>
    public string ExportJson() => File.Exists(_filePath) ? File.ReadAllText(_filePath) : "{}";
    public void ImportJson(string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        File.WriteAllText(_filePath, json);
        Load();
    }

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
}
