# NIGHTLY_FEATURES

Funzionalità presenti nel sorgente nightly (dettaglio completo in
`ECHO_FEATURE_MATRIX.md`). Evidenze: file Kotlin/layout/string-keys citati.

## P0 — fondamentali
- Home feed a shelves/tab (`ui/feed`, `HomeFeedClient`), Library feed, Search
  feed + QuickSearch con cronologia query (`ui/main/search`).
- Riproduzione: queue persistente (`KEEP_QUEUE`), shuffle/repeat, resume
  (`ResumptionUtils`), qualità stream metered/unmetered, skip-silence,
  cache size, sleep timer, radio automatica, capitoli traccia.
- Dettagli media (Track/Album/Artist/Playlist) con header collassabile,
  like/save/follow/hide/share/download.
- Player espanso + mini-player, Up Next (queue editabile), Lyrics sincronizzate
  (+ricerca lyrics client), Track info, selezione qualità, audio FX.
- Download con pipeline a task e stati (`DownloadFragment`).
- Estensioni: lista, aggiungi da repo/link/file, installa/aggiorna/disinstalla,
  abilita/disabilita, login multi-utente (WebView/form/custom), impostazioni
  per estensione.
- OfflineExtension (file locali) + UnifiedExtension (libreria) builtin.

## P1 — importanti
- Playlist: crea/elimina/modifica (titolo/cover/privacy), aggiungi/rimuovi/
  riordina tracce, cerca tracce da aggiungere, salva-in-playlist.
- Impostazioni Look&Feel complete (tema/custom color/AMOLED/gradienti/
  dynamic player/big cover/scrollbar/animazioni).
- Impostazioni Player (tutte le chiavi §ANDROID_CODE_ANALYSIS) + Other
  (lingua, check update, export/import settings).
- Tracking/scrobbling via TrackerExtension, notifiche+media button, widget ×3,
  Android Auto, Cast (transitivo), picture-in-picture? (non dichiarato: assente).

## P2/P3 — secondarie / dettagli
- Sort dei feed, tabs configurabili Unified (`show_tabs`), filtro durata &
  blacklist Offline, esclusioni artisti, refresh library on reload.
- Animazioni transizione/shared-element, fast-scroll, KenBurns header,
  palette dinamica da cover (`PlayerColors`), history ricerca.
