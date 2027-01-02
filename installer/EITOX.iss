; EITOX installer (Inno Setup 6.7 or later). Built by build.ps1, which publishes the app first and passes the version from
; Directory.Build.props (/DAppVersion=0.7.1 /DFileVersion=0.7.1.1).
; Per-user install by default (no administrator), with an option to install for all users. Updates go where EITOX already is:
; Inno Setup only remembers that with the question at the start («dialog»), which is asked once, on a new install.
; The window is ours: escena.iss (the safe room that moves) and ventana.iss (panel, buttons and what each moment says).
; Inno Setup still does the work underneath: files, registry, uninstaller, silent updates.

#ifndef AppVersion
  #define AppVersion "0.7.1"
#endif
#ifndef FileVersion
  #define FileVersion "0.7.1.1"
#endif
; What identifies an installation. scripts/pruebas/instalador.py changes all of it to rehearse without touching the real EITOX.
#ifndef AppName
  #define AppName "EITOX"
#endif
#ifndef AppGuid
  #define AppGuid "3F7C9A52-8E14-4B6D-9C2E-5A1D7F0B8E64"
#endif
#ifndef PublishDir
  #define PublishDir "..\build\publish\EITOX"
#endif
; Mutexes of EITOX and of ModLoader (its name up to 0.6.0): neither may be open while its files are replaced.
#ifndef AppMutexes
  #define AppMutexes "Local\EITOX.SingleInstance,Local\ModLoader.SingleInstance"
