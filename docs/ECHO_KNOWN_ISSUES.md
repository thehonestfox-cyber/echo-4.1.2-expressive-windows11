# ECHO_KNOWN_ISSUES

## K2 — Build/test/MSIX non verificati (principale)
Sandbox Linux senza .NET SDK e senza Windows: la soluzione WinUI 3 non è stata
compilata. Sono stati verificati: sintassi C# (tree-sitter), handler XAML,
nomi comandi generati, conteggi matrice. Restano rischi di errori semantici
(prima build su Windows da correggere, comando in `ECHO_TEST_REPORT.md`).
**Nessun pacchetto `.msix` è stato generato in questa sessione.**

## F12 — Qualità per-traccia (PARZ)
Su Android la qualità sceglie fra più `Streamable.Source` (es. HLS multi-bitrate).
Il player Windows usa la prima sorgente risolta; la ComboBox impostazioni
(`stream_quality`/`unmetered_*`) è persistita ma MediaPlayer non espone
stream switching uniforme per tutti i formati.

## Distribuzione (FASE E)
Script pronti in `packaging/` (`build-release.ps1`, `Echo.iss`, publish
self-contained x64 + MSIX opzionale). In questa sandbox Linux nessun EXE/MSIX/
installer è stato generato: l'egress blocca `builds.dotnet.microsoft.com` e
`api.nuget.org` (issue K8), e WinUI 3 richiede Windows. WinUI 3 non è un
singolo EXE affidabile: la distribuzione è la cartella `publish\` completa.

## F15 — Installazione estensioni (PARZ, strutturale)
Le estensioni Android sono APK con codice DEX caricato via `DexClassLoader`:
ineseguibili su Windows. Il loader Windows accetta solo manifest
`.echoext.json` (metadati) e non esegue mai codice scaricato. Un'estensione
musicale reale richiede una riscrittura del suo client HTTP in C# contro
`IMusicExtensionClient`. Esempio funzionante incluso: `ItunesPreviewExtension`
(builtin Windows-only) usa la Search API pubblica iTunes
(`https://itunes.apple.com/search`, nessuna chiave) e riproduce le preview
da 30s; la ricerca unificata mostra una tab per estensione. Offline/Unified
builtin funzionano sui file locali senza rete.

## F16 — Login (PARZ)
LoginPage usa WebView2 per navigazione libera dell'utente (nessun bypass,
nessuna raccolta credenziali). I flussi Form/CustomInput e la persistenza
cookie per-estensione richiedono un'estensione reale per essere verificati.

## F32 — Audio FX (PARZ)
Velocità di riproduzione: supportata (`MediaPlayer.PlaybackRate`).
Pitch/bass-boost/equalizer: Windows non espone un EQ di sistema per
MediaPlayer; i valori sono persistiti (`playback_speed`, `change_pitch`,
`bass_boost`) ma non applicati. Skip-silence Android (rimozione silenzi
Media3) non ha equivalente diretto in MediaPlayer.

## F35 — Deep link (PARZ)
`echo://` dichiarato in `Package.appxmanifest` (protocol activation) per MSIX;
nell'esecuzione unpackaged il protocollo non viene registrato.

## F45/F46 — Widget, Android Auto, Cast (NON RIP.)
Nessun equivalente WinUI 3: sostituiti da SMTC (controllo media di sistema) e
mini-player. Google Cast non è supportato da MediaPlayer.

## K1/K3/K4/K5/K7
Vedi `../PROJECT_ISSUES.md` (strumenti RE, DEX non portabili, WebView,
licenza UPL/GPLv3 con obbligo di sorgente pubblico).
