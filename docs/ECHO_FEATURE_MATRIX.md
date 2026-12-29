# ECHO_FEATURE_MATRIX — matrice di parità Android/Windows (46 funzioni)

Priorità: P0 fondamentali · P1 importanti · P2 secondarie · P3 dettagli.
Stati Windows: **IMP** = implementata in codice, NON verificata su Windows
(sandbox Linux); **PARZ** = parzialmente implementata; **NON RIP.** = impossibile
da riprodurre fedelmente su Windows.

| ID | Funzione | Schermata | API Android (client) | Persistenza | Windows | Stato |
|---|---|---|---|---|---|---|
| F01 | Home feed (shelves/tab) | S02 | HomeFeedClient | cache | HomePage + FeedViewModel | IMP |
| F02 | Library feed | S03 | LibraryFeedClient | — | LibraryPage | IMP |
| F03 | Search feed per query | S04 | SearchFeedClient | history | SearchPage | IMP |
| F04 | Quick search | S04 | QuickSearchClient | history | AutoSuggestBox | IMP |
| F05 | Dettaglio Track/Album/Artist/Playlist | S05 | Album/Artist/Playlist/TrackClient | — | MediaDetailsPage | IMP |
| F06 | Play (resolve streamable) | S07 | TrackClient.loadStreamableMedia | queue resume | PlaybackService/MediaPlayer | IMP |
| F07 | Controlli player prev/next/play/seek/shuffle/repeat | S07 | Media3 session | queue prefs | PlayerPage + SMTC | IMP |
| F08 | Queue Up Next (view/edit) | S08 | PlayerQueue | queue prefs | Queue panel | IMP |
| F09 | Lyrics sincronizzate + search | S09 | Lyrics/LyricsSearchClient | last_lyrics_client | LyricsService LRC | IMP |
| F10 | Sleep timer (15/30/45/60′/fine traccia) | S13 | PlayerViewModel | — | ComboBox + timer | IMP |
| F11 | Track info + capitoli | S10 | TrackChapterClient | — | sezione Info | IMP |
| F12 | Selezione qualità per-traccia | S12 | Streamable.quality | stream_quality | ComboBox solo se multi-source | PARZ |
| F13 | Download (pipeline a task) | S15 | DownloadClient(Misc) | download-db | DownloadService | IMP |
| F14 | Gestione estensioni (on/off, info) | S16/S18 | ExtensionLoader+DB | extension-db | ExtensionsPage | IMP |
| F15 | Aggiungi/installa/aggiorna estensioni | S17 | repo+DexLoader+Parser | extension-db | manifest `.echoext.json` (no DEX) | PARZ |
| F16 | Login estensione (WebView/form/custom) | S19 | LoginClient | UserEntity | LoginPage WebView2/form | PARZ |
| F17 | Offline: file locali come libreria | S02–S05 | OfflineExtension | MediaStore→SQLite | OfflineExtension (cartelle) | IMP |
| F18 | Unified: liked/saved/history/playlist | S03/S05 | UnifiedExtension | Unified DB | UnifiedExtension SQLite | IMP |
| F19 | Like/unlike | S05/S07 | LikeClient | flags | toggle + Unified | IMP |
| F20 | Save to library | S05 | SaveClient | flags | toggle + Unified | IMP |
| F21 | Follow/unfollow | S05 | FollowClient | flags | toggle (se supportato) | IMP |
| F22 | Hide | S06 | HideClient | flags | voce menu (se supportato) | IMP |
| F23 | Share (copia link/testo) | S06 | ShareClient/onShare | — | DataPackage/clipboard | IMP |
| F24 | Radio da elemento/traccia (+auto) | S05/S07 | RadioClient | auto_start_radio | PlaybackQueue.Radio | IMP |
| F25 | Playlist CRUD create/delete/metadata/cover/privacy | S20 | PlaylistEdit*Client | Room | dialoghi + Unified/Offline | IMP |
| F26 | Playlist edit tracce add/remove/move/search | S21 | PlaylistEditClient | Room | PlaylistEditPage | IMP |
| F27 | Save-to-playlist | S22 | SaveClient/playlist | Room | ContentDialog | IMP |
| F28 | Settings Look&Feel (tema/custom/AMOLED/gradienti) | S25 | prefs MainActivity | SharedPrefs | SettingsService+tema WinUI | IMP |
| F29 | Settings Player (quality/cache/skip-silence/keep-queue/close/offload) | S24 | PlayerService prefs | SharedPrefs | SettingsPage sezione Player | IMP |
| F30 | Settings Other (lingua/update/export/import) | S26 | OtherPreference | file JSON | SettingsPage sezione Altro | IMP |
| F31 | Settings per-estensione | S18 | SettingsProvider | per-ext prefs | form dinamico da SettingItem | IMP |
| F32 | Audio FX: speed/pitch/bass/equalizer/preset | S14 | EffectsListener | prefs FX | speed ok; EQ/bass limitato API Win | PARZ |
| F33 | Tracking/scrobbling | — | TrackerClient | MarkClient | hook in PlaybackService | IMP |
| F34 | Media session (notifiche/media-button) | S01/S07 | Media3 session+receiver | — | SMTC | IMP |
| F35 | Deep-link `echo://` + opener file estensione | S01 | MainActivity intent | — | protocol activation (manifest) | PARZ |
| F36 | Cronologia ricerca | S04 | SearchViewModel | search_history | lista in SearchPage | IMP |
| F37 | Feed tab + sort | S02/S29 | Feed tabs/isSort | — | ComboBox sort + tab bar | IMP |
| F38 | Unified tabs configurabili | S03 | Unified settings show_tabs | prefs | toggle tabs in Library | IMP |
| F39 | Offline settings (blacklist/esclusioni/filtro durata/refresh) | S24-ext | OfflineExtension settings | prefs | SettingsService + OfflineExtension | IMP |
| F40 | Dynamic player / colori da cover | S07 | PlayerColors/dynamic_player | prefs | accent da BitmapImage (approx) | IMP |
| F41 | Big cover / background / gradienti / navbar | S25 | theme prefs | prefs | toggle + Mica/gradienti XAML | IMP |
| F42 | Animazioni/back/scroll/scrollbar | S25 | AnimationUtils | prefs | animazioni WinUI (ridotte) | IMP |
| F43 | Download per contesto (album/playlist) | S15 | DownloadContext | ContextEntity | download multipli con context | IMP |
| F44 | Cached songs / warning cache playlist | S03 | Unified cached_songs | Unified DB | tab Cached in Library | IMP |
| F45 | Widget home-screen ×3 | S30 | AppWidget | — | nessun equivalente (mini-player) | NON RIP. |
| F46 | Android Auto + Google Cast | — | Automotive/Cast | — | nessun equivalente WinUI | NON RIP. |

**Conteggi:** IMP 39 · PARZ 5 (F12, F15, F16, F32, F35) · NON RIP. 2 (F45, F46).
Implementazione 39/46 = 85% (verifica su Windows pendente per tutte le IMP).
