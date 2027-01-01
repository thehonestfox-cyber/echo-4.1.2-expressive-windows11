; Inno Setup script for Echo for Windows 11 (unpackaged self-contained publish in ..\publish)
#define MyAppName "ECHO FOR WINDOWS 11"
#define MyAppVersion "1.0.0"
#define MyAppExeName "Echo.Windows.exe"

[Setup]
AppId={{7A3B1C44-5E2D-4F6A-9B8C-1D2E3F4A5B09}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=Echo for Windows
DefaultDirName={autopf}\Echo
DisableProgramGroupPage=yes
OutputDir=..\installer
OutputBaseFilename=Echo-Setup
Compression=lzma
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "eapkassoc"; Description: "Associa i file .eapk a ECHO FOR WINDOWS 11 (doppio click su un .eapk apre Echo)"; GroupDescription: "Estensioni Echo (.eapk):"

[Registry]
; K23: .eapk file association -> Echo (per-user, removable via the task above).
; NOTE: .eapk packages contain Android DEX code and cannot be executed on
; Windows; the app copies received packages into %LOCALAPPDATA%\Echo\extensions
; and informs the user. Execution requires native (C#) ports.
Root: HKCU; Subkey: "Software\Classes\.eapk"; ValueType: string; ValueName: ""; ValueData: "EchoEapkFile"; Flags: uninsdeletevalue; Tasks: eapkassoc
Root: HKCU; Subkey: "Software\Classes\EchoEapkFile"; ValueType: string; ValueName: ""; ValueData: "Echo Extension Package (.eapk)"; Flags: uninsdeletekey; Tasks: eapkassoc
Root: HKCU; Subkey: "Software\Classes\EchoEapkFile\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName},0"; Flags: uninsdeletevalue; Tasks: eapkassoc
Root: HKCU; Subkey: "Software\Classes\EchoEapkFile\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""; Flags: uninsdeletevalue; Tasks: eapkassoc
Root: HKCU; Subkey: "Software\Classes\Applications\{#MyAppExeName}\SupportedTypes"; ValueType: string; ValueName: ".eapk"; ValueData: ""; Flags: uninsdeletevalue; Tasks: eapkassoc

[Files]
Source: "{#SourcePath}..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\ECHO FOR WINDOWS 11"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\ECHO FOR WINDOWS 11"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
