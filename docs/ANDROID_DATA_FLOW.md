# ANDROID_DATA_FLOW

```mermaid
flowchart LR
    REPO[Repo JSON estensioni] -->|OkHttp| LOADER[ExtensionLoader<br/>DexClassLoader]
    LOADER --> MUS[MusicExtensions]
    LOADER --> LYR[LyricsExtensions]
    LOADER --> TRK[TrackerExtensions]
    MUS -->|Home/Search/Library Feed| FEEDUI[Feed UI shelves]
    MUS -->|loadStreamableMedia| SRC[StreamableLoader]
    SRC --> SVC[PlayerService Media3]
    OFF[OfflineExtension<br/>MediaStore] --> MUS
    UNI[UnifiedExtension<br/>Room DB] --> MUS
    SVC -->|onTrackChanged| TRK
    SVC -->|lyrics| LYR
    DL[Downloader/Worker] -->|DownloadClient| FILE[(File + tag)]
    FILE -->|SaveToUnifiedTask| UNI
    SET[SharedPreferences] --> SVC
    SET --> OFF
    SET --> UI[UI tema/animazioni]
    DBE[(extension-db)] --> LOADER
    DBD[(download-db)] --> DL
```

## Flussi principali

1. **Avvio**: `MainApplication` → Koin `App` → `ExtensionLoader` carica da
   DB+file (`ExtensionParser` legge feature dal manifest dell'APK estensione) →
   Unified riceve `setMusicExtensions(...)` → Home chiede `loadHomeFeed` a
   `last_extension` (fallback Unified).
2. **Play**: tap track → `PlayerViewModel` → queue (`EchoMediaItem`+extras con
   extensionId) → `StreamableResolver` → Media3 → aggiornamento UI/notifica/
   widget/SMTC-equivalente; `PlayerRadio` (se `auto_start_radio`) accoda radio.
3. **Download**: `Downloader.add(track, context)` → riga `DownloadEntity` →
   `DownloadWorker` → task Loading (risolve Server) → Downloading (HTTP) →
   Merging (se più sorgenti) → Tagging (metadata) → SaveToUnified (DB+file).
4. **Login**: `LoginClient` (WebView con `WebViewRequest` inspector / Form /
   CustomInput) → cookie/token salvati in `UserEntity` → `isLoggedIn`.
5. **Settings**: chiavi in `SETTINGS_NAME` lette da PlayerService
   (`stream_quality`, `cache_size`, `skip_silence`, `offload`, …), Offline
   (blacklist…), MainActivity (tema/colori/animazioni).

## Persistenza

Room DBs: `extension-db` (ExtensionEntity, UserEntity, CurrentUser),
`download-db` (DownloadEntity, ContextEntity), Unified DB (liked/saved/
playlist/history). SharedPreferences per settings + queue (`queue_tracks`,
`queue_contexts`, `queue_index`, `position`, `shuffle`, `repeat`… in
`ResumptionUtils`). Cache: OkHttp + Media3 (`cache_size`).
