# Packaging — Echo for Windows 11

Su Windows 11 (questa sandbox Linux non può produrre binari Windows):

```powershell
powershell -ExecutionPolicy Bypass -File packaging\build-release.ps1
```

Risultati attesi:
- `publish\Echo.Windows.exe` + cartella completa (publish self-contained x64).
  WinUI 3 non viene pubblicato come singolo EXE affidabile: la cartella intera
  è la distribuzione; l'installer la installa correttamente.
- `installer\Echo-Setup.exe` se Inno Setup 6 è installato (script `Echo.iss`),
  altrimenti distribuire `publish\` come ZIP.
- MSIX: Publish → Create App Packages in Visual Studio (usa
  `src\Echo.Windows\Package.appxmanifest`, identità `Echo.Windows` 1.0.0.0),
  oppure `dotnet publish ... -p:WindowsPackageType=MSIX`.

Dipendenze runtime: WebView2 Runtime (per la pagina Login) — incluso/verificato
dall'installer self-contained di Windows App SDK dove applicabile; su sistemi
senza WebView2, la pagina Login mostra errore ma il resto dell'app funziona.

Nessun binario viene generato in questa sandbox: gli script sono pronti e
documentati, non eseguiti su Windows.
