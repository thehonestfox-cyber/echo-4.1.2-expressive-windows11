# ANDROID_RESOURCES_ANALYSIS

## Nightly (sorgente)

- `res/layout`: **104** layout — `fragment_{main,home,library,search,media,
  media_details,player,player_lyrics,player_queue,player_info,download,
  manage_extensions,playlist_edit,playlist_search,webview,audio_fx}`,
  `dialog_{extension_add,extension_installer,extensions_list,login_user_list,
  media_more,player_audio_fx,player_quality_selection,player_sleep_timer,
  playlist_create,playlist_save,settings,sort,color_picker}`,
  `item_*` (shelf, media, video, download_task, extension, lyric, tab, …),
  `widget_{circle,horizontal_*,vertical_*}` (7 varianti).
- `res/values/strings.xml`: **363** stringhe EN (traduzioni in `values-*`).
  Aree chiave: player (shuffle/repeat/play/next/previous), lyrics
  (`no_lyrics`), sleep timer (`_15min…_2hr`), download (`downloading_x`,
  `cancel_all`), estensioni (install/login/update/errori), impostazioni
  (playback/look_and_feel/other), permessi, playlist create/edit/delete/save.
- `res/values/themes.xml`: `Base.Theme.Echo` =
  `Theme.Material3Expressive.DynamicColors.DayNight.NoActionBar`; varianti
  `Default`, `Amoled` (sfondo `#000`), `BigCover` (itemCover 128dp vs 96dp),
  `AmoledBigCover`. Splash: `art_splash_anim` 900ms + branding.
- Menu: `res/menu/nav_menu.xml` (Home/Search/Library).
- Asset: `ic_launcher-playstore.png` (store), drawable/annotation per icone UI
  (`ic_play_circle`, `ic_palette`, …), `provider_paths.xml`, widget xml.

## APK Expressive (compilato)

- `resources.arsc` 2,63 MB; risorse con nomi **offuscati** (shrink R8/AAPT2):
  ~1.400 file in `res/` (xml/png/webp/9-patch). I nomi sorgente non sono
  recuperabili dall'APK se non tramite `resources.arsc` per-ID.
- `META-INF/*.version` documenta le versioni effettive delle librerie
  (Compose UI/Runtime 1.9.x presenti come transitivi, ma la UI app è
  View-based: nessuna classe app Compose nei DEX — verificato).
- Font: nessun font custom in `assets/` né `res/font` nel sorgente ⇒
  font di sistema (Roboto/Material). Windows: Segoe UI Variable (sistema).

## Mapping risorse → Windows

| Android | Windows 11 |
|---|---|
| Material3 Expressive + DynamicColors | Fluent/Mica + `SystemAccentColor` / accent personalizzato |
| `itemCoverSize` 96/128dp | GridView/ListView item 96–128px, toggle Big Cover |
| Splash anim 900ms | SplashScreen WinUI / fade-in NavigationView |
| BottomSheet (more/queue/lyrics/quality/sleep) | Flyout/ContentDialog/TeachingTip-pannello destro |
| RecyclerView shelves | StackPanel + ItemsRepeater orizzontali |
| Widget home-screen | (nessuno) → SMTC + mini-player |
