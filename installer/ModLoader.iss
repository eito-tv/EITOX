; ModLoader installer (Inno Setup 6). Build with: ISCC.exe installer\ModLoader.iss
; Installs per-user by default (no admin), with an option to install for all users.

#define AppName "ModLoader"
; The version lives in one place: <Version> in Directory.Build.props. build.ps1 reads it and passes /DAppVersion=<version>.
; Inno Setup cannot read an MSBuild file, so this fallback is only for running ISCC by hand: keep it equal to Directory.Build.props.
#ifndef AppVersion
  #define AppVersion "0.6.0"
#endif
#define AppPublisher "ModLoader contributors"
#define PublishDir "..\build\publish\ModLoader"

[Setup]
AppId={{6B2E4C1A-9F3D-4E7B-A5C2-1D8E0F4B7A93}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\build\installer
OutputBaseFilename=ModLoader-Setup-{#AppVersion}
SetupIconFile=..\assets\modloader.ico
UninstallDisplayIcon={app}\ModLoader.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
LicenseFile=..\docs\LICENCIA.txt

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\ModLoader.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\ModLoader.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\ModLoader.exe"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

; User data in %LOCALAPPDATA%\ModLoader (backups, baseline, trash, logs) is intentionally NOT removed on uninstall:
; it holds the copies needed to restore the game's original files.
