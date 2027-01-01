# PROJECT_ISSUES

- **K1 — Strumenti RE in sandbox:** nessun Java/JADX/APKTool/aapt2 e nessun
  accesso apt (permessi). Usati Androguard 4.1.4 (pip, venv locale) + sorgente
  nightly. Impatto: nessun sorgente decompilato riga-per-riga dall'APK; le
  classi app offuscate R8 (solo 316 nomi leggibili su 12.098) sono state
  correlate ai nomi sorgente nightly (stesso `versionCode 854`, stessa revision
  `626768779a7a13b22ce3067e320c906f7d52737f`).
- **K2 — Build Windows impossibile qui:** sandbox Linux senza .NET SDK; WinUI 3
  richiede Windows. Nessuna build/MSIX dichiarato. Test xUnit scritti ma non eseguiti.
- **K3 — Estensioni Android DEX non portabili:** `.eapk` caricati via
  DexClassLoader in `ExtensionLoader.kt`; su Windows serve riscrittura C# per
  estensione. Il loader Windows accetta solo manifest `.echoext.json`.
- **K4 — WebView login:** Android usa WebViewClientFactory + Request Inspector;
  su Windows WebView2 è disponibile ma i cookie/flow specifici dipendono
  dall'estensione (non verificati senza estensione reale).
- **K5 — Audio FX:** Android usa AudioEffects/equalizer di sistema (AndroidX
  Media3 + effetti). Windows non espone un equalizer nazionale per MediaPlayer:
  gli slider sono persistiti e mappati su preset quando disponibili; bass boost
  non applicabile via API pubblica standard.
- **K6 — Cast / Android Auto / widget:** nessun equivalente desktop 1:1
  (Windows: SMTC; nessun widget home-screen, nessun Android Auto). Documentati
  come IMPOSSIBILI DA RIPRODURRE fedelmente / sostituiti.
