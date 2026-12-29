# NIGHTLY_ANALYSIS — echo-nightly-4.1.2.854_6267687-854-.zip

## Identificazione (FASE 2)

Lo ZIP **non è un APK né un pacchetto di aggiornamento**: è l'**albero sorgente
completo** del progetto (snapshot GitHub `brahmkshatriya/echo`, revision
`626768779a7a13b22ce3067e320c906f7d52737f`, 835 entry).

| Contenuto | Dettaglio |
|---|---|
| Moduli Gradle | `:app` (Android, namespace `dev.brahmkshatriya.echo`), `:common` (KMP android+jvm, pubblicato Maven) |
| Codice | 311 `.kt` (app 231, common 80) + 1 `.jar` (gradle wrapper) |
| Risorse | 322 `.xml` (104 layout, values/traduzioni, menu, widget), 20 `.webp`, 3 `.png` |
| Build/CI | `build.gradle.kts`, `settings.gradle.kts`, `libs.versions.toml`, 12 `.yml` GitHub workflows (nightly/stable/debug/pr/maven/deploy-docs) |
| Docs/licenza | `README.md`, `LICENSE.md` (UPL/GPLv3), `AI_POLICY.md`, `.github/FUNDING/ISSUE_TEMPLATE` |

Nessun APK/DEX/AAB dentro lo ZIP; nessuna libreria `.so`; nessun modulo
aggiuntivo precompilato. Il `versionName` è calcolato da git
(`3.0.$gitCount`) nel sorgente — il nome file `4.1.2.854` viene dalla pipeline
nightly esterna che produce anche l'APK.

## Struttura sorgente

```
app/src/main/java/dev/brahmkshatriya/echo/
  MainActivity.kt MainApplication.kt di/ download/ extensions/
  playback/ ui/ utils/ widget/
common/src/commonMain/kotlin/dev/brahmkshatriya/echo/common/
  Extension.kt clients/(27) models/(25) helpers/(7) providers/(10) settings/(10)
app/src/main/res/ layout/(104) values/ menu/ xml/(widget,provider_paths)
```

## Build types (app/build.gradle.kts)

`release` (minify+shrink), `nightly` (suffix `.nightly`, app_name "Echo Nightly"),
`stable`. Firebase solo se `google-services.json` esiste.
