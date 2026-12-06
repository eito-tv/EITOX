# EITOX — Comportamiento del programa

> Referencia escrita para la 0.5.0. Lo que cambió después está en [CHANGELOG.md](../../CHANGELOG.md); el estado actual, en [ESTADO.md](../../ESTADO.md).

Qué hace cada herramienta, qué archivos lee y escribe, cómo se protege y cómo se deshace cada cambio. Versión 0.5.0 (`main`). Todo lo descrito sale del código de `src/`; las pruebas que lo cubren están en `tests/ModLoader.Tests`.

**Notación de rutas**
- `<L4D2>`: raíz del juego (por ejemplo `…\steamapps\common\Left 4 Dead 2`).
- `<juego>`: `<L4D2>\left4dead2`.
- `<datos>`: datos de EITOX, `%LOCALAPPDATA%\ModLoader`, o la carpeta indicada en `MODLOADER_DATA`.
- `<Steam>`: carpeta de Steam.

## 1. Principios que se aplican a todo
1. **Un solo escritor.** Solo `ModLoader.Install` (`InstallEngine`), `ModLoader.Config` (`ConfigManager`) y `ModLoader.Sprays` (`SprayInstaller`) escriben en la carpeta del juego. La interfaz y el CLI pasan siempre por la fachada `ModLoaderContext` (`ModLoader.Services`).
2. **Transacción con diario** (`TransactionJournal`). Cada operación sobre el juego:
   1. bloquea (`<datos>\journal\.operation.lock`), para que no haya dos operaciones a la vez;
   2. copia antes los archivos que va a modificar y verifica la copia con SHA-256 (`BackupStore` → `<datos>\backups\<id>\`);
   3. anota cada paso en `<datos>\journal\<id>.json` antes de hacerlo;
   4. si un paso falla, deshace todo: restaura las copias y manda a la papelera lo que haya creado.

   Si el programa se cierra a mitad, la operación queda «Pending» y al arrancar se ofrece revertirla.
3. **Línea base.** La primera vez que EITOX toca `gameinfo.txt` o `addonlist.txt`, guarda una copia «original» que nunca se poda. «Restaurar originales» vuelve a ella.
4. **Escritura atómica** (`AtomicFile`): se escribe en un archivo temporal y se reemplaza el original. Nunca queda un archivo a medias.
5. **Propiedad.** `OwnershipRegistry` (`<datos>\config\ownership.json`) registra todo lo que EITOX crea en el juego. EITOX solo borra lo suyo, y siempre a la papelera.
6. **Papelera** (`TrashBin`, `<datos>\trash\`): nada se borra definitivamente sin confirmación. Desde la página Juego se puede recuperar o purgar.
7. **Juego abierto = no se escribe.** `EnsureGameClosed` rechaza cualquier cambio mientras `left4dead2.exe` está en marcha. No se cierra el juego a la fuerza.
8. **`gameinfo.txt`**: solo se añaden o quitan líneas marcadas con `// ModLoader`. Las líneas de otros programas o del usuario solo se tocan con confirmación expresa.

## 2. Mapa de operaciones por herramienta

### ModLoader (biblioteca y paquete Versus)
| Operación | Lee | Escribe | Seguridad |
|---|---|---|---|
| Analizar la biblioteca | `<juego>\addons\*.vpk`, `addons\workshop\*.vpk` y `*.jpg`, `addonlist.txt`, paks oficiales (`update`, `left4dead2_dlc*`, `left4dead2\pak01_dir.vpk`) para comparar, `<Steam>\userdata\*\ugc\550_subscriptions.vdf` | `<datos>\library\scan-cache.json`, `<datos>\cache\previews\` | Solo lectura en el juego |
| Datos del Workshop (títulos, imágenes) | Web API oficial de Steam (HTTPS) | `<datos>\cache\previews\` | Se puede desactivar (`FetchWorkshopDetails`) |
| Clasificar para Versus | Archivos dentro de cada VPK | caché de escaneo | `VersusClassifier`: solo bloquea mapas oficiales modificados y funciones de campaña |
| Crear e instalar paquete | VPK marcados | `<L4D2>\mods\pak01_dir.vpk`, `.modloader_mount.json`, `ModLoader - mods incluidos.txt`; línea `Game mods // ModLoader` en `gameinfo.txt`; `addonlist.txt` (apaga los mods empaquetados para que no carguen dos veces); `<datos>\config\versus-package.json` | Plan y resumen previos; el paquete se construye aparte (`.modloader-building`), se verifica (CRC y número de archivos) y solo entonces sustituye al anterior; límite de 4 GB |
| Sacar del paquete / desactivar | — | Lo mismo: regenera el paquete, o lo quita si queda vacío | Devuelve a `addonlist.txt` el estado que cada mod tenía antes |
| Resolver conflictos | Índices de los VPK | Nada (solo cambia el orden del plan) | Muestra solo los mods implicados; arriba = gana |
| Instalar VPK de tu equipo | El VPK elegido | `<juego>\addons\<nombre>.vpk`, `addonlist.txt` | Valida (CRC) y verifica la copia por SHA-256; no sobrescribe |
| Descargar del Workshop | Web API y `file_url` del CDN oficial | `<datos>\storage\downloads\<id>.vpk`, luego `addons\` | Comprueba tamaño, estructura y CRC |
| Desinstalar | — | Mueve el VPK local a la papelera y lo quita de `addonlist.txt` | Los mods del Workshop no se borran: se abre Steam |
| Instalar como local | VPK de menú o pantalla de carga | Copia a `<juego>\addons\<id>.vpk` (+ `.jpg`), `addonlist.txt`, `<datos>\config\local-copies.json` | Solo si **todos** sus archivos son de menú o carga (`LocalResourceClassifier`); sin duplicados; no desuscribe |
| Quitar instalación local | — | Copia → papelera; `addonlist.txt` vuelve a como estaba | — |
| Exportar el paquete | VPK del paquete | Archivo `.mlpack` donde elijas | — |

### Paquetes de mods
| Operación | Lee | Escribe | Seguridad |
|---|---|---|---|
| Guardar automáticamente al generar | — | `<datos>\profiles\<nombre>.json`, `<datos>\config\active-package.json` | Si ya existe uno con los mismos mods en el mismo orden, lo reutiliza; si no, crea uno con un nombre libre |
| Crear / editar contenido / cambiar nombre / descripción | — | `<datos>\profiles\` | Crear y renombrar nunca sobrescriben otro paquete |
| Cambiar portada | Imagen PNG o JPG (máx. 16 MB) | `<datos>\profiles\covers\<guid>.png/jpg` | La portada anterior se borra (es una copia propia) |
| Activar / cambiar de paquete | — | Igual que «Crear e instalar paquete» | Mismo motor, plan y resumen; los mods que faltan o están bloqueados se omiten y se avisa |
| Desactivar | — | Quita el paquete del juego | Los mods vuelven a cargarse como antes |
| Exportar / importar `.mlpack` | ZIP | `<datos>\storage\packs\<nombre>\` (VPK verificados), `<datos>\profiles\` | Validación previa (rutas, lista blanca, tamaños, SHA-256, CRC); importar nunca sobrescribe |
| Acceso directo | — | `Escritorio\EITOX - <nombre>.lnk` (`--activate-package "<nombre>" --launch`) | Se crea con `IShellLink`, sin scripts |
| Eliminar | — | Borra el `.json` y su portada | Con confirmación; los mods no se tocan |

### Herramientas
| Herramienta | Escribe | Seguridad |
|---|---|---|
| Autoexec (presets) | Bloque `preset` en `<juego>\cfg\autoexec.cfg`; presets en `<datos>\config\autoexec\` | Bloques delimitados `// >>> ModLoader:<sección>` … `// <<< ModLoader:<sección>`; las líneas del usuario no se tocan; transacción |
| Mira | Bloque `crosshair` (`crosshair`, `cl_crosshair_*`) | Solo variables del menú de opciones, con rangos |
| Cámara | Bloque `camera` (`bind "<tecla>" "thirdpersonshoulder"`) | Avisa si la tecla ya está usada en `config.cfg` o en tus propias líneas |
| Visual | Bloque `visual` (`fps_max`, `cl_showfps`, `net_graph`, `mat_monitorgamma`) | Rangos del menú del juego |
| Sprays | `<juego>\materials\vgui\logos\custom\<nombre>.vtf/.vmt`, `…\logos\UI\<nombre>.vmt` y copia en `<juego>\sprays\<nombre>.vtf`; opcionalmente `cl_logofile` en `autoexec.cfg`; `<datos>\config\sprays.json` | Conversión propia a VTF (DXT1/DXT5, ≤ 512 KB); solo reemplaza sprays propios sin cambios; quitar (también ajenos, con confirmación) = papelera |

### Juego
| Operación | Escribe | Seguridad |
|---|---|---|
| Cambiar o detectar la carpeta | `<datos>\config\settings.json` | Confirmación al cambiarla |
| Quitar ruta de carga | `gameinfo.txt`, `<L4D2>\mods\` (solo archivos propios) | Transacción |
| Restaurar originales | `gameinfo.txt` y `addonlist.txt` desde la línea base | Confirmación |
| Restaurar un respaldo | Los archivos de ese respaldo | Confirmación; antes guarda el estado actual |
| Papelera: recuperar / eliminar definitivamente | Restaura en su ruta / borra | No sobrescribe; borrar pide confirmación |
| Jugar / abrir carpeta | — | `steam://rungameid/550`, Explorador |

### Diagnóstico
Lee `gameinfo.txt`, `addonlist.txt`, los VPK, `<juego>\console.log` y los volcados `*.mdmp`. Detecta:
- rutas de carga rotas o repetidas, y restos de versiones anteriores;
- marcas del paquete perdidas;
- modelos rechazados en servidores seguros (H14);
- visión de infectado desactivada por otro programa (H15);
- entradas huérfanas de `addonlist.txt`, VPK dañados o duplicados;
- juego abierto, falta de permisos o de espacio, y cierres del juego.

Cada reparación es reversible y las delicadas piden confirmación.

### Actividad
Solo lee el registro en memoria. El registro completo está en `<datos>\logs\modloader-AAAAMMDD.jsonl`.

### CLI (`modloader-cli`)
- `detect`, `library`, `diagnose` e `inspect <vpk> [--crc]`: solo lectura.
- `download <id|enlace>`: descarga y verifica, pero no instala.
- `versus [--activate-enabled|--activate-compatible|--deactivate]`: usa el mismo motor que la app.

## 3. Archivos que toca, por ubicación
| Ubicación | Archivos | Lee | Escribe | Mueve | Respalda |
|---|---|:-:|:-:|:-:|:-:|
| `<juego>` | `gameinfo.txt` | ✔ | ✔ (solo líneas `// ModLoader`) | | ✔ (+ línea base) |
| `<juego>` | `addonlist.txt` | ✔ | ✔ | | ✔ (+ línea base) |
| `<juego>\addons\` | `*.vpk`, `*.jpg` | ✔ | ✔ (instalar, copia local) | ✔ (a la papelera) | — (la papelera es reversible) |
| `<juego>\addons\workshop\` | `*.vpk`, `*.jpg` | ✔ | ✘ (Steam los gestiona) | ✘ | — |
| `<L4D2>\mods\` | `pak01_dir.vpk`, `.modloader_mount.json`, `ModLoader - mods incluidos.txt` | ✔ | ✔ | — | ✘ el pak (se regenera desde los mods); ✔ `gameinfo.txt` y `addonlist.txt` |
| `<juego>\cfg\` | `autoexec.cfg` | ✔ | ✔ (bloques propios) | | ✔ |
| `<juego>\cfg\` | `config.cfg` | ✔ (conflictos de teclas) | ✘ | | |
| `<juego>\materials\vgui\logos\custom\`, `…\UI\` y `<juego>\sprays\` | sprays `.vtf`/`.vmt` | ✔ | ✔ | ✔ (a la papelera) | ✔ |
| `<juego>` | `console.log`, `*.mdmp`, paks oficiales | ✔ | ✘ | | |
| `<Steam>` | `libraryfolders.vdf`, `appmanifest_550.acf`, `550_subscriptions.vdf` | ✔ | ✘ | | |
| Registro de Windows | `HKCU\Software\Valve\Steam\SteamPath` | ✔ | ✘ | | |
| `<datos>` | config, library, profiles, backups, journal, trash, cache, logs, storage | ✔ | ✔ | | |
| Escritorio | `EITOX - <paquete>.lnk` | | ✔ (a petición) | | |

## 4. Flujos principales

**Instalar un mod** (`PlanInstall` → `Install`)
1. Valida el VPK (CRC), comprueba el espacio y si ya existe (no sobrescribe), y busca conflictos con los mods activos.
2. Transacción: copia a `.modloader.part`, compara el SHA-256 con el origen, renombra a `addons\<nombre>.vpk` y lo activa en `addonlist.txt`.
3. Registra la propiedad.

**Generar `pak01_dir.vpk`** (`PlanVersus` → resumen → `ApplyVersusPlan` → `Mount`)
1. Plan sin escribir nada: lo que ya estaba más lo marcado, menos lo quitado; excluye lo bloqueado y las copias idénticas, y ordena por la prioridad elegida.
2. Calcula conflictos (los archivos idénticos no cuentan) y posibles mezclas de modelos.
3. Si hay conflictos, abre la ventana de conflictos; después muestra el resumen.
4. Transacción:
   1. aparta a la papelera la carpeta `mods` de otro programa;
   2. fusiona los VPK en `pak01_dir.vpk.modloader-building` (`VpkMerger`: el primero de la lista gana cada archivo repetido);
   3. valida el resultado y lo pone en su sitio;
   4. ajusta `addonlist.txt`;
   5. escribe el marcador y la lista legible;
   6. añade `Game mods // ModLoader` como primera línea de `SearchPaths`.
5. Guarda el registro del paquete y lo guarda también en «Paquetes de mods».

**Editar `gameinfo.txt`** (`GameInfoEditor`): analiza las líneas `SearchPaths` y las clasifica como Valve (H8), ModLoader (`// ModLoader`) o ajenas. Inserta `Game\t\t\t\tmods\t// ModLoader` al principio. Para quitar, solo elimina las líneas marcadas. El resto del archivo se conserva byte a byte. Ejemplo: `docs/examples/gameinfo.*.txt`.

**Detectar conflictos** (`ConflictDetector.Analyze`): compara el índice de cada VPK (ruta, CRC y tamaño).
- Los archivos idénticos son inofensivos.
- Los archivos con contenido distinto son conflictos, agrupados por mods implicados y con su consecuencia según el tipo (modelo, textura, sonido, interfaz, script).
- Piezas de un mismo modelo que vienen de mods distintos se marcan como posible conflicto (H19).

**Crear y exportar `.mlpack`**: los paquetes se guardan como `<datos>\profiles\<nombre>.json`. Al exportar se crea un ZIP con `modloader.json`, el formato v1 (`PackManifest`):
- con «Completo», incluye además `mods/<archivo>.vpk` con su SHA-256;
- si el paquete tiene portada, incluye `preview.png/jpg`.

Ejemplo: `docs/examples/ejemplo.mlpack` y `ejemplo.mlpack.modloader.json`.

**Cambiar entre local y paquete**
- **De paquete a local** (solo mods de menú o pantalla de carga):
  - si el mod está en el paquete, antes hay que sacarlo;
  - un mod del Workshop se copia verificado a `addons\` y su entrada del Workshop se apaga;
  - un mod que ya es local solo se activa.

  Mientras esté así, `VersusCompatible` es falso y no entra en ningún paquete.
- **De local a paquete**: «Quitar instalación local» (la copia va a la papelera y el Workshop vuelve a su estado). Después ya se puede marcar.
- **Un mod local corriente**: al empaquetarlo se apaga en `addonlist.txt`, sin mover el archivo, y al sacarlo recupera su estado.

## 5. Qué no hace EITOX
- No borra definitivamente nada sin confirmación, ni toca archivos que no creó.
- No cierra el juego a la fuerza ni escribe con el juego abierto.
- No desuscribe ni borra contenido del Workshop. No descarga por intermediarios: solo usa la API y el CDN oficiales de Steam.
- No envía telemetría ni estadísticas. Solo se conecta a la Web API de Steam para títulos, imágenes y descargas.
- No modifica `config.cfg`, `video.txt` ni las LUT de visión de infectado. Si otro programa las desactivó, solo lo avisa y las restaura con confirmación.
- No decide qué es «justo»: solo bloquea lo que técnicamente no funciona en el paquete Versus. Tampoco añade funciones que den ventaja.
- No se actualiza solo ni ejecuta scripts de PowerShell o VBS.

## 6. Tabla de acciones y cómo deshacerlas
| Acción | Archivos afectados | Riesgo | Cómo se revierte |
|---|---|---|---|
| Crear, activar o cambiar paquete | `<L4D2>\mods\*`, `gameinfo.txt`, `addonlist.txt` | Medio: modelos rotos en servidores seguros (H14); paquete grande | Desactivar el paquete o «Quitar ruta de carga»; «Restaurar originales» |
| Sacar del paquete | Ídem | Bajo | Volver a añadirlo |
| Instalar VPK | `addons\<nombre>.vpk`, `addonlist.txt` | Bajo | Desinstalar (papelera) |
| Desinstalar | VPK → papelera, `addonlist.txt` | Bajo | Juego › Papelera › Recuperar |
| Instalar como local | Copia en `addons\`, `addonlist.txt` | Bajo | «Quitar instalación local» |
| Activar / desactivar en `addonlist.txt` | `addonlist.txt` | Bajo | Juego › Respaldos, o «Restaurar originales» |
| Mira, cámara, visual, presets | Bloques en `autoexec.cfg` | Bajo | «Quitar» del bloque (las líneas del usuario se conservan) |
| Instalar spray | `materials\vgui\logos\custom\`, `…\UI\`, `sprays\`, `cl_logofile` | Bajo | Quitar spray (papelera) |
| Reparaciones del diagnóstico | Según el problema (`gameinfo.txt`, `addonlist.txt`, LUT) | Medio | Respaldo previo automático; Juego › Respaldos |
| Restaurar originales | `gameinfo.txt`, `addonlist.txt` | Bajo | El estado previo también queda respaldado |
| Eliminar de la papelera | Archivo de la papelera | **Irreversible** | — (pide confirmación) |
| Eliminar paquete guardado | `<datos>\profiles\<nombre>.json` y portada | Bajo, no afecta al juego | Se puede volver a crear; si se exportó, importar el `.mlpack` |
| Operación interrumpida | Lo que tocara | Bajo | Al arrancar se ofrece revertirla (`journal`) |
