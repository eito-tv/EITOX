# Avisos de terceros — EITOX 0.7.1

EITOX usa los siguientes componentes de terceros. Los textos completos de sus licencias y avisos se instalan junto a la
aplicación, en la carpeta `licencias`.

## Incluidos en el instalador (dentro de `EITOX.exe`)

### .NET Runtime y Windows Desktop Runtime (WPF)
- Microsoft .NET 10 (`Microsoft.NETCore.App` y `Microsoft.WindowsDesktop.App`): EITOX se publica con el runtime incluido
  («self-contained»), así que no hace falta instalar .NET.
- Licencia: MIT. Copyright (c) .NET Foundation and Contributors.
- Archivos: `licencias/dotnet-runtime-LICENSE.txt`, `licencias/dotnet-runtime-THIRD-PARTY-NOTICES.txt`,
  `licencias/windowsdesktop-runtime-LICENSE.txt`.

### CommunityToolkit.Mvvm 8.4.0
- https://github.com/CommunityToolkit/dotnet
- Licencia: MIT. Copyright (c) .NET Foundation and Contributors.
- Archivos: `licencias/CommunityToolkit.Mvvm-LICENSE.txt`, `licencias/CommunityToolkit.Mvvm-ThirdPartyNotices.txt`.

### NAudio 2.2.1
- Paquetes `NAudio.Wasapi` y `NAudio.Core` — https://github.com/naudio/NAudio
- Licencia: MIT. Copyright (c) Mark Heath y colaboradores.
- Uso: convertir la canción y los sonidos que elige el jugador al formato del menú del juego, con los códecs de Windows.
- Archivo: `licencias/NAudio-LICENSE.txt`.

### NetSparkle 3.1.0 y Chaos.NaCl 0.9.4
- Paquetes `NetSparkleUpdater.SparkleUpdater` y `NetSparkleUpdater.Chaos.NaCl` — https://github.com/NetSparkleUpdater/NetSparkle
- Licencia: MIT. Copyright (c) Deadpikle y colaboradores. Chaos.NaCl incluye partes de Bouncy Castle (MIT) y de dominio público.
- Uso: buscar versiones nuevas de EITOX en GitHub, descargarlas y comprobar su firma.
- Archivos: `licencias/NetSparkle-LICENSE.txt`, `licencias/Chaos.NaCl-LICENSE.txt`.

### System.IO.Hashing 10.0.16
- Paquete de Microsoft del repositorio de .NET — https://github.com/dotnet/dotnet
- Licencia: MIT. Copyright (c) .NET Foundation and Contributors.
- Uso: la suma de control CRC-32 al crear y verificar el paquete Versus.
- Archivos: `licencias/dotnet-runtime-LICENSE.txt` (el mismo texto MIT) y `licencias/System.IO.Hashing-THIRD-PARTY-NOTICES.txt`.

### ONNX Runtime 1.31.1
- Paquete `Microsoft.ML.OnnxRuntime` — https://github.com/microsoft/onnxruntime
- Licencia: MIT. Copyright (c) Microsoft Corporation.
- Uso: ejecutar en el propio PC el modelo de «Eliminar fondo» del Creador de Sprays.
- Archivos: `licencias/onnxruntime-LICENSE.txt`, `licencias/onnxruntime-ThirdPartyNotices.txt`.

### Simple Icons 16.41.0 (íconos de redes sociales)
- https://simpleicons.org — https://github.com/simple-icons/simple-icons
- Licencia: CC0 1.0 (dominio público). Las marcas siguen siendo de sus dueños: ver «Marcas».
- Uso: los íconos de YouTube, Twitch, TikTok, X, Discord, GitHub, Instagram, Spotify, Steam y Xbox junto a los enlaces a los
  perfiles (`Infrastructure/Branding.cs`, `SocialIcons`). El de Xbox es de la versión 12.4.0, también CC0: las siguientes ya
  no lo traen. El de «Mi página» es un dibujo propio.

