# ANDROID_MODULE_MAP

| # | Modulo | Responsabilità | Dipende da | Input → Output |
|---|---|---|---|---|
| M1 | `common` (libreria) | contratto estensioni: modelli, client, helper, provider, settings | kotlinx, OkHttp, protobuf | — → tipi per M2/M5 |
| M2 | `:app` bootstrap/DI | Koin, tema, permessi, deep-link `echo://`, `.eapk` opener | M1, AndroidX | intent → navigation |
| M3 | `extensions/repo+loader` | download repo JSON, parse APK feature, DexClassLoader, DB estensioni/utenti | M1, Room, OkHttp | repo/file → `Extension` attive |
| M4 | `extensions/builtin/offline` | scansione MediaStore, settings blacklist/esclusioni/filtro durata | MediaStore, TagLib-equivalente Android (metadata retriever) | cartelle → Track/Album/Artist/Playlist locali |
| M5 | `extensions/builtin/unified` | aggrega music-extensions + DB liked/saved/playlist/history/download | M3, Room | query → item unificati con `extras.extensionId` |
| M6 | `download` | Downloader+Worker+TaskManager (Loading/Downloading/Merging/Tagging/SaveToUnified) | M5, WorkManager, Misc DownloadExtension | Track → file in Unified |
| M7 | `playback` | PlayerService Media3, sorgenti streamable, radio, tracking, resume, AndroidAuto | M1, Media3, M5 | queue → audio + sessione |
| M8 | `ui/main+feed` | Home/Library/Search, FeedAdapter shelves/tab/sort | M5/M7 | feed → navigazione media |
| M9 | `ui/media+playlist` | dettagli, azioni (like/save/…), CRUD playlist | M5, M6, M7 | item → azioni |
| M10 | `ui/player` | player espanso, queue, lyrics, info, quality, sleep, audiofx | M7 | stato player → UI |
| M11 | `ui/extensions+login` | gestione estensioni, login WebView/form | M3 | repo/account → sessione |
| M12 | `ui/settings+utils/ui/prefs` | Settings Player/Look/Other + preferenze custom (color/slider/switch/…) | SharedPreferences | chiavi → comportamento M4/M7/UI |
| M13 | `widget` | 3 AppWidget + ControllerHelper | M7 | broadcast → comandi player |
| M14 | `utils` | immagini (Coil), scrolling, animazioni, fast-scroller | — | — |

## Errori possibili per modulo (dai tipi eccezione nel sorgente)

`ClientException.{NotSupported,LoginRequired,Unauthorized}`,
`ExtensionLoaderException`, `ExtensionNotFoundException`,
`InvalidExtensionListException`, `RequiredExtensionsMissingException`,
`DownloadException`, `DownloaderExtensionNotFoundException`,
`PlayerException`, `AppException` — tutti mappati in `Echo.Core` come
`ClientException`/`EchoException` con gli stessi nomi.
