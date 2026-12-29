# ECHO FOR WINDOWS 11

Riscrittura nativa Windows 11 (C# · .NET 8 · WinUI 3 · Windows App SDK) di
**Echo 4.1.2 Expressive** (`dev.brahmkshatriya.echo.expressive`), player musicale
Android *extension-based* di `dev.brahmkshatriya.echo` (brahmkshatriya).

> Echo ospita zero contenuti: riproduce/streamma audio fornito dalle estensioni
> installate dall'utente e dai file locali dell'utente. Vedi `LICENSE.md` del
> codice originale (Unabandon Public License = GPLv3 + obbligo di sorgente pubblico).

## Stato del progetto

Pipeline obbligatoria in 7 fasi — le Fasi 1–4 (analisi) sono basate sui file reali
(APK + ZIP nightly scaricati da Google Drive, hash in `docs/MATERIALS_MANIFEST.md`).
Le Fasi 5–7 sono implementate nel codice in `src/`; build/test vanno eseguiti su
Windows 11 (WinUI 3 non è compilabile su Linux — vedi `docs/ECHO_KNOWN_ISSUES.md`).

Avanzamento e conteggi verificati: `PROJECT_STATUS.md`.

## Struttura

| Percorso | Contenuto |
|---|---|
| `docs/` | Analisi APK/nightly, architettura, matrice di parità, test report |
| `src/Echo.Core/` | Logica portable .NET 8: modelli `common`, estensioni builtin (Offline/Unified), coda, download, lyrics, impostazioni, SQLite |
| `src/Echo.Windows/` | App WinUI 3: NavigationView Fluent, player SMTC, pagine Home/Search/Library/Media/Downloads/Extensions/Settings |
| `tests/Echo.Core.Tests/` | Test unitari xUnit su Echo.Core |
| `original-materials/` | Cartella materiali originali (binari **non** versionati, vedi `.gitignore`) |
| `analysis/` | Output grezzo di analisi (classi APK, manifest decodificato) |

## Build (Windows 11)

Prerequisiti: Windows 11 SDK 10.0.19041+, .NET 8 SDK, Visual Studio 2022 con
workload *Desktop development with C++* / WinUI, Windows App SDK workload.

```powershell
dotnet restore Echo.Windows.sln
dotnet test tests\Echo.Core.Tests\Echo.Core.Tests.csproj
dotnet build Echo.Windows.sln -c Release -p:Platform=x64
# MSIX (packaged): aprire la soluzione in Visual Studio →
# Publish → Create App Packages, oppure:
dotnet publish src\Echo.Windows\Echo.Windows.csproj -c Release -p:Platform=x64 `
  -p:PublishReadyToRun=true -p:WindowsPackageType=MSIX
```

Script di distribuzione pronti in `packaging/` (`build-release.ps1` →
`publish\Echo.Windows.exe` self-contained, `Echo.iss` → `installer\Echo-Setup.exe`,
MSIX opzionale). Vedi `packaging/README.md`. WinUI 3 non è un singolo EXE
affidabile: si distribuisce la cartella `publish\` completa.

Il manifest di packaging (`src/Echo.Windows/Package.appxmanifest`) dichiara
**Echo.Windows 1.0.0.0**, `runFullTrust`, capability `internetClient` e
`musicLibrary` (accesso alla libreria musicale/opt-in cartelle).

## Limitazione strutturale nota

Le estensioni Android sono file APK/DEX caricati con `DexClassLoader`:
**non sono eseguibili su Windows**. Echo for Windows implementa lo stesso
contratto (`IMusicExtensionClient` … in `Echo.Core`), le due estensioni builtin
riscritte in nativo (Offline = file locali, Unified = libreria SQLite) e un
loader per manifest `.echoext.json`. Estensioni musicali di terze parti
(YouTube Music, Spotify, …) richiedono una riscrittura del client in C# —
nessun endpoint viene inventato e nessuna risposta viene simulata:
senza estensioni installate Home/Search mostrano lo stato vuoto reale.
