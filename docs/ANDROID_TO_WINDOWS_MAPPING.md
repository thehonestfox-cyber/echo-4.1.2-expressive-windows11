# ANDROID_TO_WINDOWS_MAPPING

| Modulo Android | Windows (file) | Note / differenze |
|---|---|---|
| `common/models` | `Echo.Core/Models/*.cs` | stessi campi; `Streamable.Media` sealed → record `StreamableMedia` con discriminator `Kind` |
| `common/clients` (27) | `Echo.Core/Clients/IMusicExtensionClient.cs` + capability flags | una sola interfaccia con `Supports*`; assenza ⇒ `NotSupported` (come Kotlin) |
| `common/helpers/PagedData` | `Echo.Core/Helpers/PagedData.cs` | Single/Continuous/Concat/Suspend → factory |
| `common/settings` | `Echo.Core/Models/SettingItem.cs` | Switch/Slider/TextInput/List/MultiChoice/OnClick |
| `extensions/repo+ExtensionLoader` | `Echo.Core/Services/ExtensionManager.cs` | DEX → manifest JSON; **nessun codice remoto eseguito** |
| `builtin/offline` | `Echo.Core/Extensions/OfflineExtension.cs` | MediaStore → scansione cartelle (TagLibSharp) |
| `builtin/unified` + UnifiedDatabase | `Echo.Core/Extensions/UnifiedExtension.cs` | Room → SQLite `library.db` |
| `extensions/db` | tabelle in `UnifiedLibraryStore` | ExtensionEntity/UserEntity → tabelle SQLite |
| `download/*` | `Echo.Core/Services/DownloadService.cs` | TaskType pipeline conservata (Loading…SaveToUnified) |
| `playback/PlayerService` | `Echo.Windows/Services/PlayerService.cs` | Media3 → MediaPlayer; session → SMTC |
| `playback/source/*` | `PlayerService.ResolveStreamable` | Server→URI/HLS; Background→video (ignorato in audio-only WinUI se assente) |
| `playback/listener/PlayerRadio` | `PlaybackQueue` + `Radio` in PlayerService | `auto_start_radio` |
| `ui/main+feed` | `HomePage/SearchPage/LibraryPage` | Fragment/Recycler → Page/ItemsRepeater |
| `ui/media` | `MediaDetailsPage` + MenuFlyout | azioni da flag modello |
| `ui/player(+queue/lyrics/info/quality/sleep)` | `PlayerPage` (sezioni) | BottomSheet → pannelli/ComboBox |
| `ui/playlist/*` | `PlaylistEditPage` + ContentDialog | create/delete/edit/save |
| `ui/extensions(+login)` | `ExtensionsPage` + `LoginPage` | WebView → WebView2; form da `LoginClient.Form` |
| `ui/settings/*` | `SettingsPage` (sezioni Look/Player/Other/FX) | stesse chiavi JSON |
| `utils/ui/prefs/*` | controlli WinUI nativi (ToggleSwitch/Slider/ComboBox) | ColorPicker nativo |
| `widget/*` | — | mini-player + SMTC (F45 NON RIP.) |
| Android Auto/Cast | — | F46 NON RIP. |
| SharedPreferences | `SettingsService` (`settings.json`) | stesse chiavi: `theme`, `amoled`, `big_cover`, `custom_theme`, `color`, `back_anim`, `bg_gradient`, `navbar_gradient`, `dynamic_player`, `player_app_color`, `scroll_bar`, `animations`, `shared_element`, `stream_quality`, `unmetered_stream_quality`, `cache_size`, `skip_silence`, `close_player`, `offload`, `keep_queue`, `auto_start_radio`, `audio_fx`, `playback_speed`, `change_pitch`, `bass_boost`, `global_fx/custom_effects`, `check_for_updates`, `last_extension`, `last_lyrics_client` |
| Room DBs | SQLite `library.db`, `downloads.db`, `extensions.db` | in `%LocalAppData%\Echo\` |
| Coil immagini | `BitmapImage` + cache HTTP | cover da `ImageHolder.Url` |
| Koin DI | `Microsoft.Extensions.DependencyInjection` in `App.xaml.cs` | singleton: Settings, Unified, Offline, ExtensionManager, PlayerService, DownloadService |
