; EITOX installer (Inno Setup 6.5 or later; built and tested with 6.7). Built by build.ps1, which publishes the app first
; and passes the version from Directory.Build.props (/DAppVersion=0.6.0-beta.3 /DFileVersion=0.6.0.3).
; Per-user install by default (no administrator), with an option to install for all users.

#define AppName "EITOX"
#ifndef AppVersion
  #define AppVersion "0.6.0-beta.3"
#endif
#ifndef FileVersion
  #define FileVersion "0.6.0.3"
#endif
#define AppPublisher "Eito"
#define PublishDir "..\build\publish\EITOX"
; Mutexes of EITOX and of ModLoader (its name up to 0.6.0): setup asks to close either before installing.
#define AppMutexes "Local\EITOX.SingleInstance,Local\ModLoader.SingleInstance"
; AppId of the old «ModLoader» installer: it is removed (keeping the user's data) before EITOX is installed.
#define LegacyAppId "{6B2E4C1A-9F3D-4E7B-A5C2-1D8E0F4B7A93}"

[Setup]
AppId={{3F7C9A52-8E14-4B6D-9C2E-5A1D7F0B8E64}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppCopyright=Copyright (c) 2026 Eito
AppComments=Gaming Suite para Left 4 Dead 2 (beta). Proyecto independiente, no oficial de Valve.
VersionInfoVersion={#FileVersion}
VersionInfoProductName={#AppName}
VersionInfoProductTextVersion={#AppVersion}
VersionInfoTextVersion={#AppVersion}
VersionInfoDescription=Instalador de {#AppName} {#AppVersion}
VersionInfoCompany={#AppPublisher}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableWelcomePage=no
DisableDirPage=auto
UsePreviousAppDir=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
AppMutex={#AppMutexes}
CloseApplications=yes
RestartApplications=no
OutputDir=..\build\installer
OutputBaseFilename=EITOX-Setup-{#AppVersion}
SetupIconFile=..\assets\eitox.ico
UninstallDisplayIcon={app}\EITOX.exe
UninstallDisplayName={#AppName} {#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern dark
WizardImageFile=assets\wizard-1x.bmp,assets\wizard-2x.bmp
WizardSmallImageFile=assets\wizard-small-1x.bmp,assets\wizard-small-2x.bmp
WizardImageStretch=yes
WizardImageBackColor=$1E0F0A
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
LicenseFile=..\LICENSE.txt
; Code signing (not available yet). When there is a certificate, define a sign tool in Inno Setup named «eitoxsign» and
; uncomment this line; build.ps1 -Sign also signs EITOX.exe and eitox-cli.exe before they are packed.
;SignTool=eitoxsign
;SignedUninstaller=yes

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
es.BetaWelcome=Vas a instalar EITOX {#AppVersion}, una suite de herramientas para Left 4 Dead 2.%n%nEs una versión beta: puede contener errores. Desde la propia aplicación puedes enviar tus reportes e ideas con el botón «Comentarios».%n%nNo hace falta tener el juego configurado para instalarla.
en.BetaWelcome=You are about to install EITOX {#AppVersion}, a tool suite for Left 4 Dead 2.%n%nThis is a beta and may contain bugs. Use the «Comentarios» button inside the app to send reports and ideas.
es.DeleteData=¿Quieres borrar también tus datos de EITOX?%n%nIncluye ajustes, paquetes de mods guardados, registros, el modelo de IA descargado y las copias de seguridad de los archivos del juego.%n%nSi los borras, ya no podrás usar «Restaurar originales». Si quieres dejar el juego como estaba, pulsa «No», abre EITOX y usa «Juego» → «Restaurar originales» antes de desinstalar.%n%n«Sí» = borrar todo.   «No» = conservar los datos.
en.DeleteData=Also delete your EITOX data?%n%nThis includes settings, saved mod packages, logs, the downloaded AI model and the backups of the game files. Without them «Restore originals» is no longer possible.
es.LegacyFailed=Hay una versión anterior instalada con el nombre «ModLoader» que no se pudo quitar automáticamente. Puedes desinstalarla después desde Configuración de Windows → Aplicaciones; tus datos se conservan.
en.LegacyFailed=An earlier version installed as «ModLoader» could not be removed automatically. You can uninstall it later from Windows Settings → Apps; your data is kept.
es.OpenGuide=Ver la guía rápida de la beta
en.OpenGuide=Open the beta quick guide

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
; Only what EITOX needs at run time: the self-contained single-file app (runtime and native libraries inside), the
; advanced command-line tool, and the licences. No .pdb, no .lib import libraries, no AI model (downloaded on demand).
Source: "{#PublishDir}\EITOX.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\eitox-cli.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; DestName: "THIRD-PARTY-NOTICES.txt"; Flags: ignoreversion
Source: "..\CREDITOS.md"; DestDir: "{app}"; DestName: "CREDITOS.txt"; Flags: ignoreversion
Source: "..\docs\beta\LEEME-BETA.md"; DestDir: "{app}"; DestName: "LEEME.txt"; Flags: ignoreversion
Source: "..\licenses\*"; DestDir: "{app}\licencias"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\EITOX.exe"; Comment: "Gaming Suite para Left 4 Dead 2"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\EITOX.exe"; Comment: "Gaming Suite para Left 4 Dead 2"; Tasks: desktopicon

[Run]
Filename: "{app}\EITOX.exe"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\LEEME.txt"; Description: "{cm:OpenGuide}"; Flags: postinstall shellexec skipifsilent unchecked

[Code]
var
  DeleteUserData: Boolean;

procedure InitializeWizard();
begin
  WizardForm.WelcomeLabel2.Caption := CustomMessage('BetaWelcome');
end;

{ The «ModLoader» installation (same product, earlier name): its uninstaller removes the old program and shortcuts and
  keeps %LOCALAPPDATA%\ModLoader, which EITOX moves to %LOCALAPPDATA%\EITOX on its first start. }
function LegacyUninstaller(RootKey: Integer; var Command: String): Boolean;
begin
  Result := RegQueryStringValue(RootKey, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#LegacyAppId}_is1', 'UninstallString', Command);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Command: String;
  ResultCode: Integer;
  Found: Boolean;
begin
  Result := '';
  Found := LegacyUninstaller(HKCU, Command);
  if not Found then
    Found := LegacyUninstaller(HKLM, Command);
  if Found then
  begin
    Command := RemoveQuotes(Command);
    if not Exec(Command, '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then
      MsgBox(CustomMessage('LegacyFailed'), mbInformation, MB_OK);
  end;
end;

{ Uninstall: the program files go always; the user's data (%LOCALAPPDATA%\EITOX and the runtime extraction folder
  %TEMP%\.net\EITOX) only if the user agrees. Nothing else is touched: not the game, not other programs' folders. }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    DeleteUserData := SuppressibleMsgBox(CustomMessage('DeleteData'), mbConfirmation, MB_YESNO, IDYES) = IDYES;
  if (CurUninstallStep = usPostUninstall) and DeleteUserData then
  begin
    DelTree(ExpandConstant('{localappdata}\EITOX'), True, True, True);
    DelTree(AddBackslash(GetEnv('TEMP')) + '.net\EITOX', True, True, True);
  end;
end;
