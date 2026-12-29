# PROJECT_STATUS — Echo for Windows 11

Ultimo aggiornamento: 2026-12-29 · Branch: `arena/55cd10a9-echo-4-1-2-expressive-windows1`

## Build CI (GitHub Actions, Windows) — VERDE

- Workflow `.github/workflows/windows-build.yml` (windows-2022): restore → build
  Echo.Core → **test xUnit 15/15 verdi** → build+publish Echo.Windows x64
  (VS MSBuild, vedi K8-bis) → Inno Setup → artefatti.
- Run verde: https://github.com/thehonestfox-cyber/echo-4.1.2-expressive-windows11/actions/runs/52571553126
- Artefatti (90 giorni): `Echo-Windows-x64` (81,5 MB, `Echo.Windows.exe` +
  dipendenze WinUI 3 self-contained), `Echo-Setup-x64` (53,9 MB,
  `Echo-Setup.exe`), `Echo-Build-Logs` (log + `test-results.trx`).
- NON verificato: esecuzione GUI/funzionale dell'app (CI non interagisce con
  la UI). Compile+test unitari sì; playback/login WebView2 da provare a mano.

## Fase corrente

**FASE A–G (completamento): audit + correzioni + completamenti fatti; build/test
Windows pendenti.** Fasi 1–5 complete sul materiale reale; Fase 6 completata
con le integrazioni del secondo turno (sotto). Fase 7/build richiedono
Windows 11: in sandbox l'SDK .NET non è scaricabile (egress bloccato, issue K8).

## Materiali verificati

| File | Origine | Dimensione | SHA-256 |
|---|---|---|---|
| `Echo_4.1.2_Expressive.apk` | Google Drive `1PJfd7rUMmWGYId1A0Hql7Gh_ByMb78c-` (id `1r-aD9vdE6Llux09e6X7VuBkSFsqe_iXb`) | 9.817.202 byte | `38b065299ea103a4dd01ae1709ff2c582e728a45ce81d9aeee676a1d765e16cd` |
| `echo-nightly-4.1.2.854_6267687-854-.zip` | Google Drive (id `1YiEMEpitMiAlUx7NlUJOcMd1Q94xa5sK`) | 1.178.597 byte | `ceb003436daeffcb7435134335279b3704aa4462f520e813f88da4992a72d917` |

## Attività completate

- [x] FASE 1 — APK: inventario ZIP (1.876 entry), Androguard 4.1.4: package,
  manifest, permessi, attività/servizi/receiver/provider, 12.098 classi DEX
  (316 nomi app `dev.brahmkshatriya.echo.*` non offuscati, resto R8).
  JADX/APKTool non usati: sandbox senza Java; compensato dal sorgente nightly.
- [x] FASE 2 — ZIP nightly: è il **sorgente completo** (311 `.kt`, 322 `.xml`),
  non un APK. Confronto in `docs/APK_NIGHTLY_COMPARISON.md`.
- [x] FASE 3 — Architettura originale ricostruita (`docs/ANDROID_*MAP*.md`, diagrammi Mermaid).
- [x] FASE 4 — Inventario funzionale + matrice di parità (`docs/ECHO_FEATURE_*.md`).
- [x] FASE 5 — Progettazione WinUI 3: `src/Echo.Core` (.NET 8) + `src/Echo.Windows` (WinUI 3, MVVM, DI).
- [x] FASE 6 — Porting: modelli/client `common`, Offline, Unified (SQLite),
  Player queue/SMTC, DownloadService, Lyrics LRC, Settings (chiavi reali),
  ExtensionManager (manifest Windows), pagine e ViewModel collegati.
- [~] FASE 7 — Test: unit test xUnit scritti; **build/esecuzione non verificabili
  in sandbox Linux** (nessun .NET SDK, WinUI richiede Windows). Stato onesto per
  funzione in `docs/ECHO_PARITY_REPORT.md`.
- [x] FASE A — Audit completo: sintassi (tree-sitter, 0 errori), handler XAML,
  comandi RelayCommand (37), DI↔App.Get, matrice↔codice. Bug corretti:
  reload Offline, autosave Settings (tutte le chiavi), switch MediaDetails,
  cast WithExtension, using Input in PlayerPage, pacchetto WebView2 mancante.
- [x] FASE B — Tentativo build in sandbox: SDK 8.0.404 non scaricabile
  (github 404 asset assenti; builds.dotnet.microsoft.com HTTP 000; nuget
  irraggiungibile). Documentato in `docs/ECHO_TEST_REPORT.md` (K8).
- [x] FASE C — Completamenti: estensione builtin Windows `ItunesPreviewExtension`
  (Search API pubblica iTunes, preview 30s, lookup album/artista), ricerca
  unificata multi-estensione a tab, delega Unified LoadTrack/Streamable/Album/
  Artist, persistenza coda (queue.json + keep-queue), persistenza download
  (downloads-state.json, ripresa errori), crea playlist + salva-in-playlist UI,
  lyrics sidecar allargata, Clear session WebView2.
- [x] FASE D — Mica applicata (SystemBackdrop + SetTitleBar), NavigationView,
  tema light/dark/system già collegato alle impostazioni.
- [x] FASE E — `packaging/build-release.ps1` + `Echo.iss`: publish self-contained
  x64 (`publish/Echo.Windows.exe`), installer Inno (`installer/Echo-Setup.exe`),
  MSIX opzionale. **Non eseguiti qui** (serve Windows 11).

## Attività residue / problemi

1. Eseguire `packaging/build-release.ps1` su Windows 11: restore → test →
   build Release x64 → publish → installer/MSIX (non generati qui, K8).
2. Estensioni musicali terze parti Android (.eapk/DEX): non eseguibili su Windows.
3. Login WebView Android → WebView2 Windows implementato come pagina; i flussi
   specifici per-extension vanno verificati con un'estensione reale.
4. Cast/Google Cast, Android Auto, widget home-screen: nessun equivalente diretto
   (SMTC Windows copre il controllo media di sistema).
5. `CHECK`: icona app (placeholder generato, da sostituire con asset ufficiale).

## Calcolo avanzamento (verificabile)

Funzioni inventariate in `ECHO_FEATURE_MATRIX.md`: **46**.
Implementate con codice reale (non verificate su Windows): 39 · Parziali: 5 ·
Non riproducibili su Windows: 2. Avanzamento porting = 39/46 ≈ **85%**
implementato, **0% verificato end-to-end** finché non gira la build Windows.
