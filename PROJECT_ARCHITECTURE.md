# PROJECT_ARCHITECTURE — Echo for Windows 11

Vedi anche `docs/ANDROID_ARCHITECTURE.md` (originale) e
`docs/ANDROID_TO_WINDOWS_MAPPING.md` (mapping modulo per modulo).

## Layer Windows

```mermaid
flowchart TB
    UI[Echo.Windows<br/>WinUI 3 · XAML · MVVM] --> VM[ViewModels<br/>CommunityToolkit.Mvvm]
    VM --> CORE[Echo.Core<br/>modelli + client + servizi]
    CORE --> EXT[Estensioni<br/>Offline · Unified · manifest .echoext.json]
    CORE --> DB[(SQLite<br/>UnifiedLibrary / downloads)]
    CORE --> SET[SettingsService<br/>JSON · chiavi Android 1:1]
    UI --> SMTC[SystemMediaTransportControls]
    UI --> MP[MediaPlayer<br/>audio locale / stream URL]
    EXT -->|HTTP solo se l'estensione lo dichiara| NET[Internet]
```

### Echo.Core (net8.0, nessun riferimento WinUI)

- `Models/` — mirror dei modelli Kotlin `common`: `EchoMediaItem`, `Track`,
  `Album`, `Artist`, `Playlist`, `Streamable`, `Feed`, `Shelf`, `Lyrics`,
  `ExtensionMetadata`, `PagedData<T>` (Single/Continuous/Concat/Suspend).
- `Clients/` — interfacce mirror di `common/clients` (27 client): raggruppate in
  `IMusicExtensionClient` con capability `HomeFeed`, `SearchFeed`, `Track`,
  `Album`, `Artist`, `Playlist`, `Radio`, `Lyrics`, `Like`, `Save`, `Follow`,
  `Hide`, `Share`, `Login`, `Download`, `Tracker` — una funzione lancia
  `ClientException.NotSupported` se l'estensione non la dichiara (come Kotlin).
- `Extensions/Builtin/` — `OfflineExtension` (scansione cartelle audio con
  TagLibSharp, blacklist cartelle/keyword, esclusioni artisti, filtro durata),
  `UnifiedExtension` (libreria SQLite: liked, salvati, playlist editabili,
  cronologia play, download indicizzati).
- `Services/` — `PlaybackQueue` (shuffle/repeat/sleep-timer, logica pura
  testabile), `DownloadService` (HTTP→file, progress, cancel, tag ID3),
  `LyricsService` (parser LRC + ricerca via estensioni lyrics),
  `SettingsService` (stesse chiavi: `theme`, `amoled`, `stream_quality`, …),
  `ExtensionManager` (scoperta su disco di `.echoext.json`, enable/disable).
- `Helpers/` — `ClientException` (LoginRequired/Unauthorized/NotSupported),
  `PagedData`, `ContinuationCallback`→`TaskCompletionSource`.

### Echo.Windows (net8.0-windows10.0.19041, WinUI 3, unpackaged di default)

- `App.xaml(.cs)` — DI (`Microsoft.Extensions.DependencyInjection`), bootstrap
  estensioni builtin + cartella estensioni utente, tema da SettingsService.
- `MainWindow` — `NavigationView` (Home/Search/Library/Downloads/Extensions/
  Settings), mini-player persistente, `MediaPlayer` + SMTC, Mica backdrop.
- `Views/` — Home (shelves da `Feed`), Search (+QuickSearch), Library,
  MediaDetails (track/album/artist/playlist), Downloads, Extensions
  (+Login WebView2), Settings (Look & Feel / Player / Other / Audio FX stub
  reale via `MediaPlayer.AudioDeviceOutput`? no: sliders persistiti + preset
  applicati dove Windows lo consente — vedi Known Issues).
- `ViewModels/` — un VM per pagina; comandi `RelayCommand` reali, nessun
  pulsante decorativo.

### Persistenza

| Dato Android | Windows |
|---|---|
| Room `extension-db` (ExtensionEntity/UserEntity) | SQLite `extensions.db` (Echo.Core) |
| Room `download-db` (DownloadEntity/ContextEntity) | SQLite `downloads.db` |
| Room UnifiedDatabase | SQLite `library.db` (UnifiedExtension) |
| SharedPreferences `SETTINGS_NAME` | `settings.json` (stesse chiavi) |
| Cache OkHttp/Media3 | cartella cache app + `CacheSizeMb` |

Token di login: **mai** in chiaro nel codice; persistiti solo da
`UnifiedLibrary` tramite `Protector` DPAPI wrapper (`Windows` project:
`DpapiTokenStore` con `ProtectedData.Protect`, CurrentUser scope).
