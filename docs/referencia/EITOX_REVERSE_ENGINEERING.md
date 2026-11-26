# EITOX — Trazabilidad de la ingeniería inversa (DCE Mods Loader)

> Referencia escrita para la 0.5.0. Lo que cambió después está en [CHANGELOG.md](../../CHANGELOG.md); el estado actual, en [ESTADO.md](../../ESTADO.md).

De dónde salió cada decisión de EITOX, qué se obtuvo del programa de referencia, cómo se implementó y en qué se parece o se diferencia.

**Regla de origen (ADR 0001):** EITOX es una implementación independiente. No reutiliza código, recursos ni textos del original. El original solo se estudió para entender qué hace y qué archivos del juego toca.

**Dónde está el material:** en `reference/DCE/` dentro de la carpeta del repositorio. Está **fuera de git** (`.gitignore`) porque contiene binarios de terceros.

## 1. Programa de referencia
| Dato | Valor | Fuente |
|---|---|---|
| Nombre | DCE Mods Loader [Versus] (Left 4 Dead 2) | Recursos del instalador |
| Autor | DCE STUDIOS | Recursos del instalador |
| Versión del instalador | 2.3.3 | `reference/DCE/instalador-original/DCE_Mods_Loader_Setup.exe` (SHA-256 `f1a73228…bdd95`) |
| Versión del ejecutable analizado | 2.3.4 (`updater.APP_VERSION`) | `DCE_Mod_Loader_L4D2.exe` (SHA-256 `e402047c…f699afa1`), copia de la instalación |
| Tecnología | Python 3.11 empaquetado con PyInstaller (onefile); interfaz Flet + Flutter; Inno Setup | Informe, §1–2 |
| Ejemplo de paquete propio | `reference/DCE/ejemplos/DCE MODPACK VERSUS SIMPLE.dcepack` (13 addons) | Archivo del usuario |

La diferencia entre 2.3.3 y 2.3.4 sugiere que el programa se actualizó solo después de instalarse; no está comprobado. El nombre «DSE» que aparecía en la tarea era una errata: el único original es DCE.

## 2. Qué registros se obtuvieron
Todo el análisis del original fue **estático**. El original nunca se ejecutó: no hubo análisis dinámico, ni volcados ni análisis de memoria.

| Registro | Ubicación (en `reference/DCE/analisis/`) | Contenido |
|---|---|---|
| Informe técnico | `INFORME_TECNICO.md` (48 KB, 31/10/2026) | Arquitectura, módulos, flujos, archivos modificados, algoritmos, riesgos, recomendaciones. Cada afirmación está marcada como Hecho, Inferencia o Desconocido |
| Evidencias REA | `trabajo/rea_evidence_bundle.json` (28 registros), `rea_extract_artifact_evidence.json` | Importaciones PE, firma, contenedor PyInstaller, inventario de objetos de código `.pyc` |
| Inventario por módulo | `trabajo/inventario/<módulo>.{functions,names,strings}.txt` (11 módulos) | Nombres de funciones, nombres referenciados y cadenas de `l4d2_core`, `main`, `l4d2_sprays`, etc. |
| Contenido extraído | `trabajo/extraido/` (2.329 archivos, 178 MB, 1.306 `.pyc`) | Miembros del contenedor PyInstaller |
| Huellas | `trabajo/sha256_originales.txt`, `sha256_modulos_extraidos.txt` | Para comprobar que no se alteró nada |
| Copia de la instalación | `copia_originales/` | Ejecutable, desinstalador, iconos, LUT de visión de infectado |

**Comprobaciones hechas por EITOX en el juego** (`docs/hallazgos.md`; registros en `reference/pruebas-juego/`):

