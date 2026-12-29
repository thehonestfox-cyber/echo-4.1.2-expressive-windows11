# ECHO_FEATURE_ANALYSIS

Metodo: inventario da sorgente nightly (classi `common/clients`, ViewModel,
preferenze, string-keys 363) verificato sui componenti/classi APK.
Ogni funzione ha ID stabile F01…F46 usato in `ECHO_FEATURE_MATRIX.md`,
`ANDROID_TO_WINDOWS_MAPPING.md` e nei commenti `// Fxx` nel codice C#.

## Campi per funzione (sintesi; dettaglio in matrice)

Per ciascuna: schermata (Sxx in UI inventory), comportamento, input/output,
dipendenze (modulo M1–M14), API (client `common`), persistenza, mapping Windows.

## Gruppi funzionali

1. **Feed & navigazione** (F01–F04, F36–F38): Home/Library/Search via
   `PagedData<Shelf>`; tab ordinamento separati; quick-search con history.
   Input: tab/query; Output: shelf di `EchoMediaItem`.
2. **Media details & azioni** (F05–F06, F19–F23): header con cover/background,
   lista tracce, pulsanti Play/Shuffle/Radio; azioni condizionate dai flag
   `isLikeable/isSaveable/isFollowable/isHideable/isShareable` del modello.
3. **Playback** (F07–F12, F24, F29, F32, F34, F40): Media3 → MediaPlayer+SMTC;
   `Streamable.Media` server/background/subtitle; qualità da
   `stream_quality` (metered) / `unmetered_stream_quality`; radio da
   `PlayerRadio`; FX da `EffectsListener` (speed/pitch/bass/equalizer).
4. **Download** (F13, F43–F44): pipeline TaskType; contesti (album/playlist);
   Unified indicizza i file scaricati ("Cached songs").
5. **Playlist** (F25–F27): CRUD via `Playlist/Edit/Cover/PrivacyClient`;
   in Unified/Offline sono DB locali editabili.
6. **Estensioni & login** (F14–F18, F31, F35): loader/repo/DB; login
   WebView/Form/CustomInput; settings dichiarate dall'estensione.
7. **Builtin Offline** (F17, F39): MediaStore scan → cartelle monitorate;
   settings: `blacklist_folders`, `blacklist_folder_keywords`,
   `artist_exclusions`, `duration_filter`, `refresh_library_on_reload`, tabs.
8. **Builtin Unified** (F18, F38, F44): `unified` id, tab `show_tabs`,
   liked playlist, saved, history (`onTrackChanged`→tracking interno),
   downloads/cached songs.
9. **Impostazioni** (F28–F30, F41–F42): chiavi reali elencate in
   `ANDROID_CODE_ANALYSIS.md`; export/import in Other.
10. **Sistema** (F33–F35, F45–F46): tracker scrobbling, media-button,
    deep-link `echo://`, opener `.eapk`, widget, Auto/Cast.

Errori tipici mappati 1:1: `NotSupported` (funzione assente nell'estensione →
UI disabilita la voce, come Android), `LoginRequired` → apre login,
`Unauthorized` → re-login, rete assente → InfoBar (`no_internet`).