#endif
; AppId of the old «ModLoader» installer: it is removed (keeping the user's data) before EITOX is installed.
#ifndef LegacyAppGuid
  #define LegacyAppGuid "6B2E4C1A-9F3D-4E7B-A5C2-1D8E0F4B7A93"
#endif
#ifndef OutputDir
  #define OutputDir "..\build\installer"
#endif
#define AppPublisher "Eito"
#define Fonts "..\src\ModLoader.App\Assets\Fonts"

[Setup]
AppId={{{#AppGuid}}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppCopyright=Copyright (c) 2026 Eito
AppComments={cm:Comments}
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
DisableDirPage=no
UsePreviousAppDir=yes
; The language comes first, with the one of Windows marked (or the last one used here). An update from EITOX passes /LANG=.
ShowLanguageDialog=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
CloseApplications=yes
RestartApplications=no
OutputDir={#OutputDir}
OutputBaseFilename={#AppName}-Setup-{#AppVersion}
SetupIconFile=..\assets\eitox.ico
UninstallDisplayIcon={app}\EITOX.exe
UninstallDisplayName={#AppName} {#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern dark polar
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
; Code signing (not available yet). When there is a certificate, define a sign tool in Inno Setup named «eitoxsign» and
; uncomment this line; build.ps1 -Sign also signs EITOX.exe and eitox-cli.exe before they are packed.
;SignTool=eitoxsign
;SignedUninstaller=yes

[Languages]
; The first one is for a Windows that speaks neither.
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Messages]
es.ConfirmUninstall=¿Quieres quitar %1 de este equipo?%n%nTus mods y tu juego se quedan como están ahora.
es.UninstalledAll=%1 se quitó de este equipo. ¡Hasta la próxima partida!
en.ConfirmUninstall=Remove %1 from this computer?%n%nYour mods and your game stay as they are now.
en.UninstalledAll=%1 was removed from this computer. See you next game!

es.PrivilegesRequiredOverrideInstruction=¿Para quién es EITOX?
es.PrivilegesRequiredOverrideText1=
es.PrivilegesRequiredOverrideText2=Si no sabes qué elegir, «solo para mí» es lo normal.
es.PrivilegesRequiredOverrideAllUsers=Para &todos los usuarios de este equipo
es.PrivilegesRequiredOverrideAllUsersRecommended=Para &todos los usuarios de este equipo
es.PrivilegesRequiredOverrideCurrentUser=Solo para &mí
es.PrivilegesRequiredOverrideCurrentUserRecommended=Solo para &mí (recomendado)
en.PrivilegesRequiredOverrideInstruction=Who is EITOX for?
en.PrivilegesRequiredOverrideText1=
en.PrivilegesRequiredOverrideText2=If you are not sure, “only for me” is the usual choice.
en.PrivilegesRequiredOverrideCurrentUserRecommended=Only for &me (recommended)

[CustomMessages]
es.Comments=Gaming Suite para Left 4 Dead 2. Proyecto independiente, no oficial de Valve.
en.Comments=Gaming Suite for Left 4 Dead 2. Independent project, not official from Valve.
es.ShortcutComment=Gaming Suite para Left 4 Dead 2
en.ShortcutComment=Gaming Suite for Left 4 Dead 2
es.OtherPlace=EITOX ya está instalado de otra forma en este equipo (para ti o para todos los usuarios) y quedaría dos veces. Abre el instalador sin /ALLUSERS ni /CURRENTUSER.
en.OtherPlace=EITOX is already installed another way on this computer (for you or for all users) and there would be two of it. Open the installer without /ALLUSERS or /CURRENTUSER.
es.Tagline=Mods y herramientas para Left 4 Dead 2
en.Tagline=Mods and tools for Left 4 Dead 2
es.NewTitle=Instalar EITOX
en.NewTitle=Install EITOX
es.NewText=Versión {#AppVersion}. No hace falta tener el juego configurado para instalarla.
en.NewText=Version {#AppVersion}. The game does not need to be set up to install it.
es.Install=Instalar
en.Install=Install
es.Shortcut=Crear acceso en el escritorio
en.Shortcut=Create a desktop shortcut
es.Folder=Carpeta
en.Folder=Folder
es.Change=Cambiar
en.Change=Change
es.PickFolder=Elige dónde instalar EITOX:
en.PickFolder=Choose where to install EITOX:
es.License=Al instalar aceptas la licencia
en.License=By installing you accept the license
es.LicenseTitle=Licencia
en.LicenseTitle=License
es.Back=Volver
en.Back=Back
es.UpdateTitle=Actualizar EITOX
en.UpdateTitle=Update EITOX
es.UpdateText=Tienes la %1 y vas a pasar a la {#AppVersion}. Tus paquetes, ajustes y copias de seguridad se conservan.
en.UpdateText=You have %1 and are moving to {#AppVersion}. Your packs, settings and backups are kept.
es.Update=Actualizar
en.Update=Update
es.RepairTitle=Reparar EITOX
en.RepairTitle=Repair EITOX
es.RepairText=Ya tienes la {#AppVersion}, pero le faltan archivos o están dañados. Se vuelven a poner sin tocar tus datos.
en.RepairText=You already have {#AppVersion}, but some files are missing or damaged. They are put back without touching your data.
es.Repair=Reparar
en.Repair=Repair
es.SameTitle=Ya tienes EITOX
en.SameTitle=You already have EITOX
es.SameText=La versión {#AppVersion} está instalada y completa: no hace falta instalarla otra vez.%n%nCuando salga una nueva, EITOX te avisa al abrirlo y se actualiza con un botón.
en.SameText=Version {#AppVersion} is installed and complete: there is no need to install it again.%n%nWhen a new one comes out, EITOX tells you when you open it and updates with one button.
es.NewerTitle=Tienes una más nueva
en.NewerTitle=Yours is newer
es.NewerText=Este instalador trae la {#AppVersion} y ya tienes la %1. No se cambia nada, para no llevarte hacia atrás.
en.NewerText=This installer brings {#AppVersion} and you already have %1. Nothing is changed, so you do not go backwards.
es.Open=Abrir EITOX
en.Open=Open EITOX
es.Close=Cerrar
en.Close=Close
es.Cancel=Cancelar
en.Cancel=Cancel
es.InstallingTitle=Instalando
en.InstallingTitle=Installing
es.UpdatingTitle=Actualizando
en.UpdatingTitle=Updating
es.Installing=Copiando EITOX {#AppVersion} a tu equipo. La puerta se abre al terminar.
en.Installing=Copying EITOX {#AppVersion} to your computer. The door opens when it is done.
es.UpdatingSilent=Preparando EITOX {#AppVersion}. Se abre solo al terminar.
en.UpdatingSilent=Getting EITOX {#AppVersion} ready. It opens by itself when it is done.
es.DoneTitle=Listo
en.DoneTitle=All set
es.DoneText=EITOX {#AppVersion} ya está en tu equipo.%n%nLas próximas versiones te llegan desde el propio programa: te avisa al abrirlo y se actualiza con un botón.
en.DoneText=EITOX {#AppVersion} is on your computer.%n%nNew versions reach you from the program itself: it tells you when you open it and updates with one button.
es.OpenGuide=Ver la guía rápida
en.OpenGuide=Open the quick guide
es.BusyTitle=EITOX está abierto
en.BusyTitle=EITOX is open
es.BusyText=Hay que cerrarlo para cambiar sus archivos. En cuanto se cierre, esto sigue solo.
en.BusyText=It has to be closed to change its files. As soon as it closes, this goes on by itself.
es.CloseApp=Cerrar EITOX
en.CloseApp=Close EITOX
es.FailTitle=No se pudo instalar
en.FailTitle=It could not be installed
es.StopMotion=Parar animación
en.StopMotion=Stop animation
es.StartMotion=Animar
en.StartMotion=Play animation
es.RemovingText=La puerta se cierra. Tu juego no se toca.
en.RemovingText=The door is closing. Your game is not touched.
es.DeleteTitle=¿Qué hacemos con tus datos?
en.DeleteTitle=What about your data?
es.DeleteData=Son tus ajustes, paquetes de mods, registros, el modelo de IA y las copias de seguridad de los archivos del juego.%n%nSi los borras no hay vuelta atrás. Para dejar antes el juego como estaba: abre EITOX, «Reparar», «Volver al juego original».
en.DeleteData=Your settings, mod packs, logs, the AI model and the backups of the game files.%n%nDeleting them cannot be undone. To put the game back as it was first: open EITOX, “Repair”, “Back to the original game”.
es.KeepData=Conservar mis datos%nSi vuelves a instalar EITOX, todo sigue igual.
en.KeepData=Keep my data%nIf you install EITOX again, everything is still there.
es.DropData=Borrar todo%nTambién las copias de seguridad del juego.
en.DropData=Delete everything%nThe backups of the game too.
es.LegacyFailed=Hay una versión anterior instalada con el nombre «ModLoader» que no se pudo quitar automáticamente. Puedes desinstalarla después desde Configuración de Windows → Aplicaciones; tus datos se conservan.
en.LegacyFailed=An earlier version installed as “ModLoader” could not be removed automatically. You can uninstall it later from Windows Settings → Apps; your data is kept.

[Files]
; What the window needs before anything is installed goes first: with solid compression, the rest would have to be unpacked too.
Source: "assets\*.bmp"; Flags: dontcopy
Source: "{#Fonts}\Rubik.ttf"; Flags: dontcopy
Source: "{#Fonts}\Silkscreen-Regular.ttf"; Flags: dontcopy
Source: "..\LICENSE.txt"; Flags: dontcopy
Source: "LICENSE.en.txt"; Flags: dontcopy
; Only what EITOX needs at run time: the self-contained single-file app (runtime and native libraries inside), the
; advanced command-line tool, and the licences. No .pdb, no .lib import libraries, no AI model (downloaded on demand).
Source: "{#PublishDir}\EITOX.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\eitox-cli.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE.en.txt"; DestDir: "{app}"; Flags: ignoreversion; Languages: en
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; DestName: "THIRD-PARTY-NOTICES.txt"; Flags: ignoreversion
Source: "..\CREDITOS.md"; DestDir: "{app}"; DestName: "CREDITOS.txt"; Flags: ignoreversion
Source: "..\docs\beta\LEEME-BETA.md"; DestDir: "{app}"; DestName: "LEEME.txt"; Flags: ignoreversion; Languages: es
Source: "..\docs\beta\README-BETA.en.md"; DestDir: "{app}"; DestName: "README.txt"; Flags: ignoreversion; Languages: en
Source: "..\licenses\*"; DestDir: "{app}\licencias"; Flags: ignoreversion
; The uninstaller closes the door again and has nowhere else to take it from.
Source: "assets\abre.bmp"; DestDir: "{app}\desinstalar"; Flags: ignoreversion
Source: "assets\cartel-abre.bmp"; DestDir: "{app}\desinstalar"; Flags: ignoreversion; Languages: en
Source: "assets\rotulo.bmp"; DestDir: "{app}\desinstalar"; Flags: ignoreversion
Source: "{#Fonts}\Rubik.ttf"; DestDir: "{app}\desinstalar"; Flags: ignoreversion
Source: "{#Fonts}\Silkscreen-Regular.ttf"; DestDir: "{app}\desinstalar"; Flags: ignoreversion

[InstallDelete]
; Those of the other language, if this one was chosen now.
Type: files; Name: "{app}\README.txt"; Languages: es
Type: files; Name: "{app}\LICENSE.en.txt"; Languages: es
Type: files; Name: "{app}\desinstalar\cartel-abre.bmp"; Languages: es
Type: files; Name: "{app}\LEEME.txt"; Languages: en

[UninstallDelete]
; The language chosen here, which EITOX reads (EscribirIdioma, in ventana.iss)
Type: files; Name: "{app}\idioma.txt"

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\EITOX.exe"; Comment: "{cm:ShortcutComment}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\EITOX.exe"; Comment: "{cm:ShortcutComment}"; Check: QuiereAcceso

[Code]
#include "escena.iss"
#include "ventana.iss"
