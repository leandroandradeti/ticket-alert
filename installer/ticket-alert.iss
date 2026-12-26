#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

#define AppName "IT Support Monitor"
#define AppPublisher "Community"
#define AppExeName "ticket-alert.exe"
#define AppPackageName "IT-Support-Monitor"
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish\win-x64"
#endif
[Setup]
AppId={{22895D17-D785-408F-BFFB-2E2EAB11CCEE}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={localappdata}\Programs\IT Support Monitor
DefaultGroupName={#AppName}
OutputDir=..\artifacts\releases
OutputBaseFilename={#AppPackageName}-{#AppVersion}-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no
UninstallDisplayName={#AppName}
VersionInfoVersion={#AppVersion}.0
VersionInfoProductVersion={#AppVersion}
SetupLogging=yes

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"; IconFilename: "{app}\{#AppExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; IconFilename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "ITSupportMonitor"; ValueData: "{app}\{#AppExeName}"; Flags: uninsdeletevalue

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na area de trabalho"; Flags: unchecked

[Run]
Filename: "{app}\{#AppExeName}"; Description: "Iniciar o {#AppName}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}"