# ECHO_TEST_REPORT — FASE 7

## Ambiente

Sandbox Linux (Debian 12, Python 3.11): **nessun .NET SDK, nessun JDK**.
WinUI 3 compila solo su Windows. Di conseguenza build Debug/Release, esecuzione
dei test xUnit e generazione MSIX **non sono state eseguite** e non vengono
dichiarate. Questo è il limite principale del consegnato (issue K2).

## Verifiche effettivamente eseguite in questa sessione

| Verifica | Strumento | Risultato |
|---|---|---|
| Integrità materiali | SHA-256 (coreutils) | APK `38b06529…`, ZIP `ceb00343…` — vedi MATERIALS_MANIFEST |
| Inventario APK | Python zipfile (1.876 entry) | DEX ×2, 4 `.so`, assets, META-INF versioni |
| Manifest/componenti/classi APK | Androguard 4.1.4 | package/name/version/permessi/componenti/12.098 classi (316 app leggibili) |
| Analisi sorgente nightly | Python (311 `.kt`, 322 `.xml`, 104 layout, 363 string-keys) | struttura completa in docs FASE 2–4 |
| Sintassi C# (36 file src+test) | tree-sitter-c-sharp (pip) | **0 errori di sintassi** in tutti i file |
| Coerenza XAML↔code-behind | script Python | tutti gli handler (Click/ItemClick/…) esistono; comandi VM generati verificati per nome |
| Coerenza conteggi | script vs matrice | 46 funzioni: IMP 39 / PARZ 5 / NON RIP. 2 |

## Esecuzione CI reale (2026-12-29, GitHub Actions windows-2022)

- Run: https://github.com/thehonestfox-cyber/echo-4.1.2-expressive-windows11/actions/runs/52571553126 — **15/15 test xUnit PASS** (`dotnet test`, TRX in artefatto
  `Echo-Build-Logs`), build Echo.Core + Echo.Windows Release x64 OK,
  publish self-contained OK, `Echo-Setup.exe` generato da Inno Setup.
- Artefatti: `Echo-Windows-x64` (81,5 MB), `Echo-Setup-x64` (53,9 MB).
- Resta NON verificato: comportamento runtime/GUI (nessuna interazione UI in CI).

## Test scritti ma NON eseguiti (richiedono Windows/.NET 8)

`tests/Echo.Core.Tests/CoreTests.cs` (11 test):
- `LyricsParserTests`: parse LRC sincronizzato, indice riga attiva.
- `PlaybackQueueTests`: next/previous, repeat-one/all, shuffle visita tutte le
  tracce, rimozione elemento corrente.
- `SettingsTests`: round-trip su disco con le chiavi Android, export/import JSON.
- `OfflineFileNameTests`: parsing "Artista - Titolo".

Comando su Windows 11:
```powershell
dotnet test tests\Echo.Core.Tests\Echo.Core.Tests.csproj
dotnet build Echo.Windows.sln -c Release -p:Platform=x64
```

## Sessione Fase A–G (2026-12-29, secondo turno)

- Tentativo .NET SDK in sandbox: release `v8.0.404` via `github.com`
  (asset linux-x64 assenti → 404) e via `builds.dotnet.microsoft.com`
  (HTTP 000, host non in allowlist egress); `api.nuget.org` nessuna risposta.
  **Conclusione: build/test .NET impossibili in questo ambiente** (issue K8).
- Audit Fase A rieseguito: sintassi C# (tree-sitter) su tutti i file `src/` +
  `tests/` — 0 errori; handler XAML ↔ code-behind — tutti presenti;
  comandi RelayCommand (37 metodi) — nessun binding mancante;
  `App.Get<T>` ↔ registrazioni DI — coerenti.
- Bug corretti dall'audit: reload Offline (doppio early-return),
  switch tipizzato in MediaDetailsViewModel, cast `WithExtension`,
  `using Microsoft.UI.Xaml.Input` mancante in PlayerPage, autosave
  SettingsService (prima salvava solo `theme`).
- Test xUnit ora 15 (aggiunti: parser iTunes, risoluzione streamable,
  round-trip QueueStateStore, autosave SettingsService) — **scritti, non eseguiti**.

## Test comparativi Android/Windows (7.2)

Non eseguibili: nessun emulatore Android né Windows in sandbox. La parità è
assegnata per costruzione analitica (stessi modelli, stesse chiavi settings,
stessa pipeline download, stessi flussi feed) — mai come "verificata".
Vedi `ECHO_PARITY_REPORT.md` per gli stati onesti.
