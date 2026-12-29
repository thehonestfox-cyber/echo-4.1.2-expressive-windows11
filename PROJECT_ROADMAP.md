# PROJECT_ROADMAP

| Fase | Stato | Evidenza |
|---|---|---|
| 1. Reverse engineering APK | ✅ Completata (Androguard; JADX n/a in sandbox, vedi issue #K1) | `docs/APK_REVERSE_ENGINEERING.md`, `analysis/apk_info.json` |
| 2. Analisi ZIP nightly | ✅ Completata — è sorgente, non APK | `docs/NIGHTLY_ANALYSIS.md` |
| 3. Architettura originale | ✅ Completata | `docs/ANDROID_MODULE_MAP.md`, `..._DIAGRAMS.md` |
| 4. Mappa funzionalità | ✅ Completata (46 funzioni, P0–P3) | `docs/ECHO_FEATURE_MATRIX.md` |
| 5. Progettazione WinUI 3 | ✅ Completata | `PROJECT_ARCHITECTURE.md`, `src/` |
| 6. Porting funzionale | 🟡 Codice scritto, da verificare su Windows | `src/Echo.Core`, `src/Echo.Windows` |
| 7. Test comparativi + MSIX | ⬜ Bloccata: richiede Windows 11 + .NET 8 SDK | `docs/ECHO_TEST_REPORT.md` |

## Prossimi passi (in ordine)

1. Su Windows 11: `dotnet restore` → correggere eventuali errori di build → `dotnet test`.
2. Eseguire smoke test UI (Home vuota senza estensioni è il comportamento corretto).
3. Aggiungere cartella audio di test → verificare OfflineExtension + riproduzione.
4. Generare MSIX firmato per test (`Echo.Windows_1.0.0.0_x64.msix`) e aggiornare
   `docs/ECHO_FINAL_STATUS.md` con hash del pacchetto.
5. Riscrivere in C# un'estensione musicale reale (client HTTP) come prova di parità
   end-to-end — non dichiarata in questo consegnato.
