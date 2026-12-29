# ANDROID_CLASS_MAP

## `common` (80 file — contratto pubblico per estensioni)

- Tipi: `Extension<T>` sealed → `MusicExtension(client, lyricsClient?,
  trackerClient?)`, `TrackerExtension`, `LyricsExtension`, `MiscExtension`.
  (Struttura esatta: campi `metadata: Metadata`, `instance: Injectable<T>`.)
- Client (interfacce): vedi `ANDROID_CODE_ANALYSIS.md` (27).
- Modelli: `Track(type Song/Podcast/VideoSong/Video/HorizontalVideo,
  isPlayable Yes/RegionLocked/…, streamables, artists, album, duration…)`,
  `Album`, `Artist`, `Playlist`, `User`, `EchoMediaItem` + `Lists`,
  `Streamable/Media{Server,Background,Subtitle}/Source`, `Feed/Tab/Shelf`,
  `PagedData{Single,Suspend,Continuous,Concat}`, `Lyrics{Simple,Synced…}`,
  `Chapter`, `Radio`, `Date`, `ImageHolder`, `Metadata`, `ExtensionType
  {MUSIC,TRACKER,LYRICS,MISC}` (feature string `dev.brahmkshatriya.echo.<t>`),
  `ImportType`, `DownloadContext`, `NetworkRequest/Connection`, `Progress`.
- Helper: `Page`, `ContinuationCallback`, `Injectable<T>`, `WebViewClient`,
  `WebViewRequest`.
- Provider iniettati: `MusicExtensionsProvider`, `LyricsExtensionsProvider`,
  `TrackerExtensionsProvider`, `MiscExtensionsProvider`, `SettingsProvider`,
  `GlobalSettingsProvider`, `MetadataProvider`, `NetworkConnectionProvider`,
  `MessageFlowProvider`, `WebViewClientProvider`.
- Settings framework: `Settings`, `SettingItem` e sottotipi
  (`SettingSwitch/Slider/TextInput/List/MultipleChoice/OnClick/Category`).

## `app` (231 file — classi chiave)

| Classe | Ruolo |
|---|---|
| `MainActivity` / `MainApplication` | entry, tema (`THEME_KEY=theme`, `AMOLED_KEY=amoled`, …), Koin |
| `di/DI`, `di/App` | grafo DI (scope, DB, loader, downloader) |
| `extensions/ExtensionLoader` | flows music/lyrics/tracker/misc, cache, `LAST_EXTENSION_KEY` |
| `extensions/repo/{ExtensionParser,DexLoader,AppRepository,CombinedRepository,FileRepository}` | repo + caricamento DEX |
| `extensions/builtin/offline/OfflineExtension` | client completo su file locali |
| `extensions/builtin/unified/UnifiedExtension` (+`UnifiedDatabase`) | aggregatore |
| `download/Downloader` (`add/cancel/restart/cancelAll/deleteDownload/deleteContext`) | download orchestration |
| `download/tasks/{Loading,Downloading,Merging,Tagging,SaveToUnified,Base}Task` + `TaskManager` | pipeline a stati |
| `playback/PlayerService` | MediaLibraryService, costanti pref (`stream_quality`…) |
| `playback/{ShufflePlayer,PlayerCallback,MediaItemUtils,ResumptionUtils,AndroidAutoCallback}` | queue/session/resume/auto |
| `playback/source/{StreamableLoader,StreamableResolver,StreamableMediaSource,StreamableDataSource,RawDataSource}` | risoluzione stream |
| `playback/listener/{PlayerRadio,PlayerEventListener,TrackingListener,AudioFocusListener,EffectsListener,MediaSessionServiceListener}` | radio-auto, tracking, FX |
| `ui/main/{MainFragment,HomeFragment,LibraryFragment,search/*}` | shell + search/quick-search |
| `ui/feed/{FeedFragment,FeedViewModel,FeedAdapter,FeedSort*,TabsAdapter}` | rendering shelves |
| `ui/media/{MediaFragment,MediaDetailsFragment,more/*}` | pagina elemento + menu azioni |
| `ui/player/{PlayerFragment,PlayerViewModel,more/{lyrics,upnext,info},quality,sleep,audiofx}` | player completo |
| `ui/playlist/{create,delete,edit,save}/*` | CRUD playlist |
| `ui/extensions/{.../add,list,login,manage}` | gestione estensioni |
| `ui/settings/{SettingsPlayer,SettingsLook,SettingsOther,AudioEffects,Base,BottomSheet}` | impostazioni |
| `widget/{BaseWidget,WidgetVertical,WidgetCircle,WidgetHorizontal,ControllerHelper}` | widget |

Relazioni verificate: UI → ViewModel → `App` (DI) → provider estensioni →
client `common`; PlayerService ↔ PlayerViewModel via binder/session;
Downloader → UnifiedExtension (SaveToUnifiedTask).
