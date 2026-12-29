# Distribución de EITOX 0.6.0-beta.1

## Generar el instalador
`powershell -ExecutionPolicy Bypass -File build.ps1` (pruebas → publicación Beta → instalador).
- Resultado: `build\installer\EITOX-Setup-0.6.0-beta.1.exe` (x64, Windows 10 1809+).
- `-Edition Full` genera la versión completa (la del desarrollador) con el mismo código.
- Requiere Inno Setup 6.5 o posterior (probado con 6.7) en `%LOCALAPPDATA%\Programs\Inno Setup 6`.
- La versión sale de `Directory.Build.props` (`Version` y `FileVersion`): es el único sitio donde se cambia.

## Qué instala
`EITOX.exe` (aplicación, .NET incluido), `eitox-cli.exe` (consola, uso avanzado), `LICENSE.txt`,
`THIRD-PARTY-NOTICES.txt`, `CREDITOS.txt`, `LEEME.txt` y la carpeta `licencias`. No instala el modelo de IA
(`isnetis.onnx`, 176 MB): EITOX lo descarga la primera vez que se usa «Eliminar fondo», con permiso del usuario.

## Firma digital y SmartScreen
El instalador y los ejecutables **no están firmados**. Windows SmartScreen puede mostrar «Windows protegió su PC» la
primera vez: es el aviso normal para programas sin firma o con poca reputación, no un fallo. Los testers deben
descargarlo solo del enlace oficial de la beta y pulsar «Más información» → «Ejecutar de todas formas».
Para firmar más adelante (certificado de firma de código):
1. `build.ps1 -Sign` con `EITOX_SIGN_ARGS` (argumentos de signtool que eligen el certificado) firma `EITOX.exe` y
   `eitox-cli.exe` antes de empaquetarlos.
2. En `installer\EITOX.iss`, define en Inno Setup una herramienta de firma llamada `eitoxsign` y descomenta `SignTool=` y
   `SignedUninstaller=` para firmar también el instalador y el desinstalador.

## Antes de compartir el enlace
- Publica el SHA-256 del instalador (lo imprime `build.ps1`) para que se pueda comprobar.
- Rellena `Branding.FeedbackUrl` (y las redes) cuando exista el canal de feedback público: el botón aparece solo.
- El código fuente es público: puedes enlazar https://github.com/eito-tv/EITOX.
