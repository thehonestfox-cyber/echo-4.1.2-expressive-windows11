# ANDROID_ARCHITECTURE

Sintesi: Echo è un player musicale *extension-based* a due moduli Gradle.

- `:common` — libreria contratto (modelli serializzabili, 27 interfacce client,
  `PagedData`, provider/settings framework), pubblicata su Maven Central.
- `:app` — shell Android: bootstrap Koin, loader di estensioni DEX
  (`DexClassLoader`) con DB Room, due estensioni builtin (Offline su
  MediaStore, Unified aggregatore su Room), `PlayerService` Media3 con
  sorgenti streamable/radio/tracking, downloader a pipeline di task,
  UI Fragment/ViewModel a shelf (104 layout), widget ×3, impostazioni in
  SharedPreferences con ~35 chiavi.

Diagrammi completi: `ANDROID_ARCHITECTURE_DIAGRAMS.md`.
Moduli/classi/flussi: `ANDROID_MODULE_MAP.md`, `ANDROID_CLASS_MAP.md`,
`ANDROID_DATA_FLOW.md`, `ANDROID_SERVICE_MAP.md`.
Equivalente Windows: `../PROJECT_ARCHITECTURE.md`.