- **K8 — RISOLTO via GitHub Actions:** build/test reali su runner Windows
  (run verde https://github.com/thehonestfox-cyber/echo-4.1.2-expressive-windows11/actions/runs/52571553126). In sandbox resta impossibile scaricare .NET SDK/NuGet.
- **K10 — Avvio silenzioso segnalato dall'utente (in diagnosi):** doppio clic
  su `Echo.Windows.exe` nella cartella estratta senza finestra. `OnLaunched`
  non aveva try/catch: aggiunto `StartupDiagnostics` (trace in
  `%LOCALAPPDATA%\Echo\startup-trace.log`, errori in `startup-error.log`,
  MessageBox nativo sugli errori fatali, step MainWindow protetti) + verifica
  CI dei file runtime nella publish. Al prossimo feedback: leggere i due log.
- **K11 — Estensioni Android (.eapk) non installabili su Windows (per design):**
  i pacchetti `.eapk` contengono bytecode DEX per il runtime Android e non
  possono essere caricati da nessun processo Windows. L'import ora rifiuta
  esplicitamente i `.eapk` con spiegazione e accetta manifest Windows
  `.echoext.json` (validati: id/name obbligatori). Nuovi builtin nativi:
  Deezer (preview 30s, API pubblica) e Radio Browser (radio live,
  radio-browser.info). Le estensioni Android omonime (YouTube Music ecc.)
  richiederebbero riscritture native caso per caso — non promesse.
- **K12 — Title bardrag su tutta la finestra (RISOLTO):** `SetTitleBar(NavView)`
  rendeva draggabile l'intera finestra; ora la regione di trascinamento è solo
  la striscia dedicata `AppTitleBar` (48px). Doppio clic solo lì massimizza.
- **K13 — Combine/Spotify/YouTube Music (richiesti da dutixlf/echo-combine-extension):**
  il repo distribuisce pacchetti `.eapk` Android (DEX) — non caricabili su
  Windows. Implementati equivalenti nativi Windows: `YoutubeMusicExtension`
  (InnerTube: ricerca/album/artisti/player; stream diretti itag 251/140...
  quando disponibili — formati ciphered/PO-token segnalati esplicitamente)
  e `CombineExtension` (porting della logica Android: metadata Deezer +
  audio YouTube Music con matching titoli normalizzati, identità metadata
  preservata, stream metadata scartati). **Spotify non implementata**: API
  senza credenziali inesistente (richiede app registrata dall'utente +
  login OAuth; le preview sono state rimosse da Spotify nel 2024).
- **K8-bis — `XamlCompiler.exe` (net472) esce 1 in silenzio su windows-2022**
  quando lanciato dall'Exec della dotnet CLI: la build WinUI usa **VS2022
  MSBuild.exe** (compilatore XAML in-process), che inoltre riporta gli errori
  reali. Workflow aggiornato di conseguenza.
- **K8 — SDK non scaricabile in sandbox (aggiornato):** tentato il download di
  .NET SDK 8.0.404 da `github.com` (asset assenti/404) e da
  `builds.dotnet.microsoft.com` (connessione `000`, host fuori allowlist egress);
  `api.nuget.org` irraggiungibile. Quindi in questo ambiente non è possibile
  né `dotnet build` né `dotnet test`, nemmeno per `Echo.Core` (net8.0).
  Evidenza: curl `https://builds.dotnet.microsoft.com/dotnet/Sdk/8.0.404/...`
  → HTTP 000, 0 byte. Serve una macchina Windows 11 (script in `packaging/`).
- **K9 — WebView2:** aggiunto il pacchetto NuGet `Microsoft.Web.WebView2`
  1.0.2739.15 al progetto WinUI (prima mancante per `LoginPage`).
- **K7 — Licenza:** sorgente originale UPL (= GPLv3 + sorgente pubblico
  obbligatorio). Questo repo deve restare pubblico con sorgente completo;
  il codice Windows derivato deve essere concesso sotto gli stessi termini.
  Il sorgente nightly estratto NON è versionato (solo hash/analisi).

- **K13 UPDATE (run `52599654336` GREEN, commit `eaa9afc`):** Search fixed — `SearchViewModel` now loads EVERY provider tab (was first/Offline only, hence empty results); home feed merges all providers; quick search aggregates all providers. **Spotify implemented** as metadata-only extension with user-supplied Client ID + OAuth 2.0 Authorization Code + PKCE (system browser, loopback redirect `http://127.0.0.1:8765/callback`, refresh token DPAPI-encrypted in `%LOCALAPPDATA%\Echo\spotify-refresh.dpapi`). `Combine (Spotify + YouTube Music)` instance added: Spotify identity/playlists, YTM full audio, Deezer 30s-preview fallback. Emoji transport buttons replaced with FontIcon glyphs (E892/E893). Tests 29/29.

- **K14 (analizzato run post-`52599654336`):** valutata `TheWinner02/echo-spotify-extension` (Android/Kotlin, `.eapk`, **nessuna licenza**, richiede libreria privata per compilare). Meccanismo reale: login WebView su `accounts.spotify.com` con cattura cookie `sp_dc` + token desktop impersonato (device-flow auto-approvato) + API interne `api-partner`/GraphQL `pathfinder` + `spclient` protobuf + **audio Spotify AES-CTR decriptato**, segreti TOTP scaricati da file GitHub di terze parti. **Decisione:** NON portata (codice senza licenza non copiabile; `.eapk` non eseguibile su Windows; decriptazione audio = aggiramento protezioni; API interne fragili/insicure). Nessun form email/password nell'app: Spotify non offre API password a terze parti e raccoglierle in-app sarebbe insicuro/bloccato. **Implementato invece** lo stesso modello di login "normale": pagina WebView2 su `accounts.spotify.com` vera (password digitata solo su Spotify, Echo non la vede) → cattura `sp_dc` → DPAPI → token web; fallback incolla-`sp_dc`; metodo ufficiale OAuth PKCE con Client ID invariato. Audio resta via Combine (YTM/Deezer).
- **K15 (test reale utente, screenshot 2026-12-29):** login in-app WebView2 riuscita (`Logged in as thehonestfox`, Web Player) e `sp_dc` catturato, ma scambio token `open.spotify.com/get_access_token` rifiutato (endpoint ora TOTP-gated) → il metodo cookie restava inutilizzabile. **Fix:** in `SpotifyAuthService.GetCookieAccessTokenAsync` dopo i due endpoint web (con Referer/Origin) si usa il minting **desktop device-flow** con la sessione `sp_dc` (device authorize → pagina di verifica `flow_ctx`+CSRF `props.initialToken` → `/pair/api/resolve` → exchange `device_code`), stesso meccanismo token del repo di riferimento ma senza API interne/audio. Errori token ora diagnostici (`LastTokenError`, mostrato nella pagina login, timer fermato con retry manuale). Parser in `Echo.Core.SpotifyDeviceFlow` (testati). Resta da confermare sulla macchina utente che il token device-flow sia accettato da `api.spotify.com/v1` per le playlist.
- **K16 (feedback utente, screenshot Home):** (1) Home rotta da `JsonException` (`'<' is an invalid start`) di un provider che risponde HTML: catch solo-EchoException nel merge home → catch-all per provider con `Shelf.Error`; guardia non-JSON in `Spotify.GetJsonAsync`. (2) Riproduzione da ricerca apparentemente muta: errori non-Echo sfuggivano a Unified/Combine/App-resolver (catch solo `EchoException`) e `PlayerVm.ErrorText` non era bindato da nessuna XAML visibile → catch-all con ultimo errore nel messaggio finale, `ErrorText` nel mini-player (ripulito a play/track-change). (3) Librerie vuote: `Unified.LoadLibraryFeed` era solo-locale (mai delegata a Spotify) e cambio tab in Library/Home non ricaricava (manca hook su `SelectedTab`) → tab provider prefissate `<extId>:<tabId>` + reload al cambio tab. (4) Navigazione su richiesta utente: rimossi Downloads/Now Playing, Extensions in basso (footer), `IsSettingsVisible=False` (rimuove il doppione "Impostazioni" localizzato). Glifi ▶/⇄/♥ sostituiti.
- **K17 (feedback visivo utente con screenshot Android vs Windows):** Home Windows era lista di solo testo (niente copertine) vs Home Android con greeting, quick-picks con cover e shelf orizzontali a card. Fix: converter `UrlToImageSourceConverter`/`MillisToDurationConverter` (registrati in App.xaml); template shelf riscritti in Home/Search/Library — righe traccia con cover 48px + durata, shelf Items a card orizzontali 160px con cover (playlist/album/artisti) scorrevoli; saluto orario in Home (`Good morning/afternoon/evening`); copertina grande in MediaDetails + cover nelle sue righe; in Search aggiunta la resa delle shelf Items (prima invisibili) con click → dettagli. Resta fuori (step successivo se richiesto): griglia quick-picks 2-col "Good evening" e chrome mobile (bottom-nav Android non applicabile a desktop).
- **K18 (richiesta utente esplicita, 2026-12-29):** rimozione COMPLETA da app e codice di: pagine Estensioni e Impostazioni, tutti i provider di rete (Spotify+auth/DPAPI, Deezer, iTunes, Radio Browser, YouTube Music, Combine×2) e relative connessioni, ExtensionManager, tab della Libreria (UI+VM; pagina Library ridotta a placeholder vuoto). Resta solo il provider locale Offline (file locali) dentro Unified. Su richiesta futura verranno rifatti da zero. I file DPAPI/token Spotify già presenti sulla macchina utente restano inerti (l'app non li legge più). Scrollbar allineate al bordo destro della finestra (padding destro spostato sul contenuto, ScrollViewer a tutta larghezza).
- **K19 (correzione utente a K18):** i pulsanti di accesso a Estensioni e Impostazioni NON dovevano essere rimossi — solo il contenuto interno delle pagine (provider/connessioni/opzioni). Ripristinate le voci footer in navigazione e le due pagine come placeholder vuoti (titolo soltanto, nessun ViewModel). Provider e connessioni restano rimossi da codice come richiesto.
- **K20:** rimossa dal codice la pagina Search interna (box di ricerca, cronologia, risultati rapidi e risultati): pagina ridotta a placeholder con il solo titolo e `SearchViewModel` cancellato; il pulsante Search nel menu resta. Rimossi anche `LoadSearchFeed`/`LoadQuickSearch` da interfaccia, Unified e Offline e il modello `QuickSearchItem`. Nella Home rimossa ogni logica di controllo/merge dei provider: `Unified.LoadHomeFeed` restituisce solo gli scaffali locali (liked/history/downloads, filtrati se vuoti) e `HomeViewModel` legge direttamente il feed locale dell'estensione Offline senza tab né messaggio "No home content from any provider". Resta il filtro locale `SearchTracks` usato dall'editor playlist per aggiungere brani.
- **K21:** rimosso dalla Home il controllo sull'ora del giorno (`DateTime.Now.Hour` → Good morning/afternoon/evening); il titolo della pagina è fisso: "Home" (`HomeViewModel.Title`, binding aggiornato in `HomePage.xaml`).
- **K22:** barra musicale rifatta 1:1 sul riferimento utente (screenshot): tempi sopra lo slider (bianchi, 12px), slider arancione (#FF7A18 track/thumb via override risorse Slider) bordo-a-bordo, cover 48px + titolo 15/artista 12 a sinistra, trasporti centrati (ghost, icone 17px), cerchio centrale da logo pieno a **anello gradiente blu** (#39C2FF→#0E8CFF→#245BFF, interno scuro #1B1E28, glyph bianco) con rimozione del code-behind che applicava l'ImageBrush del logo; a destra solo speaker/fullscreen/open/more (slider volume rimosso). Sfondo barra solido #15171E.
- **K23:** supporto .eapk nel setup (richiesta utente): `Echo.iss` registra l'associazione file `.eapk` → Echo (task selezionato di default, HKCU, rimovibile in disinstallazione) e l'app, se lanciata con un .eapk negli argomenti, lo copia in `%LOCALAPPDATA%\Echo\extensions`, ne verifica la struttura ZIP e mostra un dialogo. Limite onesto: il codice Android (DEX) di un .eapk **non può essere eseguito su Windows** — il file viene conservato, non eseguito; servono porte native C#.
