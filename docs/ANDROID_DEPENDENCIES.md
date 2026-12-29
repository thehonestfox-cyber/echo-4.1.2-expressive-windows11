# ANDROID_DEPENDENCIES

Da `gradle/libs.versions.toml` nightly + `META-INF/*.version` APK.

## App (`:app`)

| Libreria | Versione (nightly) | Ruolo | Equivalente Windows |
|---|---|---|---|
| AndroidX core/activity/fragment | 1.17.0 / 1.10.1 / 1.8.9 | base UI | WinUI 3 / Windows App SDK |
| Material Components | 1.14.0-alpha04 | Material3 Expressive | Fluent (WinUI) |
| Media3 (exoplayer, session, ui, dash, hls) | 1.8.0 | playback, MediaLibraryService | Windows.Media.Playback.MediaPlayer + SMTC |
| Room (+KSP compiler) | 2.7.2 | DB extension/download/unified | Microsoft.Data.Sqlite |
| Koin (android, startup, workmanager) | 4.1.0 | DI | Microsoft.Extensions.DependencyInjection |
| Coil 3 (+gif/svg/network-okhttp) | 3.3.0 | immagini | BitmapImage WinUI / cache file |
| Paging 3 | 3.3.6 | feed paginati | `PagedData<T>` C# + ItemsRepeater incremental |
| OkHttp / Okio | 5.1.0 | HTTP (anche nelle estensioni) | HttpClient |
| kotlinx-serialization-json | 1.9.0 | modelli/repo/settings | System.Text.Json |
| kotlinx-coroutines | 1.10.2 | async/Flow | async/await, IObservable/Channel |
| kotlin-reflect | 2.2.10 | loader estensioni | reflection .NET (solo manifest Windows) |
| FileKache | 2.1.1 | cache response estensioni | cache su disco propria |
| Pikolo, FadingEdgeLayout, FastScroll, KenBurnsView, NestedScrollWebView, Request-Inspector-WebView | varie (JitPack) | UI polish/login | effetti WinUI / WebView2 |
| Firebase Analytics/Crashlytics | 23.0.0/20.0.1 | solo se `google-services.json` presente | nessuno (assente di default) |
| Google Cast (transitiva Media3/gms) | — | cast nell'APK | nessuno (documentato) |

## `:common` (libreria pubblicata su Maven Central)

`dev.brahmkshatriya.echo:common:1.0.0` — Kotlin Multiplatform (android+jvm),
dipende da kotlinx-serialization, coroutines, OkHttp, protobuf-java 4.32.0.
È il contratto che le estensioni compilano contro; in Windows è `Echo.Core`.

## Build

Nightly: AGP 8.12.2, Kotlin 2.2.10, KSP 2.2.10-2.0.2, compileSdk/targetSdk 36,
minSdk 24, Java 17, `isMinifyEnabled+isShrinkResources` in release.
APK Expressive: AGP **9.3.1** (divergenza: build più recente/fork Expressive),
stessa revision VCS. Firmatario APK diverso dal sorgente upstream.
