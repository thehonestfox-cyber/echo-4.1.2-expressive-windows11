# PROJECT_CHANGELOG

## 2026-12-29 — Estensioni native YouTube Music + Combine (Deezer+YTM)

- `YoutubeMusicExtension`: client InnerTube WEB_REMIX (ricerca con parser
  tollerante dei musicResponsiveListItemRenderer, browse album/artista,
  player per dettagli e selezione formato audio diretto itag 251/140...).
  I formati solo cifrati producono un errore esplicito (serve signature
  deciphering / PO token di YouTube): niente falsi successi.
- `CombineExtension`: porting nativo della logica di
  dutixlf/echo-combine-extension — provider metadata (Deezer) per
  ricerca/feed/dettagli/azioni libreria, provider audio (YouTube Music)
  per gli stream; matching con normalizzazione titoli (rimozione
  feat/ft, diacritici), identità del brano metadata preservata, stream
  del metadata provider mai risolti. Pairing fisso Deezer+YTM (l'originale
  Android è configurabile via settings).
- Cablati in App (DI + Unified + risoluzione stream) e nella pagina
  Estensioni. Test: +7 parser/combine (25/25 verdi in CI).
  Spotify non inclusa: richiede credenziali OAuth personali (vedi K13).

## 2026-12-29 — Title bar drag fix + nuove estensioni builtin (Deezer, Radio Browser)

- `MainWindow`: regione di trascinamento ristretta alla striscia `AppTitleBar`
  (48px) — prima `SetTitleBar(NavView)` rendeva tutta la finestra una title bar.
- `ExtensionManager.ImportManifest`: rifiuto esplicito dei pacchetti Android
  `.eapk` con spiegazione; validazione campi manifest (id/name). Il picker
  accetta `.eapk` per mostrare il messaggio.
- Nuove estensioni native Windows: `DeezerPreviewExtension` (API pubblica
  api.deezer.com, preview 30s, chart/search/album/artist) e
  `RadioBrowserExtension` (radio-browser.info, stazioni live in streaming).
  Cablate in App DI + Unified + risoluzione stream; 3 nuovi test parser
  (totale 18/18 verdi in CI).

## 2026-12-29 — GitHub Actions Windows build (CI verde)

