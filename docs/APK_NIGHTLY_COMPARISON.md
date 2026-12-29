# APK_NIGHTLY_COMPARISON

| Aspetto | APK Expressive | Nightly (sorgente) | Conseguenza |
|---|---|---|---|
| Forma | Binario (classes.dex ×2, resources.arsc) | Sorgente Kotlin/XML leggibile | Analisi codice possibile solo dallo ZIP |
| Package | `…echo.expressive` | `dev.brahmkshatriya.echo` (+ suffix `.nightly`) | Expressive è flavor/build separata |
| versionName | `v4.1.2.854_6267687(854)` | `v3.0.$gitCount_$hash` (dinamico) | La pipeline nightly rinomina in 4.1.2.854 |
| AGP | 9.3.1 | 8.12.2 (`libs.versions.toml`) | APK Expressive compilato con toolchain più recente |
| Revision | `626768779a…` in `version-control-info.textproto` | filename `…_6267687-854-` | **Stesso commit** ⇒ codice coincidente |
| Tema | Material3 Expressive (nomi risorse offuscati) | `themes.xml` Material3Expressive già nel sorgente | "Expressive" = tema, non fork funzionale |
| UI | View/Fragment (nessuna classe app Compose nei DEX) | Fragment/RecyclerView (104 layout) | Confermata architettura View-based |
| Risorse | nomi offuscati da shrink | nomi leggibili (`fragment_player.xml`, …) | Inventario schermate dallo ZIP |
| Firmatario | TW021/TheWinner02 (self-signed) | n/a | APK non è build Play ufficiale |
| Librerie native | `libandroidx.graphics.path.so` ×4 ABI | nessuna (transitiva AndroidX) | irrilevante su Windows |
| Estensioni builtin | presenti (offline/unified nei nomi classi) | sorgente in `extensions/builtin/` | portate in nativo C# in Echo.Core |

**Conclusione:** nessuna funzionalità presente nell'APK è assente nel sorgente
a parità di revision; le differenze sono packaging (suffix, AGP, shrink, firma).
La matrice funzionalità è quindi derivata dallo ZIP e verificata sui componenti
e sulle classi dell'APK.