| Hallazgo | Qué se comprobó |
|---|---|
| **H9** | La carpeta del paquete del original está en `<L4D2>\mods\` (no en `left4dead2\mods\` como infería el informe, §6.2) y contiene un `pak01_dir.vpk` de 2 GB. Listado real, solo lectura |
| **H7, H10** | El `gameinfo.txt` real tenía `Game mods` sin marca (resto del original) y `Game preset-a867a4` roto |
| **H12** | Con `Game mods` primero, `path` lo lista como primera ruta `GAME` y el motor carga materiales y modelos del paquete en `map c1m1_hotel versus` (`console_prueba_versus_2026-11-01.log`) |
| **H14** | En partidas seguras (sin `-insecure`) el juego conserva el `.mdl` original de algunas armas y usa el `.vvd` del mod: «Error Vertex File… checksum». Registros `console_prueba_v0.2_{seguro,insecure}.log` |
| **H15, H16** | LUT de visión renombradas y marcas del paquete borradas por herramientas ajenas |
| **Ejemplo `.dcepack`** | El ZIP contiene `manifest.json` (claves `format`, `version`, `name`, `author`, `description`, `is_persistent`, `game_mode`, `linked_cfg`, `addons`, `created_at`) e `icon.png`. Esto amplía la lista inferida en el informe (§8.8) |

**Datos sensibles:** el inventario de `telemetry` del original contiene en claro un token de webhook de Discord. No se copia a ningún documento ni a git.

## 3. Cómo se implementó en EITOX
| Mecanismo del original (función) | Implementación en EITOX | Archivo |
|---|---|---|
| `find_l4d2`: ruta personalizada → `L4D2_DIR` → registro → `libraryfolders.vdf` → barrido de discos | Mismo orden, sin barrido de discos; parser VDF real | `src/ModLoader.Steam/GameLocator.cs`, `SteamLocator.cs` |
| `list_addons`, `is_vpk_complete`, lectura de `addoninfo` | Escáner con caché; lector VPK v1/v2 según la especificación pública; validación con CRC | `ModLoader.Library/LibraryScanner.cs`, `ModLoader.Vpk/VpkArchive.cs`, `VpkValidator.cs`, `AddonInfo.cs` |
| `merge_vpks_to_single_pak` (gana el primero; CRC recalculado; VPK de un solo archivo; `.tmp` y renombrado) | `VpkMerger` + `VpkWriter`: misma regla, con verificación posterior (CRC y número de archivos) antes de sustituir; límite de 4 GB | `ModLoader.Vpk/VpkMerger.cs`, `VpkWriter.cs`; `ModLoader.Install/InstallEngine.cs` (`Mount`) |
| `enable` / `disable` / `restore` (carpeta `mods`, línea `Game mods`, `addonlist.txt` en bloque) | `PlanVersus` → `ApplyVersusPlan` → `Mount` / `Unmount`; `RestoreOriginals` | `ModLoader.Install/InstallEngine.cs`, `VersusPlanner.cs` |
| Inyección en `gameinfo.txt` (regex de líneas propias, borra lo que no es Valve o DCE) | `GameInfoEditor`: añade y quita solo líneas marcadas `// ModLoader`; clasifica Valve, propias y ajenas | `ModLoader.Install/GameInfoEditor.cs` |
| `find_addon_conflicts` (rutas repetidas, con lista de rutas ignoradas) | `ConflictDetector.Analyze`: compara CRC y tamaño (los archivos idénticos no son conflicto) y detecta mezclas de modelos | `ModLoader.Library/ConflictDetector.cs` |
| Aviso de VScript | `VersusClassifier`: clasifica por contenido real (VScript, scripts de armas frente a los oficiales, misiones, mapas oficiales reemplazados, LUT, sonidos en silencio) | `ModLoader.Library/VersusClassifier.cs` |
| Modpacks, `.dcepack`, `--launch-modpack` | «Paquetes de mods» con formato propio `.mlpack`; `--activate-package` | `ModLoader.Modpacks/*`; `ModLoader.App/App.xaml.cs` |
| `scan_mod_security` | `PackArchive.Validate` (rutas, lista blanca, tamaños, SHA-256, CRC) | `ModLoader.Modpacks/PackArchive.cs` |
| Autoexec con bloques `// == DCE … BEGIN/END ==` | `CfgDocument` con bloques `// >>> ModLoader:<sección>` … `// <<< ModLoader:<sección>` | `ModLoader.Config/CfgDocument.cs`, `ConfigManager.cs` |
| Mira, tercera persona | `ToolCvars` (cvars del menú con rangos), `CameraBinds` (`thirdpersonshoulder`) | `ModLoader.Config/Cvars.cs` |
| Compresor DXT1/DXT5 y VTF de los sprays | Implementación propia de DXT y VTF 7.2 | `ModLoader.Sprays/*` |
| `crash_analyzer` y `collect_health_snapshot` | `DiagnosticsService` (`console.log`, `*.mdmp`, `gameinfo`, huérfanos, espacio, permisos) | `ModLoader.Diagnostics/DiagnosticsService.cs` |
| `l4d2_running` | `GameProcessMonitor` | `ModLoader.Install/GameProcessMonitor.cs` |
| Descarga «Ghost» por `steamworkshop.download` | Web API oficial + `file_url` HTTPS + verificación | `ModLoader.Library/WorkshopClient.cs`, `ModLoader.Install/WorkshopDownloader.cs` |
| Accesos directos por PowerShell `-EncodedCommand` / `.vbs` | `IShellLink` (COM), sin scripts | `ModLoader.App/Infrastructure/UiServices.cs` (`ShortcutService`) |

## 4. ¿Lo replica al pie de la letra?
**No, a propósito.** Replica exactamente el mecanismo que hace que los mods funcionen en Versus y se separa del original en seguridad y en las funciones excluidas.

