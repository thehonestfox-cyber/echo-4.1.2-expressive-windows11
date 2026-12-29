# PROJECT_CHANGELOG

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
