# APK_REVERSE_ENGINEERING — Echo_4.1.2_Expressive.apk

## Identità (verificata con Androguard)

| Campo | Valore |
|---|---|
| Package | `dev.brahmkshatriya.echo.expressive` |
| App name | Echo Expressive |
| versionName / versionCode | `v4.1.2.854_6267687(854)` / `854` |
| MainActivity | `dev.brahmkshatriya.echo.MainActivity` |
| minSdk / targetSdk | 24 / 36 |
| AGP (app-metadata.properties) | 9.3.1 |
| Revision VCS | `626768779a7a13b22ce3067e320c906f7d52737f` |
| Firmatario | CN=TheWinner02, O/TW021, IT (2026-06-20 → 2053-11-05) — certificato self-signed tipo debug/team, **non** chiave Play originale |
| DEX | `classes.dex` 9.582.656 B + `classes2.dex` 5.122.980 B |
| Classi totali (Androguard) | 12.098; nomi app leggibili `dev.brahmkshatriya.echo.*`: 316 (R8 shrink/obfuscation nelle release) |
| Librerie native | solo `libandroidx.graphics.path.so` (arm64-v8a, armeabi-v7a, x86, x86_64) |
| Assets | `assets/PublicSuffixDatabase.list` (OkHttp), `assets/dexopt/baseline.prof(m)` |

## Struttura ZIP (1.876 entry)

- `META-INF/*.version` — ~110 file versione librerie AndroidX/Compose/Material3,
  WorkManager, Room, Paging, Media3, Coil, OkHttp, coroutines, serialization,
  Firebase (analytics/crashlytics condizionali nel sorgente).
- `res/*` — risorse compilate con nomi offuscati (AAPT2 shrink): ~1.400 file
  `.xml/.png/.webp/.9.png`; `resources.arsc` 2.627.540 B.
- `kotlin/*`, `google/protobuf/*.proto` — builtins Kotlin + descrittori Proto.
- Nessun `assets/` applicativo oltre a quanto sopra; nessun file `.json` di
  configurazione remota, nessun endpoint hardcoded trovato nelle entry
  (gli endpoint vivono nelle estensioni, non nel client — vedi ANDROID_API_ANALYSIS).

## Codice — recuperato vs inferito

**Recuperato dall'APK (DEX):** inventario classi/metodi via Androguard
(`analysis/apk_app_classes.txt`), componenti del manifest, permessi,
dipendenze da `META-INF/*.version`.

**Recuperato dal sorgente nightly (stessa revision):** testo integrale di
231 file Kotlin app + 80 `common`, layout XML (104), stringhe (363 chiavi EN),
temi Material3 Expressive. È la base per ANDROID_CODE_ANALYSIS.

**Inferito (marcato come tale):** comportamento runtime non osservabile senza
emulatore (FASE 1.4 non eseguibile in sandbox); flussi di login specifici per
estensione dipendono dalle estensioni installate, assenti dai materiali.

## Differenze che contano per il porting

1. Tema: `Theme.Material3Expressive.DynamicColors.DayNight` (nightly
   `themes.xml`) → Windows: Mica + accent / light-dark-system.
2. Player: Media3 ExoPlayer + MediaLibraryService (`PlayerService`) →
   Windows MediaPlayer + SMTC.
3. Estensioni: DEX caricati a runtime (`DexLoader`, feature
   `dev.brahmkshatriya.echo.*`) → non portabili; contratto riscritto in C#.
