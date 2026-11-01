# ADR 0002 — Capas, interfaz y empaquetado

**Estado:** aceptada

## Capas
```
ModLoader.App (WPF, MVVM)   ModLoader.Cli
          └──────┬──────────────┘
          ModLoader.Services  ← única fachada que usan la interfaz y el CLI (ModLoaderContext)
   ┌──────┬──────┼──────────┬───────────┬──────────┬────────┬────────────┐
 Install Library Modpacks  Config     Sprays    Diagnostics  Steam    Backup
   └──────┴───────┴─── Vpk ─┴─── Logging ─┴──── Core (rutas, escritura atómica, KeyValues, addonlist) ┘
```
- La interfaz no conoce formatos de archivo. Solo llama a la fachada y a los motores a través de ella.
- `Install` es el **único** componente que escribe en la carpeta del juego, aparte de `Config` (autoexec) y `Sprays` (logos). Todos pasan por `TransactionJournal`.

## Decisiones
| Tema | Decisión | Motivo |
|---|---|---|
| Lectura de imágenes para sprays | WIC (decodificadores de Windows) en la app. El núcleo VTF/DXT trabaja con RGBA en memoria | El núcleo se puede probar sin interfaz y no necesita bibliotecas nativas extra |
| GIF animados | Composición por fotograma con `/imgdesc` y `/grctlext/Disposal` | Los GIF optimizados solo guardan rectángulos parciales |
| Vista previa del spray | Se decodifica el **VTF resultante**, no la imagen original | El usuario ve los artefactos reales de la compresión DXT |
| Modo de carga SearchPath | Opcional por perfil, con aviso explícito sobre normas de servidores | ADR 0001 B |
| Workshop | Web API oficial + `file_url` HTTPS; verificación de tamaño, estructura y CRC; si no hay `file_url`, se abre Steam | ADR 0001 C. Verificado: el archivo descargado coincide en SHA-256 con la copia de Steam (H5) |
| Mods del Workshop | No se borran: «Desinstalar» abre Steam para cancelar la suscripción | Los gestiona Steam; borrarlos solo provocaría que se volvieran a descargar |
| Accesos directos | `IShellLink` por COM, sin PowerShell ni VBS | Evita los patrones que suelen marcar los antivirus |
| Publicación | Autónoma de un solo archivo (win-x64), **sin** compresión de archivo único | Medido: con compresión, el exe baja de 140 a 65 MB pero el instalador sube de 68 a 91 MB. Se prioriza la descarga pequeña y el arranque rápido |
| Instalador | Inno Setup 6, por usuario por defecto (sin administrador); conserva `%LOCALAPPDATA%\ModLoader` al desinstalar | Los respaldos son necesarios para restaurar el juego aunque se desinstale ModLoader |
| Verificación visual | `ModLoader.exe --screenshots <carpeta>` renderiza cada página de la ventana real | Comprobación reproducible de la interfaz sin herramientas externas |
| Datos aislados | Variable `MODLOADER_DATA` | Pruebas y diagnósticos sin tocar el perfil real |
