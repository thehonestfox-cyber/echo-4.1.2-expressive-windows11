# ANDROID_API_ANALYSIS

Echo **non ha un backend proprio**: `README` originale — "hosts zero content",
"intended for offline use only by default; the user manages any external
sources". Le API di rete sono quelle **delle estensioni installate**.

## Contratto client → operazioni di rete attese in un'estensione C#

| Client | Operazioni (da `common/clients/*.kt`) | Trasporto tipico (verificato nel contratto) |
|---|---|---|
| `TrackClient` | `loadTrack`, `loadStreamableMedia(Streamable)` | HTTP/JSON dell'estensione → `Streamable.Media.Server(sources)` |
| `HomeFeedClient` / `LibraryFeedClient` / `SearchFeedClient` | `loadHomeFeed/loadLibraryFeed/loadSearchFeed(query)` → `Feed<Shelf>` | paginato via `PagedData` |
| `QuickSearchClient` | quick search items | idem |
| `Album/Artist/PlaylistClient` | load + tracks/feed | idem |
| `RadioClient` | `loadTracks(radio)` | idem |
| `LyricsClient/LyricsSearchClient` | `loadLyrics(track)` / search | testo/LRC |
| `LoginClient` | WebView/Form/CustomInput, `isLoggedIn`, users | cookie/session dell'estensione |
| `Like/Save/Follow/Hide/Share` | mutazioni su account/servizio | HTTP autenticato dell'estensione |
| `DownloadClient` (Misc) | risolve server per download | URL diretti firmati |
| `TrackerClient` | `onTrackChanged/onMarkAsPlayed` | scrobbling (es. Last.fm-style) |

## WebViewRequest

`helpers/WebViewRequest.kt`: richieste con headers+cookie eseguite nel WebView
di sistema (Request Inspector) per superare protezioni che richiedono JS.
Su Windows l'equivalente è WebView2 + `HttpClient` con cookie jar — usato solo
dalla pagina Login (`LoginPage`), mai per aggirare DRM/autenticazioni:
se un servizio richiede login, la UI mostra `LoginRequired` (come Android).

## Repository estensioni

`extensions/repo`: liste JSON remote (`AppRepository/CombinedRepository`) di
`Metadata` (repoUrl/updateUrl/className). Installazione: download APK →
`ExtensionParser` (feature nel manifest) → `DexClassLoader` → Room
`extension-db`. **Su Windows questo flusso non è eseguibile** (DEX): sostituito
da manifest `.echoext.json` firmati solo come formato dati (nessun codice
nativo caricato da file scaricati — sicurezza).

## Endpoint nel client

Nessun endpoint di servizio musicale nel codice app/common (verificato:
nessun host musicale hardcoded; gli URL presenti sono sample Google GTV nei
test extension e stringhe UI). Firebase solo con `google-services.json`.
