# ANDROID_ARCHITECTURE_DIAGRAMS

```mermaid
flowchart TB
    subgraph common[":common library"]
        C1[Extension sealed types]
        C2[27 Client interfaces]
        C3[Models: Track/Album/Feed/Streamable…]
        C4[PagedData / Page]
        C5[Providers + Settings framework]
    end
    subgraph app[":app"]
        DI[Koin DI: App]
        EL[ExtensionLoader + repo]
        OFF[OfflineExtension]
        UNI[UnifiedExtension]
        DL[Downloader + tasks]
        PS[PlayerService Media3]
        UI[UI: Main/Feed/Media/Player/Playlist/Extensions/Settings]
        WG[Widget x3]
    end
    C1 --> EL
    C2 --> OFF
    C2 --> UNI
    EL --> MUS[Music extensions<br/>DEX esterni]
    MUS --> UNI
    OFF --> UNI
    UI -->|ViewModel| DI
    DI --> EL
    DI --> DL
    DI --> PS
    DL --> UNI
    DL --> MUS
    PS -->|streamable| MUS
    PS --> WG
    UI --> PS
```

```mermaid
sequenceDiagram
    participant U as Utente
    participant H as HomeFragment
    participant VM as FeedViewModel
    participant E as MusicExtension (attiva/Unified)
    U->>H: avvio app
    H->>VM: loadHomeFeed(tab)
    VM->>E: PagedData.loadPage()
    E-->>VM: Page vacio/Shelf list
    VM-->>H: shelves renderizzate
    U->>H: tap track
    H->>VM: play(track)
    VM->>E: loadStreamableMedia(streamable)
    E-->>VM: Media.Server(sources[])
    VM->>U: riproduzione Media3 + mini-player
```

```mermaid
stateDiagram-v2
    [*] --> Loading
    Loading --> Downloading: server risolto
    Downloading --> Merging: sorgenti multiple
    Downloading --> Tagging: completato
    Merging --> Tagging
    Tagging --> SaveToUnified
    SaveToUnified --> [*]: salvato in Unified DB
    Downloading --> [*]: errore/cancel (restart/cancelAll)
```