- Aggiunto `.github/workflows/windows-build.yml` (windows-2022, .NET SDK
  8.0.404): restore, build Echo.Core, test xUnit, build+publish Echo.Windows
  x64 via VS MSBuild, installer Inno Setup, artefatti `Echo-Windows-x64`,
  `Echo-Setup-x64`, `Echo-Build-Logs`. Trigger: push (main/arena/**), PR,
  workflow_dispatch. Run verde: https://github.com/thehonestfox-cyber/echo-4.1.2-expressive-windows11/actions/runs/52571553126
- Correzioni emerse dalla CI (errori reali, nessun workaround finto):
  hook parziali MVVM Toolkit → `PropertyChanged`; campi snake_case →
  camelCase in SettingsService; `PlaybackQueue.SetQueue` ordine CurrentIndex;
  Scan() List<Track>; lambda async playlist; XAML `Window.Resources` →
  `Application.Resources`, `Symbol=PuzzlePiece` → `AllApps`; DataTemplate via
  risorsa XAML; `ListViewSelectionMode`; `DependencyProperty.UnsetValue`;
  `MediaPlayerAudioDeviceType.Multimedia`; SMTC da `MediaPlayer`; lambda
  SMTC con parametro `_` che oscurava il discard; `UriKind.Absolute`;
  `CookieManager.DeleteAllCookies()` (SDK WebView2 1.0.2739 senza
  `Profile.DeleteBrowsingDataAsync`); pin WinAppSDK 1.6.240923002 (il
  .000000 non esiste su NuGet). Vedi K8-bis per XamlCompiler.exe.

## 2026-12-29 — Fase finale A–G (secondo turno)

- Audit completo Fase A e correzioni (vedi PROJECT_STATUS): reload Offline,
  autosave SettingsService su tutte le chiavi, tipizzazione switch
  MediaDetails, cast WithExtension, using Input, pacchetto WebView2.
- Tentativo Fase B in sandbox Linux: SDK .NET 8.0.404 non scaricabile
  (egress allowlist: builds.dotnet.microsoft.com/nuget.org irraggiungibili).
- Fase C: `ItunesPreviewExtension` (API pubblica iTunes Search/Lookup, preview
  30s), ricerca unificata a tab per-estensione, deleghe Unified, persistenza
  coda/download, crea playlist + save-to-playlist, lyrics sidecar, clear session.
- Fase D: MicaBackdrop applicata in MainWindow.
- Fase E: `packaging/build-release.ps1` + `packaging/Echo.iss` (publish
  self-contained, installer Inno Setup, MSIX opzionale) — non eseguiti qui.
- Test xUnit: 15 (4 nuovi). Matrice confermata: 39 IMP / 5 PARZ / 2 NON RIP.

## 2026-12-29 — Fasi 1–6 (primo consegnato)

- Scaricati da Google Drive (cartella fornita dall'utente) e verificati con
  SHA-256: `Echo_4.1.2_Expressive.apk`, `echo-nightly-4.1.2.854_6267687-854-.zip`.
- FASE 1: analisi APK con Androguard (manifest, permessi, componenti, DEX,
  risorse, firme, librerie native). Report in `docs/`.
- FASE 2: ZIP nightly identificato come sorgente Kotlin completo
  (app 231 file + common 80 file); confronto APK↔nightly.
- FASE 3–4: mappe moduli/classi/flussi e matrice funzionalità (46 voci).
- FASE 5–6: soluzione C# `Echo.Windows.sln`:
  - `Echo.Core` (.NET 8): modelli/client `common`, OfflineExtension,
    UnifiedExtension+SQLite, PlaybackQueue, DownloadService, Lyrics LRC,
    SettingsService, ExtensionManager.
  - `Echo.Windows` (WinUI 3): NavigationView Fluent/Mica, Home, Search,
    Library, MediaDetails, Player+SMTC+queue+lyrics, Downloads, Extensions
    (+login WebView2), Settings (Look/Player/Other).
  - `Echo.Core.Tests` (xUnit).
- Onestà di verifica: build Windows/MSIX/test NON eseguiti (sandbox Linux);
  vedi `docs/ECHO_TEST_REPORT.md` e `docs/ECHO_KNOWN_ISSUES.md`.

## 2026-12-29 — Ricerca corretta + Spotify (account utente) via Combine

- Fix ricerca: `SearchViewModel` carica TUTTE le tab dei provider (prima solo la prima = Offline, vuota); home unificata su tutti i provider; quick search aggregata.
- Spotify: estensione metadata nativa (`SpotifyMetadataExtension`) — nessuna chiave inclusa: l'utente registra la propria app gratuita su developer.spotify.com, aggiunge il redirect `http://127.0.0.1:8765/callback` e incolla il Client ID in Echo → Estensioni → "Connect Spotify" (OAuth PKCE nel browser di sistema; refresh token DPAPI).
- Nuova istanza `Combine (Spotify + YouTube Music)`: playlist/libreria Spotify, audio completo da YouTube Music (fallback anteprime Deezer 30s).
- Pulsanti transport: glifi FontIcon E892/E893 al posto delle emoji (renderizzate come quadratini).
- CI verde run `52599654336` (xUnit 29/29): `Echo-Windows-x64` 81.714.523 B, `Echo-Setup-x64` 53.983.373 B.

## 2026-12-29 — Spotify: login normale in-app (WebView2 + cookie sessione)

- Valutata e NON portata `TheWinner02/echo-spotify-extension` (Android, senza licenza, API interne + audio decriptato): vedi K14.
- Nuova pagina `SpotifyLoginPage`: login vero su accounts.spotify.com dentro Echo (email/password solo su Spotify; Echo conserva solo il cookie `sp_dc`, DPAPI). Nessun Client ID necessario con questo metodo; fallback "incolla sp_dc"; resta anche il metodo ufficiale OAuth PKCE.
- Parser token web-player + estrattore `sp_dc` in Echo.Core (testati).
## 2026-12-29 — Spotify cookie: token via desktop device-flow (K15)

- Su macchina reale lo scambio `get_access_token` con `sp_dc` viene rifiutato (TOTP): aggiunti entrambi gli endpoint web con header completi e, come fallback, minting token via device-flow desktop usando la sessione `sp_dc` salvata. Errori espliciti in pagina (`LastTokenError`).
## 2026-12-29 — Playback/Librerie/Home robusti + navigazione semplificata (K16)

- Home: un provider che risponde HTML non rompe più tutta la pagina (shelf di errore per-provider).
- Playback: eccezioni non-Echo dei provider non bloccano più la risoluzione (fall-through con ultimo errore riportato); errore visibile nel mini-player.
- Libreria: tab dei provider incluse (Spotify: playlist/libreria) accanto a quelle locali; il cambio tab ricarica davvero il contenuto.
- Nav: rimossi Downloads e Now Playing; Extensions spostata in basso (footer) al posto del doppione Impostazioni.
## 2026-12-29 — Restyling Home/Ricerca/Libreria stile Android (K17)

- Copertine visualizzate ovunque (righe traccia 48px, card playlist/album 160px orizzontali), durate nelle righe, saluto orario in Home, cover grande nei dettagli media.
- Ricerca: anche album/playlist/artisti (shelf Items) ora visibili a card e cliccabili.
## 2026-12-29 — Tab Libreria con sottolineatura accent; "New playlist" a destra sotto il titolo

- Le tab della Libreria ora usano `SelectorBar`: linea blu orizzontale sotto la voce selezionata (niente più barra verticale del ListView), scroll orizzontale automatico con molte tab (locali + Offline + Spotify).
- Header Libreria come da riferimento indicato dall'utente: titolo, poi pulsante "New playlist" allineato a destra sulla riga sotto; nessun controllo "Ordina per".
## 2026-12-29 — Libreria: pulsante a sinistra, card playlist stile reference, spazio ridotto

- "New playlist" allineato a sinistra sotto il titolo; rimosso lo spazio vuoto tra pulsante e tab (errori/progresso compressi quando inattivi).
- Card playlist/album stile reference: cover con play circolare (riproduce direttamente) e apri (dettagli) in basso, titolo + conteggio brani, nessuna checkbox. Playlist locali ora mostrano "N songs".
- Fix: aprire una playlist Spotify dai dettagli ora carica davvero le tracce (delega al provider; prima il DB locale vuoto o il fallback Offline lo impedivano). Estensione rinominata "Spotify" (tab più corte).
## 2026-12-29 — Barra musicale ridisegnata stile reference; pulsante centrale = logo celeste

- Mini-player in stile barra reference: riga seek in alto (slider + tempi ai lati, seek al rilascio), copertina+titolo/artista a sinistra, trasporti centrati (shuffle attiva/disattiva sincronizzato, precedente, play/pausa, successivo, ripeti), volume funzionante + fullscreen + apri-player a destra.
- Pulsante centrale play/pausa: sfondo = logo celeste dell'app fornito dall'utente (`Assets/app-logo.jpg`, caricato da code-behind; gradiente azzurro come fallback), simbolo play/pausa centrato come prima. Niente più cerchio arancione.
## 2026-12-29 — Barra musicale: allineamento al reference (tempi sopra, centratura vera, ghost buttons, logo caricato)

- Tempi trascorso/totale sopra gli angoli del seek (formato `hh:mm:ss`), slider a filo bordo; reset della posizione a inizio traccia.
- Trasporti centrati davvero (colonne simmetriche), bottoni ghost trasparenti come nel reference; shuffle solo azzurro quando attivo; volume ridotto a 64px; copertina 56px e titolo più grande.
- Logo centrale: `app-logo.jpg` ora copiato nell'output (`CopyToOutputDirectory`) e caricato con URI file esplicita (trace in `startup-trace.log` in caso contrario).
## 2026-12-29 — Tab Libreria: solo lineetta blu sotto la voce attiva (niente fondo)

- Le tab della Libreria sono ora pulsanti ghost trasparenti generati da codice: etichetta + indicatore blu 24×3 centrato visibile solo sulla tab attiva (stile "Menu Item2" del crop utente), nessun background di selezione. Scroll orizzontale con molte tab.
## 2026-12-29 — Tab Libreria: NavigationView ufficiale PaneDisplayMode=Top

- Sostituite le tab custom (ghost buttons) con il campione ufficiale WinUI 3 fornito dall'utente: `NavigationView` con `PaneDisplayMode="Top"`, item generati da codice dalle tab del ViewModel, selezione sincronizzata a due vie. L'indicatore della voce attiva è la lineetta accent orizzontale nativa del controllo.
## 2026-12-29 — Rimozione completa estensioni/impostazioni/provider (K18)

- Cancellati da app e codice: pagine Estensioni e Impostazioni, provider Spotify/Deezer/iTunes/Radio/YouTube Music/Combine, servizio auth Spotify, ExtensionManager, tab Libreria (pagina ridotta a placeholder).
- Resta il solo player locale (Offline): Home/Ricerca su file locali, riproduzione invariata.
- Barre di scorrimento allineate completamente a destra della finestra.
## 2026-12-29 — Ripristinati pulsanti Estensioni/Impostazioni (pagine vuote) (K19)

- Corretto K18: tornano le voci di navigazione Estensioni e Impostazioni in basso; le pagine esistono ma sono vuote all'interno (contenuti rimossi dal codice, da rifare da zero). Provider/connessioni restano rimossi.
## 2026-12-29 — Search interna e provider nella Home rimossi (K20)

- Pagina Search svuotata nel codice (placeholder con titolo; pulsante nel menu invariato), `SearchViewModel` e API di ricerca (feed/quick search) rimossi da Core e interfaccia.
- Home: nessuna verifica/merge di provider — `HomeViewModel` legge il feed locale Offline, scaffali vuoti nascosti, nessun messaggio su provider/internet.
## 2026-12-29 — Titolo Home fisso (niente saluto orario) (K21)

- Rimosso il controllo sull'ora del giorno dalla Home: `Greeting` sostituito da `Title => "Home"`, binding XAML aggiornato.
## 2026-12-29 — Barra musicale identica al riferimento, cerchio centrale blu (K22)

- Slider di ricerca arancione bordo-a-bordo con tempi sopra; layout cover/titolo, trasporti centrati e icone destre come nello screenshot.
- Pulsante centrale: anello gradiente blu su interno scuro con play/pausa bianco (niente più logo come sfondo); slider volume rimosso, resta l'icona speaker.

## 2026-12-29 — Supporto .eapk nel setup: associazione file e ricezione (K23)

- Il setup registra l'associazione `.eapk` → Echo (task di default nel wizard, rimovibile in disinstallazione).
- Doppio click su un `.eapk`: Echo lo copia in `%LOCALAPPDATA%\Echo\extensions`, ne mostra le info e avvisa che il codice Android non è eseguibile su Windows (servono versioni native C#).
