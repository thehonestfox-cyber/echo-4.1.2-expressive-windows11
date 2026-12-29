# ANDROID_CODE_ANALYSIS

Base: sorgente nightly (311 file `.kt`: `app` 231 + `common` 80), verificato
contro le classi DEX dell'APK (316 nomi app leggibili + correlazione).

## `common` — contratto estensioni (80 file)

- `Extension.kt`: sealed `Extension<T>` → `MusicExtension`, `TrackerExtension`,
  `LyricsExtension`, `MiscExtension`; proprietà `id/type/isEnabled/name/version`
  da `Metadata` (className, path, importType, repoUrl, updateUrl, icon, …).
- `clients/` (27): `TrackClient.loadTrack/loadStreamableMedia`,
  `HomeFeedClient`, `LibraryFeedClient`, `SearchFeedClient`, `QuickSearchClient`,
  `AlbumClient`, `ArtistClient`, `PlaylistClient`, `PlaylistEditClient`
  (+Cover/Privacy/Listener), `RadioClient`, `LyricsClient`,
  `LyricsSearchClient`, `LoginClient` (WebView/Form/CustomInput),
  `LikeClient`, `SaveClient`, `FollowClient`, `HideClient`, `ShareClient`,
  `DownloadClient`, `TrackerClient`, `TrackerMarkClient`,
  `TrackChapterClient`, `SettingsChangeListenerClient`.
  Non supportata ⇒ `ClientException.NotSupported/LoginRequired/Unauthorized`.
- `models/` (25): `EchoMediaItem` (sealed: Track/Album/Artist/Playlist/User),
  `Streamable` (Media.Server/Background/Subtitle + Source), `Feed`+`Tab`+
  `Shelf`, `Lyrics`, `Chapter`, `Radio`, `User`, `Date`, `ImageHolder`,
  `NetworkRequest/Connection`, `Progress`, `DownloadContext`.
- `helpers/`: `PagedData` (Single/Suspend/Continuous/Concat — paginazione
  uniforme dei feed), `Page`, `ContinuationCallback`, `Injectable`,
  `WebViewClient/WebViewRequest` (request inspector per login).
- `providers/` (10): `MusicExtensionsProvider`, `LyricsExtensionsProvider`,
  `TrackerExtensionsProvider`, `MiscExtensionsProvider`, `SettingsProvider`,
  `GlobalSettingsProvider`, `MetadataProvider`, `NetworkConnectionProvider`,
  `MessageFlowProvider`, `WebViewClientProvider` — iniettate nelle estensioni.
- `settings/` (10): `Settings`, `SettingItem` (Switch/Slider/TextInput/
  List/MultipleChoice/OnClick) — le estensioni dichiarano le proprie preferenze.

## `app` — applicazione (231 file)

| Area | File chiave | Responsabilità |
|---|---|---|
| Bootstrap | `MainActivity.kt`, `MainApplication.kt`, `di/{DI,App}.kt` | Koin, tema, permessi, deep-link, player UI |
| Playback | `playback/{PlayerService,PlayerCallback,ShufflePlayer,ResumptionUtils}.kt` | Media3 service, queue, resume, comandi |
| Playback | `playback/{listener,renderer,source}/*` | audio-focus, radio-auto, tracking, sorgenti streamable |
| Estensioni | `extensions/{ExtensionLoader,ExtensionUtils,InstallationUtils}.kt`, `repo/*` | DexClassLoader, parser APK, repo JSON, install/update |
| Builtin | `extensions/builtin/offline/*` | MediaStore → libreria locale (plate settings in `OfflineExtension`) |
| Builtin | `extensions/builtin/unified/*` | DB aggregato liked/saved/playlist/download/history |
| Download | `download/{Downloader,DownloadWorker}.kt`, `tasks/*` | pipeline Loading→Downloading→Merging→Tagging→SaveToUnified |
| UI | `ui/{main,feed,media,player,playlist,extensions,download,settings,common}` | Fragment/ViewModel/RecyclerView (104 layout) |
| Widget | `widget/*` | 3 widget home-screen |
| Utils | `utils/{ContextUtils,image,ui/prefs,ui/scrolling}` | prefs, immagini Coil, scroller |

## Logiche rilevanti per il porting

- **Feed**: `FeedViewModel` carica `PagedData<Shelf>` per tab; sort tabs
  separati (`Feed.isSort`). Home = `HomeFeedClient`, Library =
  `LibraryFeedClient` dell'estensione attiva (default Unified).
- **Player**: `StreamableLoader/Resolver` carica `Streamable.Media.Server`
  con qualità ordinata (`Streamable.quality`); `quality` preferita da
  `stream_quality`/`unmetered_stream_quality` + rete (`NetworkConnectionProvider`).
- **Radio**: `PlayerRadio` con `auto_start_radio`; **SleepTimer** bottom-sheet.
- **Lyrics**: `LyricsViewModel` con `last_lyrics_client`, item sincronizzati.
- **Download**: `Downloader.add/cancel/restart/cancelAll/deleteDownload/
  deleteContext`, `TaskManager` progress per `TaskType`.
- **Estensioni**: `ExtensionLoader` (music/lyrics/tracker/misc flows),
  `repo/{AppRepository,CombinedRepository,FileRepository,DexLoader,ExtensionParser}`
  — parser legge la `uses-feature dev.brahmkshatriya.echo.<type>` dal manifest APK.
