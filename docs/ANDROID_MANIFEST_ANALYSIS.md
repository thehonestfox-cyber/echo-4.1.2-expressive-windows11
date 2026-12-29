# ANDROID_MANIFEST_ANALYSIS

Fonte: `AndroidManifest.xml` sorgente nightly (confrontato con i componenti
dichiarati nell'APK via Androguard — elenco identico per le attività app).
Componenti verificati nell'APK via Androguard (`analysis/apk_info.json`:
attività/servizi/receiver/provider/permessi identici al sorgente, a meno dei
componenti di libreria). Nota: la serializzazione XML del manifest via API
Androguard 4.1.4 non è riuscita in sandbox; il sorgente nightly è la fonte
autorevole per gli attributi, Androguard per l'elenco componenti.

## Permessi (21)

`INTERNET`, `ACCESS_NETWORK_STATE`, `ACCESS_WIFI_STATE`,
`CHANGE_WIFI_MULTICAST_STATE`, `WAKE_LOCK`, `VIBRATE`, `POST_NOTIFICATIONS`,
`FOREGROUND_SERVICE`, `FOREGROUND_SERVICE_MEDIA_PLAYBACK`,
`FOREGROUND_SERVICE_DATA_SYNC`, `RECEIVE_BOOT_COMPLETED`,
`READ_MEDIA_AUDIO`, `READ_EXTERNAL_STORAGE` (maxSdk 32),
`WRITE_EXTERNAL_STORAGE` (maxSdk 29), `REQUEST_INSTALL_PACKAGES`,
`REQUEST_DELETE_PACKAGES`, `UPDATE_PACKAGES_WITHOUT_USER_ACTION`,
`QUERY_ALL_PACKAGES`, `REQUEST_IGNORE_BATTERY_OPTIMIZATIONS`,
`DETECT_SCREEN_CAPTURE`, + permesso custom dynamic-receiver.

Windows mapping: `internetClient`, opt-in Music Library/`broadFileSystemAccess`
solo se packaged, `runFullTrust` per il processo desktop non-pacchettizzato.

## Componenti app

| Tipo | Nome | Note |
|---|---|---|
| Activity (launcher) | `.MainActivity` | singleTop, MAIN+LAUNCHER+APP_MUSIC+MEDIA_PLAY_FROM_SEARCH, deep-link `echo://` |
| Activity | `.MainActivity$Back` | disabled di default, back-anim Android 14+ |
| Activity | `.ui.extensions.ExtensionOpenerActivity` | VIEW content/file `*.eapk` |
| Activity | `.playback.PlayerService$MainActivityOpener` | trampolino notifica → app |
| Service | `.playback.PlayerService` | MediaLibraryService + MediaBrowserService, foreground mediaPlayback, exported |
| Receiver | `.playback.PlayerCallback$ButtonReceiver` | MEDIA_BUTTON (cuffie/bluetooth) |
| Receiver | `.widget.WidgetVertical / WidgetCircle / WidgetHorizontal` | AppWidget |
| Provider | `androidx.core.content.FileProvider` | `${applicationId}.provider` |

Attività/servizi di libreria presenti nell'APK: Google Cast
(`ReconnectionService`, `MediaIntentReceiver`), WorkManager
(`SystemJobService`, `SystemForegroundService` dataSync),
Room `MultiInstanceInvalidationService`, Firebase Transport,
ProfileInstaller, GoogleApiActivity, TrampolineActivity shortcuts,
BluetoothValidationActivity (Media3).

Application: `.MainApplication`, `appCategory=audio`, `usesCleartextTraffic=true`
(necessario a estensioni che usano HTTP), `requestLegacyExternalStorage=true`,
tema `@style/Default` (Material3 Expressive), automotive `automotive_app_desc`
(Android Auto), WorkManager initializer rimosso (inizializzato da Koin).

## Deep link / integrazioni

- `echo://` (VIEW/BROWSABLE) su MainActivity.
- Apertura file `.eapk` via `content://`/`file://` → installer estensioni.
- Media button + MediaBrowserService → Android Auto / assistenti.
- Nessun `android:autoVerify` App Links (https) dichiarato.