### Igual que el original (comprobado)
- Ubicación y forma del paquete: `<L4D2>\mods\pak01_dir.vpk`, montado con **una sola** línea `Game mods` al principio de `SearchPaths` (H9, H12).
- Regla de colisiones: el primer VPK de la lista gana cada archivo repetido.
- VPK de un solo archivo con CRC recalculado y escritura en temporal y renombrado.
- Los mods empaquetados se apagan en `addonlist.txt` para que no carguen dos veces.
- No se escribe con el juego abierto, y la detección del juego sigue el mismo orden.
- Activación sin ventana desde un acceso directo, y lanzamiento del juego con `steam://rungameid/550`.
- Adopta el estado que deja el original: reconoce su `Game mods` sin marca y aparta a la papelera sus archivos de la carpeta `mods` (`pak01_dir.vpk`, `.l4d2_mod_loader_managed`, `active_mods.json`).

### Diferente, con el motivo
| Aspecto | Original | EITOX | Motivo |
|---|---|---|---|
| Carpeta `mods` | Oculta | Visible | Más fácil de revisar; ocultarla no aporta nada |
| Líneas ajenas de `gameinfo.txt` | Las borra solo (`clean_legacy_modifications`) | Solo las avisa; quitarlas pide confirmación | No tocar lo de otros |
| Respaldo | `gameinfo.txt.bak` una vez | Respaldo verificado por SHA-256 en cada operación, línea base permanente y diario de transacciones con recuperación | Reversión fiable |
| Verificación del paquete | No consta | CRC y número de archivos antes de sustituir; límite de 4 GB (desplazamientos de 32 bits del VPK v1) | No dejar nunca un paquete roto |
| Conflictos | Por ruta, con rutas ignoradas | Por contenido (CRC y tamaño); los idénticos no cuentan; mezclas de modelos (H19); prioridad elegible y arrastrable | Menos falsos conflictos |
| Qué entra en el paquete | Avisa de VScript | Clasifica por función técnica; bloquea solo mapas oficiales modificados y funciones de campaña; el resto entra con advertencia | Decisión del usuario (H20) |
| Ocultar addons | Renombra a `.dce_hidden` | Apaga en `addonlist.txt`; el archivo no se toca | No renombrar archivos de Steam |
| Formato de paquete | `.dcepack` (`manifest.json` + `icon.png` + `vpks/`) | `.mlpack` (`modloader.json` v1 + `preview.*` + `mods/` con SHA-256) | Formato propio; **no son compatibles** y EITOX no importa `.dcepack` |
| Almacén de paquetes | Copias o enlaces físicos | Copias verificadas al importar | Más sencillo; sin enlaces |
| Descargas | Intermediario HTTP | Solo la API y el CDN oficiales de Steam por HTTPS | Seguridad |
| Mods de menú como local | No consta | Propio de EITOX (H21) | Petición del usuario |

### Excluido a propósito (no se implementa)
Visión de infectado (quitarla), telemetría a Discord, Discord Rich Presence, actualizador, cierre forzado del juego, bandeja del sistema, IPC por TCP, colores de siluetas (glows), «Dark Fix» (`video.txt`), edición de `config.cfg`, sprays desde vídeo (ffmpeg) y buscador del Workshop por scraping. El detalle está en `docs/paridad.md` (⛔ y ⏸).

## 5. Archivos clave de esta lógica
- `src/ModLoader.Install/InstallEngine.cs`: paquete Versus, montaje, desmontaje, instalación local.
- `src/ModLoader.Install/VersusPlanner.cs`: plan, exclusiones, prioridad, grupos de conflicto.
- `src/ModLoader.Install/GameInfoEditor.cs`: `gameinfo.txt`.
- `src/ModLoader.Vpk/VpkArchive.cs`, `VpkMerger.cs`, `VpkWriter.cs`, `VpkValidator.cs`: formato VPK.
- `src/ModLoader.Library/VersusClassifier.cs`, `ConflictDetector.cs`, `LocalResourceClassifier.cs`: clasificación y conflictos.
- Pruebas que fijan el comportamiento: `tests/ModLoader.Tests/Install/VersusScenarioTests.cs`, `InstallTests.cs` (incluye el estado que deja el original), `Vpk/VpkTests.cs`.

## 6. Pendiente de verificar en el original
- Todo lo marcado como **[D]** en el informe (§10.2): el orden exacto de las operaciones, el contenido de `VALVE_STANDARD_SEARCHPATHS`, `DANGEROUS_EXTENSIONS` y `_VISION_FILES`, y los argumentos de `close_l4d2`. Requiere análisis dinámico en una máquina virtual aislada, que **no se ha hecho**.
- Si el original carga en Versus contenido que EITOX bloquea (mapas modificados, VScript), y cómo responde en servidores dedicados con `sv_pure` o `sv_consistency` (D1/D2 en `docs/hallazgos.md`).
- Por qué hay diferencia de versión entre el instalador (2.3.3) y el ejecutable (2.3.4).
- Los límites reales de los sprays (D3) y las variables de mira y viewmodel aceptadas sin `sv_cheats` (D5). Son desconocidos del juego, no del original.