### Rubik y Silkscreen (fuentes)
- Rubik: Copyright 2015 The Rubik Project Authors (https://github.com/googlefonts/rubik).
- Silkscreen: Copyright 2001 The Silkscreen Project Authors (https://github.com/googlefonts/silkscreen).
- Licencia: SIL Open Font License 1.1. Textos completos en `licencias/Rubik-OFL.txt` y `licencias/Silkscreen-OFL.txt`.
- Uso: van incrustadas en `EITOX.exe`, sin modificar: Rubik en los textos y Silkscreen en el logo, los títulos y algunos botones.

## Descargado aparte, solo si lo usas (no va en el instalador)

### anime-segmentation (`isnetis.onnx`)
- Autor: SkyTNT — https://huggingface.co/skytnt/anime-seg (revisión `493cb60893f47441b26ec4fb9a306bce9e342982`) y
  https://github.com/SkyTNT/anime-segmentation
- Licencia: Apache-2.0.
- EITOX lo descarga una sola vez (176 MB), con permiso del usuario, la primera vez que se pulsa «Eliminar fondo», y
  comprueba su SHA-256 (`f15622d853e8260172812b657053460e20806f04b9e05147d49af7bed31a6e99`). Las imágenes del usuario
  nunca se envían: el modelo se ejecuta en el propio PC.

### RAD Video Tools (compresor Bink)
- Autor: Epic Games, Inc. (RAD Game Tools) — https://www.radgametools.com/bnkdown.htm
- Licencia: la de RAD Video Tools, gratuita. No da permiso claro para redistribuirlo, así que EITOX no lo incluye.
- EITOX descarga el instalador oficial (`RADTools.exe`, unos 1,3 MB) una sola vez, con permiso del usuario, la primera
  vez que se aplica un fondo en «Fondos». RAD no publica un hash y el archivo cambia con cada versión, así que EITOX
  comprueba su firma Authenticode con Windows (cadena válida y firmante «Epic Games Inc.» o «RAD Game Tools, Inc.»)
  antes de ejecutarlo. Se instala en silencio en la carpeta de datos de EITOX (`tools\RADVideo`) con los permisos del
  usuario (capa de compatibilidad `RunAsInvoker`): sin pedir administrador, sin entrada en «Aplicaciones» y sin asociar
  archivos.
- Las imágenes del usuario no salen del PC: la conversión es local.

## Usado para crear recursos (no va en el instalador)

### Press Start 2P (fuente)
- Autor: CodeMan38 — http://www.zone38.net/ y https://github.com/google/fonts/tree/main/ofl/pressstart2p
- Licencia: SIL Open Font License 1.1. Copyright 2012 The Press Start 2P Project Authors (cody@zone38.net), with
  Reserved Font Name "Press Start 2P".
- Uso: la pintada «EITOX» del banner de Inicio (`src/ModLoader.App/Assets/banner-eitox.png`) está rasterizada con esta
  fuente sin modificarla. EITOX no distribuye el archivo de la fuente. La OFL no se aplica a los documentos creados con
  la fuente (cláusula 5).

## Marcas
Left 4 Dead 2, Steam y Valve son marcas de Valve Corporation. Left 4 Dead se creó con Turtle Rock Studios. EITOX es un
proyecto independiente y no es un producto oficial de Valve ni de Turtle Rock Studios, ni está patrocinado por ellos.
Los sonidos y la música que se oyen en EITOX son del juego: se reproducen desde tu propia instalación de Left 4 Dead 2.
EITOX no los incluye, no los copia y no los distribuye.

YouTube, Twitch, TikTok, X, Discord, GitHub, Instagram, Spotify y Xbox son marcas de sus respectivos dueños. Sus íconos solo se usan
para enlazar a los perfiles del equipo; no implican patrocinio ni relación con EITOX.
