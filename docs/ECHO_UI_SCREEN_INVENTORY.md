# ECHO_UI_SCREEN_INVENTORY

Da layout XML nightly (104) + frammenti `ui/`. Finestra desktop WinUI: layout
adattato (NavigationView + pannelli), non ridimensionamento 1:1 mobile.

| ID | Schermata Android | Layout | Windows |
|---|---|---|---|
| S01 | Shell principale (bottom nav Home/Search/Library + mini-player) | `fragment_main.xml`, `item_player_collapsed*`, `nav_menu.xml` | `MainWindow`: NavigationView sinistra + mini-player inferiore |
| S02 | Home (feed shelves/tab/sort) | `fragment_home.xml`, `fragment_recycler_with_refresh.xml` | `HomePage` (ItemsRepeater orizzontali per Shelf) |
| S03 | Library | `fragment_library.xml` | `LibraryPage` |
| S04 | Search + QuickSearch + history | `fragment_search.xml`, `item_quick_search_*`, `item_search_bar.xml` | `SearchPage` (AutoSuggestBox) |
| S05 | Dettaglio media (header collassabile, tracce, azioni) | `fragment_media.xml`, `fragment_media_details.xml`, `item_media_header.xml` | `MediaDetailsPage` |
| S06 | More bottom-sheet (azioni elemento) | `dialog_media_more.xml` | MenuFlyout contestuale |
| S07 | Player espanso (cover, seekbar, shuffle/repeat/like) | `fragment_player.xml`, `item_player_*` | `PlayerPage` (overlay/vista dedicata) |
| S08 | Queue / Up Next | `fragment_player_queue.xml` | pannello Queue in PlayerPage |
| S09 | Lyrics | `fragment_player_lyrics.xml`, `item_lyric/item_lyrics_item.xml` | vista Lyrics in PlayerPage |
| S10 | Track info / capitoli | `fragment_player_info.xml` | sezione Info in PlayerPage |
| S11 | Player more | `fragment_player_more.xml` | MenuFlyout player |
| S12 | Quality selection | `dialog_player_quality_selection.xml` | ComboBox qualità (se Streamable multi-sorgente) |
| S13 | Sleep timer | `dialog_player_sleep_timer.xml` | ComboBox 15/30/45/60min + fine traccia |
| S14 | Audio FX | `fragment_audio_fx.xml`, `dialog_player_audio_fx.xml` | sezione Settings→Player (parziale, K5) |
| S15 | Downloads | `fragment_download.xml`, `item_download*.xml` | `DownloadsPage` |
| S16 | Extensions manage | `fragment_manage_extensions.xml`, `item_extension.xml` | `ExtensionsPage` |
| S17 | Extensions add/list/installer | `dialog_extension_add.xml`, `dialog_extensions_add_list.xml`, `dialog_extension_installer.xml`, `dialog_extensions_list.xml` | dialoghi in ExtensionsPage (repo JSON + file manifest) |
| S18 | Extension info | `preference_extension_info.xml`, `ExtensionInfoFragment` | sezione/form in ExtensionsPage |
| S19 | Login (webview/form/custom/user-list) | `fragment_webview.xml`, `fragment_extension_login_*.xml`, `dialog_login_user_list.xml` | `LoginPage` (WebView2 + form) |
| S20 | Playlist create/delete | `dialog_playlist_create.xml`, (delete bottomsheet) | ContentDialog |
| S21 | Playlist edit + search tracce | `fragment_playlist_edit.xml`, `fragment_playlist_search.xml` | `PlaylistEditPage`/dialog |
| S22 | Save to playlist | `dialog_playlist_save.xml` | ContentDialog lista playlist |
| S23 | Settings (bottom sheet root) | `dialog_settings.xml`, `BaseSettingsFragment` | `SettingsPage` |
| S24 | Settings Player | (preference screen) | SettingsPage → sezione Player |
| S25 | Settings Look & Feel | (preference screen) | SettingsPage → sezione Aspetto |
| S26 | Settings Other | (preference screen) | SettingsPage → sezione Altro |
| S27 | Exception fragment | `fragment_exception.xml` | InfoBar errore |
| S28 | Color picker | `dialog_color_picker.xml`, `item_color_card.xml` | ColorPicker WinUI |
| S29 | Sort dialog | `dialog_sort.xml` | ComboBox ordinamento feed |
| S30 | Widget (×3 tipi, 7 layout) | `widget_*.xml` | n/a → SMTC/mini-player |
