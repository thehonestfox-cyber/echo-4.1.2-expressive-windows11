# ANDROID_SERVICE_MAP

## Servizi interni (app)

| Servizio | Tipo Android | Windows |
|---|---|---|
| `playback/PlayerService` | MediaLibraryService (foreground mediaPlayback) | `PlayerService` WinUI: MediaPlayer + SMTC (`SystemMediaTransportControls`) |
| `download/DownloadWorker` | WorkManager dataSync | `DownloadService` (async background in app) |
| `extensions/ExtensionLoader` | flows + DexClassLoader | `ExtensionManager` (manifest `.echoext.json`) |
| `playback/{listener,renderer,source}` | listener Media3 | eventi MediaPlayer/SMTC + `PlaybackQueue` |
| `widget/*` | AppWidget receivers | — (mini-player/SMTC) |

## Servizi di libreria/esterni nell'APK

- Media3 Session (`BluetoothValidationActivity`): pairing BT → SMTC buttons.
- Google Cast (`ReconnectionService`, `MediaIntentReceiver`): **nessun**
  equivalente WinUI — documentato come non riproducibile.
- WorkManager (`SystemJobService`, `SystemForegroundService`):
  sostituito da code async in-app.
- Firebase Transport/Crashlytics (solo con google-services.json): assente.

## Comunicazioni

- OkHttp (app+estensioni) con `PublicSuffixDatabase` per cookie.
- WebView "Request Inspector" per login estensioni protette da JS.
- Nessun socket/WebSocket proprio nel client; lo streaming avviene via
  `Streamable.Media.Server.sources` (URL/HLS/DASH) risolti dall'estensione.
