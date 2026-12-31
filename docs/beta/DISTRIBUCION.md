# Distribución de EITOX

## Generar el instalador
`powershell -ExecutionPolicy Bypass -File build.ps1` (pruebas → publicación Beta → instalador).
- Resultado: `build\installer\EITOX-Setup-<versión>.exe` (x64, Windows 10 1809+).
- `-Edition Full` genera la versión completa (la del desarrollador) con el mismo código.
- Requiere Inno Setup 6.7 o posterior de la serie 6 (probado con 6.7.3) en `%LOCALAPPDATA%\Programs\Inno Setup 6`.
- La versión sale de `Directory.Build.props` (`Version` y `FileVersion`): es el único sitio donde se cambia.

## Probar el instalador
`python scripts/pruebas/instalador.py [carpeta de capturas]` (requiere Pillow): compila `installer/EITOX.iss` con otra identidad y un programa
de mentira, y prueba instalar, repetir, actualizar, reparar, no ir hacia atrás y quitar, en español y en inglés, y la pregunta del
idioma. No toca el EITOX instalado ni sus datos, no enseña ventanas y no deja nada. Tarda un par de minutos.

- `installer/EITOX.iss`: qué se instala y todos los textos (español e inglés).
- `installer/ventana.iss`: el panel, los botones y qué se dice en cada momento.
- `installer/escena.iss`: la puerta animada. Sus dibujos salen de la aplicación; si cambia el refugio, se regeneran con
  `dotnet run scripts/arte/puerta-instalador.cs -- <carpeta>` y `python scripts/arte/instalador.py <carpeta>`. Los
  carteles en inglés, igual en otra carpeta, con `en` al final de las dos órdenes.

## Qué instala
`EITOX.exe` (aplicación, .NET incluido), `eitox-cli.exe` (consola, uso avanzado), `LICENSE.txt` (y `LICENSE.en.txt` en inglés), `LEEME.txt` (`README.txt` en inglés),
`THIRD-PARTY-NOTICES.txt`, `CREDITOS.txt`, `idioma.txt` y las carpetas `licencias` y `desinstalar` (los dibujos y las letras del desinstalador). No instala el modelo de IA
(`isnetis.onnx`, 176 MB): EITOX lo descarga la primera vez que se usa «Eliminar fondo», con permiso del usuario.

## Publicar para que EITOX se actualice solo
La edición Beta instalada busca al abrirse la última release publicada en GitHub y ofrece «Actualizar ahora». Diseño y
motivos: [actualizaciones.md](../planes/actualizaciones.md).

**Una sola vez**, quien vaya a publicar crea las claves con `powershell -ExecutionPolicy Bypass -File publicar.ps1 -CrearClave`:
- La privada queda en `%USERPROFILE%\.eitox\firma`. Guarda una copia en un gestor de contraseñas y nunca la subas a git ni a
  GitHub. Si se pierde, las versiones instaladas no aceptan más actualizaciones.
- La pública se escribe en `src/ModLoader.Services/clave-publica.txt` y sí va a git. Mientras esté vacía, EITOX no busca
  actualizaciones.

**En cada versión**, con la versión subida, su entrada en `CHANGELOG.md` y todo en `main`:
1. `powershell -ExecutionPolicy Bypass -File publicar.ps1`: prueba, compila, firma y crea la release **en borrador**.
2. Descarga el instalador del borrador y pruébalo.
3. En GitHub, «Publish release» con «Set as a pre-release» **desmarcado**, también en las betas: GitHub no ofrece las
   «pre-release» como última versión. Desde ese momento la reciben todos.

Si una versión sale mal, no basta con borrar la release: quien ya actualizó se queda en ella. Publica otra con un número mayor.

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
