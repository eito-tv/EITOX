# Contexto de EITOX para otro asistente

Documento autocontenido. Si solo lees uno, lee este. Versión del código: **0.5.0** (`main` en `github.com/eito-tv/EITOX`). Está escrito para trabajar en la interfaz y en la lógica sin romper nada.

Más detalle en: `docs/EITOX_HANDOFF.md`, `docs/EITOX_BEHAVIOR.md` y `docs/EITOX_REVERSE_ENGINEERING.md`. Reglas del equipo en `AGENTES.md` y `docs-proyecto/FLUJO_TRABAJO.md` (obligatorias).

---

## 1. Origen e ingeniería inversa (DCE)

**Qué es el original.** *DCE Mods Loader [Versus]* de DCE STUDIOS (instalador 2.3.3, ejecutable analizado 2.3.4). Es una app de escritorio para Left 4 Dead 2 hecha en Python 3.11, empaquetada con PyInstaller y con interfaz Flet/Flutter. «DSE» era una errata; el único original es DCE.

Su función principal es hacer que los mods se carguen en el modo **Versus**, donde el juego no aplica el sistema normal de addons:
1. fusiona los VPK elegidos en un solo `pak01_dir.vpk`;
2. lo pone en la carpeta `<raíz del juego>\mods\`;
3. añade una línea `Game mods` en `SearchPaths` de `left4dead2\gameinfo.txt`.

Además trae:
- modpacks (`.dcepack`) y accesos directos;
- descarga del Workshop por un intermediario;
- autoexec por bloques, mira, tercera persona, glows y sprays (incluso desde vídeo);
- «quitar visión de infectado» (renombra LUT), «Dark Fix» (`video.txt`);
- telemetría a un webhook de Discord, Discord Rich Presence, actualizador sin verificación y cierre forzado del juego.

**Qué se extrajo para crear EITOX.** Solo análisis **estático**: el original nunca se ejecutó y no hubo volcados ni análisis de memoria. Se usó la herramienta REA:
- inventario del contenedor PyInstaller (2.329 archivos);
- por cada módulo `.pyc`, nombres de funciones, nombres referenciados y cadenas;
- importaciones PE, firma y hashes SHA-256 de todo;
- un informe técnico de 48 KB que marca cada afirmación como Hecho, Inferencia o Desconocido.

Después, EITOX lo comprobó en el juego real (`docs/hallazgos.md`):
- **H9**: la carpeta está en la raíz, no en `left4dead2\`;
- **H12**: el juego carga el paquete en `map … versus`;
- **H14**: en partidas seguras algunos modelos de armas se ven rotos.

Todo ese material está en `reference/DCE/`, **fuera de git**: contiene binarios de terceros y un token del original que nunca se copia.

**Qué replica EITOX al pie de la letra** (comprobado):
- la ubicación y la forma del paquete: `<L4D2>\mods\pak01_dir.vpk` montado con **una sola** línea `Game mods` como **primera** entrada de `SearchPaths`;
- la regla de colisiones: el **primer** VPK de la lista gana cada archivo repetido;
- un VPK de un solo archivo con CRC recalculado, escrito en temporal y renombrado;
- los mods empaquetados se apagan en `addonlist.txt` para que no carguen dos veces;
- no escribe con el juego abierto;
- el orden de detección del juego (ruta propia → `L4D2_DIR` → registro de Steam → `libraryfolders.vdf`);
- la activación sin ventana desde un acceso directo y `steam://rungameid/550`;
- adopta el estado que deja DCE: reconoce su `Game mods` sin marca y aparta a la papelera sus archivos.

**En qué se diferencia a propósito**
| Tema | DCE | EITOX |
|---|---|---|
| Seguridad | `gameinfo.txt.bak` una vez | Respaldo verificado con SHA-256 en cada operación, línea base permanente, diario de transacciones con recuperación, papelera propia |
| `gameinfo.txt` | Borra solo las líneas ajenas | Solo añade o quita líneas marcadas `// ModLoader`; las ajenas se avisan y se quitan con confirmación |
| Paquete | Sin verificación | Se construye aparte, se valida (CRC y número de archivos) y solo entonces sustituye al anterior; límite de 4 GB |
| Carpeta `mods` | Oculta | Visible |
| Conflictos | Por ruta | Por contenido (CRC y tamaño): los idénticos no cuentan; prioridad elegible y arrastrable |
| Qué se puede empaquetar | Solo avisa de VScript | Clasificación técnica: bloquea solo mapas oficiales modificados y funciones de campaña; el resto, con advertencia |
| Ocultar addons | Renombra a `.dce_hidden` | Los apaga en `addonlist.txt`, sin tocar el archivo |
| Formato de paquete | `.dcepack` | `.mlpack` propio (`modloader.json` v1 + SHA-256 por VPK). **No son compatibles** |
| Descargas | Intermediario HTTP | Solo la API y el CDN oficiales de Steam por HTTPS |
| Excluido | — | Visión de infectado, telemetría, Rich Presence, actualizador, cierre forzado, glows, Dark Fix, edición de `config.cfg` |

---

## 2. Identidad de EITOX

**Qué es.** Una *Gaming Suite* para Left 4 Dead 2 de la marca personal **Eito**; el programa se llama **EITOX**. Su núcleo es el **ModLoader**. Además tiene «Paquetes de mods», herramientas (autoexec, mira, cámara, visual, sprays), Juego (respaldos, papelera, restaurar), Diagnóstico y Actividad.

**Para quién.** Para principiantes que quieren que «funcione sin romper nada» y para jugadores competitivos que quieren control: prioridades, conflictos, detalles del análisis y paquetes por situación.

**Filosofía:**
- lenguaje sencillo y avisos cortos, con detalle técnico a un clic;
- **nunca** bloquea un mod por «injusto»: solo lo que técnicamente no tiene sentido en Versus;
- todo cambio es reversible y pide confirmación si es delicado.

**Estado v0.5.0** (✅ funciona y probado · 🟡 funciona, falta probarlo en el juego o a mano · 🔴 falta)
| Área | Estado |
|---|---|
| Biblioteca: Workshop y locales, búsqueda, categorías, filtros, favoritos, lista y cuadrícula | ✅ (cuadrícula 🟡 a mano) |
| Clasificación Versus por contenido; conflictos con prioridad arrastrable | ✅ (arrastre 🟡 a mano) |
| Paquete Versus `pak01_dir.vpk` | ✅ en local (H12); 🟡 en servidores con `sv_pure` (D1/D2) |
| Paquetes de mods: crear, activar, cambiar, editar, portada, exportar, acceso directo, eliminar | ✅ motor en sandbox; 🟡 botones a mano |
| Mods locales inteligentes (menú y pantallas de carga) | ✅ / 🟡 en Versus online (D6) |
| Avisos propios (sin `MessageBox`) | ✅ |
| Herramientas, Juego, Diagnóstico, CLI | ✅ (efectos de las variables del juego 🟡, D3/D5) |
| HUD, Optimización, presets Casual/FPS/Competitivo, «Limpiar caché» | 🔴 (aparecen como «Próximamente») |
| Viewmodel, glows, sprays de vídeo, actualizador | 🔴 aplazados |
| Instalador 0.5.0 | Generado en local, **sin publicar** |

---

## 3. Arquitectura del proyecto

Raíz: la raíz del repo (donde está `ModLoader.sln`). Solución `ModLoader.sln` con 15 proyectos .NET 10 (la app usa `net10.0-windows`).

```
src/ModLoader.App   (WPF)            src/ModLoader.Cli  (modloader-cli)
          └────────────┬───────────────────────┘
          src/ModLoader.Services   ← FACHADA: ModLoaderContext (+ GameServices,
                       │              ModPresentation, PackageGuide)
 ┌────────┬────────┬───┴─────┬────────┬────────┬────────────┐
 Install  Library  Modpacks  Config   Sprays   Diagnostics      ← MOTOR (sin interfaz)
 └────────┴──── Vpk · Steam · Backup · Logging · Core
```
- **Motor:** `src/ModLoader.Core`, `.Logging`, `.Vpk`, `.Steam`, `.Backup`, `.Library`, `.Install`, `.Modpacks`, `.Config`, `.Sprays` y `.Diagnostics`. No tiene dependencias gráficas.
  - **Solo** `Install` (`InstallEngine`), `Config` (`ConfigManager`) y `Sprays` (`SprayInstaller`) escriben en el juego, siempre dentro de una transacción.
- **Fachada:** `src/ModLoader.Services/ModLoaderContext.cs`.
  - Construye todos los servicios. `GameServices` (`Engine`, `Packages`, `Activator`, `Config`, `Sprays`, `Diagnostics`) existe solo si se encontró el juego.
  - `LoadLibraryAsync()` escanea, enlaza las copias locales, marca los mods empaquetados y añade los datos del Workshop.
- **Interfaz:** `src/ModLoader.App/`.
- **CLI:** `src/ModLoader.Cli/Program.cs`. Comandos `detect`, `library`, `diagnose`, `inspect`, `download` y `versus`.
- **Pruebas:** `tests/ModLoader.Tests` (xUnit).
- **Matices de capas:** algunos ViewModels usan tipos del motor (`InstallEngine`, `VersusPlanner`, `PackArchive`) a través de `Services`, y el CLI referencia el motor directamente.

---

## 4. Anatomía de la interfaz actual

**Tecnología:** WPF (.NET 10), MVVM con **CommunityToolkit.Mvvm 8.4.0** (`[ObservableProperty]`, `[RelayCommand]`). No hay frameworks visuales de terceros. Fuentes del sistema: Segoe UI Variable y Segoe Fluent Icons.

**Estructura:**
- `App.xaml` combina los diccionarios de recursos `Themes/Theme.xaml`, `Themes/Logo.xaml`, `Views/Pages.xaml`, `Views/HomePage.xaml` y `Views/LibraryPage.xaml`.
- `MainWindow.xaml` es la barra lateral más un `ContentControl` enlazado a `Current`. Cada página es un **ViewModel** con su `DataTemplate` (por tipo) en esos diccionarios.
- `ViewModels/Shell.cs` contiene:
  - `AppState`: biblioteca compartida, `ReloadLibraryAsync` y el evento `LibraryReloaded`;
  - `PageViewModel`: `RunAsync`, que pone en ocupado y convierte errores en avisos;
  - `MainViewModel`: navegación.
- **Diálogos:** siempre por `IDialogService` (`Infrastructure/UiServices.cs`): `Confirm`, `Info`, `ShowError`, `Choose`, `Prompt`, `ResolveConflicts`, `ConfirmPackage`, `EditPackage`, más los selectores de archivo.

**Rutas exactas**
| Pieza | Archivo |
|---|---|
| Ventana principal | `src/ModLoader.App/MainWindow.xaml` (+ `.xaml.cs`) |
| Recursos globales (colores, estilos, botones, filas, chips) | `src/ModLoader.App/Themes/Theme.xaml`; unión de diccionarios en `src/ModLoader.App/App.xaml` |
| Logo y banner | `src/ModLoader.App/Themes/Logo.xaml`, `src/ModLoader.App/Assets/` (`eito-rgb.png`, `eito-white.png`, `banner-eitox.png`: pixel art propio, ver `docs/banner-propuestas/LEEME.md`) |
| **Vista del ModLoader** | `src/ModLoader.App/Views/LibraryPage.xaml` + `src/ModLoader.App/ViewModels/LibraryViewModel.cs` (incluye `ModItemViewModel`) |
| Paquetes de mods | Plantilla en `Views/Pages.xaml`; `ViewModels/PackagesViewModel.cs`, `PackageEditorViewModel.cs`, `Views/PackageEditorWindow.xaml` |
| Conflictos | `Views/ConflictsWindow.xaml`, `ViewModels/ConflictResolutionViewModel.cs` |
| Resumen antes de crear el paquete | `Views/PackageSummaryWindow.xaml` |
| Avisos propios | `Views/EitoxDialog.xaml(.cs)` |
| Inicio | `Views/HomePage.xaml`, `ViewModels/HomeViewModel.cs` |
| Herramientas, Juego, Diagnóstico, Actividad | `Views/Pages.xaml`, `ViewModels/ToolsViewModel.cs`, `GameViewModel.cs` |
| Arrastrar para ordenar, menús desplegables | `Infrastructure/ListReorder.cs`, `Infrastructure/DropDown.cs` |
| Textos de estado y explicaciones (con pruebas) | `src/ModLoader.Services/ModPresentation.cs`, `PackageGuide.cs` |

**Paleta** (`Theme.xaml`):
- fondos `#0A0F1E`, `#10182F`, `#16203D` y `#1E2A4D`; borde `#24325A`;
- texto `#EAF0FF` y `#95A3C7`;
- cian `#22D3EE`; violeta `#A855F7`; degradado neón `#7C3AED → #C026D3`;
- estados: verde `#34D399`, ámbar `#FBBF24`, rojo `#F87171`, naranja `#FB923C`, azul `#60A5FA`.

**Problemas visuales actuales** (observados en capturas del sandbox)
- **Saturación:** el neón violeta se usa a la vez en la navegación, «Jugar», las casillas, las filas marcadas, el botón principal y las insignias. Con varios mods marcados, todo brilla y se pierde la jerarquía: no queda claro cuál es la acción principal.
- **Densidad de la página ModLoader:** cabecera con banner, 5 tarjetas de estadísticas, buscador y 3 desplegables, lista y detalle a 1400 px. El panel de detalle queda corto y hay que desplazarse para ver «Qué modifica».
- **Barra del paquete:** con poco ancho, las píldoras compiten con 3 botones; a menos de 1400 px la información se recorta.
- **Distintivos:** se acumulan en las filas («Versus ✓», «Con advertencias», «Silencia sonidos», «Conflicto», «Puede instalarse como local»…) y alargan cada fila.
- **Coherencia:** el desplegable de compatibilidad recorta su texto («Instalables como local (…»), y algunas ventanas secundarias (`PromptWindow`, `PackageSummaryWindow`) conservan un estilo más plano.
- **Marca:** el ejecutable y el instalador se llaman «ModLoader»; la interfaz, «EITOX».

---

## 5. Problemas conocidos a solucionar

> **Aviso de procedencia.** Estos cuatro problemas los aportó el dueño del proyecto. No se reprodujeron en la app. Lo que sigue es la **causa probable localizada en el código actual**, para confirmarla antes de cambiar nada (sandbox, sección 6). Las líneas son de `main` 0.5.0.

### 5.1 La selección de mods «filtra» datos de otros mods
**Síntoma:** al marcar o resaltar un mod aparecen datos, avisos o acciones que pertenecen a otros mods.

**Causas probables:**
- `LibraryViewModel.Chosen()` (`src/ModLoader.App/ViewModels/LibraryViewModel.cs`, ~línea 555): si no hay mods marcados, toma el **mod resaltado** (`DefaultIfEmpty(Selected?.Mod)`). «Desactivar del todo» actúa entonces sobre el mod resaltado aunque el usuario creyera no tener nada seleccionado.
- `Rebuild()` (~línea 476): al cambiar un filtro, si el mod resaltado deja de verse, se resalta **el primero de la lista** (`?? Items.FirstOrDefault()`). El panel de detalle salta a otro mod sin que el usuario lo elija.
- La marca «Conflicto», `ConflictsWith` y el texto «puede tener problemas con…» de cada fila salen de `_conflicts` (~línea 531). Ese diccionario es **global** (todos los mods activos), no de la selección: cada mod muestra datos que dependen de otros mods ajenos a lo marcado (ver 5.2).

### 5.2 Conflictos espurios (se analizan mods que no están en la operación)
**Síntoma:** se avisan conflictos con mods que no forman parte de lo que se va a hacer.

**Causas probables:**
- `LibraryViewModel.OnLibraryReloaded()` (~línea 531): calcula `FindConflicts` sobre `IsActive && VersusCompatible`. `IsActive` = empaquetado **o** activado en `addonlist.txt` (`ModRecord.IsActive`, `src/ModLoader.Library/ModRecord.cs`). Así entran mods que solo se cargan como addons y no estarán en el paquete. Esto alimenta la píldora «N en conflicto», el filtro «Con conflicto» y las marcas de las filas.
- `FindConflicts` del ViewModel, rama sin plan (~línea 887): usa **todos** los `IsActive`, incluidos los que no son compatibles con Versus.
- `InstallEngine.PlanInstall` (`src/ModLoader.Install/InstallEngine.cs`, ~línea 182): compara el VPK nuevo con **todos** los mods activados en `addonlist.txt`.
- `ConflictDetector.FindConflicts` / `Analyze` (`src/ModLoader.Library/ConflictDetector.cs`): el detector en sí es correcto (por contenido). El problema está en **qué conjunto recibe**.
- La ventana de conflictos que abre «Crear e instalar paquete» usa el **plan** (`VersusPlanner.Plan`). Ahí solo entran los mods incluidos, pero ese plan **incluye también los ya empaquetados** (ver 5.3).

### 5.3 Paquetes que mezclan contenido anterior
**Síntoma:** al crear un paquete nuevo con ciertos mods, el resultado contiene también los del paquete anterior.

**Causa (comportamiento actual del diseño):**
- `VersusPlanner.Plan` (`src/ModLoader.Install/VersusPlanner.cs`, ~líneas 125–135) parte **siempre** de los mods ya montados (`mountedIds`) y les **suma** los marcados.
- `InstallEngine.PlanVersus` (~línea 854) le pasa `state.ModIds` del paquete instalado.
- Por eso «Crear e instalar paquete» en `LibraryViewModel.Enable()` / `BuildPackageAsync()` (~línea 611) **añade** al paquete existente en lugar de crear uno solo con lo marcado.
- Después, `ModPackageService.RecordGenerated` (`src/ModLoader.Modpacks/ModPackageService.cs`) guarda en «Paquetes de mods» esa **unión** como paquete nuevo.

En cambio, activar un paquete guardado (`ModPackageService.PlanActivation`) sí es limpio: libera los mods que no son del paquete. Corregirlo supone decidir la semántica («añadir al paquete» o «reemplazar por lo marcado»). Hay pruebas que dependen de que el plan parta del paquete montado, por ejemplo «sacar del paquete» en `tests/ModLoader.Tests/Install/ModLoaderRefinementTests.cs` (~líneas 205–230), que llama a `PlanVersus([], [], …, release: …)`. Conviene no cambiar el motor: añadir un modo «reemplazar» (por ejemplo, pasar como `release` los montados que no estén marcados, como ya hace `PlanActivation`) y probarlo.

### 5.4 Detección parcial de mods locales
**Síntoma:** algunos mods instalados a mano no aparecen o no se reconocen como «locales» o «instalables como local».

**Causas probables:**
- `LibraryScanner.EnumerateVpks` (`src/ModLoader.Library/LibraryScanner.cs`, ~línea 89): solo lee `addons\*.vpk` y `addons\workshop\*.vpk`. Las **carpetas** dentro de `addons\` y los VPK renombrados (`.vpk.disabled`…) no entran en la biblioteca. Solo se listan como aviso en `FindUnsupported` (~líneas 130–138).
- `LocalResourceClassifier` (`src/ModLoader.Library/LocalResourceClassifier.cs`): es **estricto a propósito**. Solo pantallas de carga, barra de carga, fondos del menú, música del menú (`music/l4d2/l4d2_c*_pc.mp3`) y sonidos `ui/menu_*` y `buttonclick`, según lo que piden `engine.dll` y `GameUI.dll` (H21). Cualquier otro archivo (HUD en `resource/ui`, fuentes, otros sonidos de `ui/`) deja el mod fuera. Ampliarlo requiere **evidencia** de que el juego lo carga fuera de la partida; no se debe inventar.
- `ModRecord.InstalledAsLocal` (`src/ModLoader.Library/ModRecord.cs`): un mod local de menú solo cuenta como «instalado como local» si está **activado** en `addonlist.txt`. En la instalación real del dueño, dos mods de menú locales están desactivados y por eso aparecen como «Puede instalarse como local».
- Las copias locales hechas por EITOX se enlazan con `<datos>\config\local-copies.json` (`InstallEngine.LinkLocalCopies`). Una copia hecha a mano fuera de EITOX no se enlaza con su mod del Workshop: aparece como mod local independiente y, como mucho, como «Repetido».

---

## 6. Reglas de seguridad y flujo de trabajo

**Seguridad del juego** (no saltársela nunca)
- Toda escritura en el juego pasa por `TransactionJournal` (`src/ModLoader.Backup`). Hace lo siguiente:
  1. bloquea para que no haya dos operaciones a la vez;
  2. respalda antes y verifica la copia con SHA-256 (`<datos>\backups\`);
  3. anota cada paso en un diario (`<datos>\journal\`);
  4. si algo falla, revierte.

  Si el programa se cierra a mitad, al arrancar se ofrece revertir.
- La **línea base** (el primer `gameinfo.txt` y `addonlist.txt` que vio EITOX) nunca se poda; «Restaurar originales» vuelve a ella.
- **Papelera propia** (`<datos>\trash\`): EITOX nunca borra definitivamente sin confirmación y solo borra lo que creó (`OwnershipRegistry`).
- Con el juego abierto no se escribe nada. En `gameinfo.txt` solo se tocan las líneas `// ModLoader`.

**Orden de carpetas** (`docs/WORKFLOW.md`)
- Una sola carpeta vigente: el repositorio. Fuera de git quedan:
  - `build\`: compilación;
  - `reference\`: material de DCE y pruebas en el juego;
  - `_archive\<fecha>_<motivo>\`: versiones y copias retiradas, que nunca se borran sin permiso;
  - `_backup_<fecha_hora>\`: copia temporal antes de reorganizar, que se elimina al confirmar.
- Las versiones viven en git (semver en `Directory.Build.props` + `CHANGELOG.md`), no en carpetas copiadas.

**Reglas del equipo** (`docs-proyecto/FLUJO_TRABAJO.md`)
- `git pull --ff-only` al empezar.
- `git add <ruta>` (nunca `-A`); sin `--force` ni `reset --hard`.
- Una entrada en `docs/cambios.md` al cerrar.
- Avisar antes de tocar un sistema grande.
- Nada de rutas personales, IDs ni secretos en git.

**Compilar y probar**
```bash
dotnet build ModLoader.sln -c Release
dotnet test ModLoader.sln -c Release
powershell -ExecutionPolicy Bypass -File build.ps1
```
- Las pruebas son **298, todas en verde**.
- `build.ps1` hace pruebas, publicación y el instalador (requiere Inno Setup 6).
- Ejecutable autónomo: `build/publish/ModLoader/ModLoader.exe`. Instalador: `build/installer/ModLoader-Setup-0.5.0.exe`.

**Variables de entorno (sandbox obligatorio para cualquier prueba que escriba)**
- `L4D2_DIR`: raíz de una **copia** del juego con `left4dead2\gameinfo.txt`, `addonlist.txt` y `addons\`. Tiene prioridad sobre la detección por Steam (solo la supera una ruta personalizada guardada en los ajustes).
- `MODLOADER_DATA`: carpeta de datos de EITOX para pruebas, en lugar de `%LOCALAPPDATA%\ModLoader`.
- Capturas sin interacción: `ModLoader.exe --screenshots <carpeta>`. Muestra cada página, filtros, cuadrícula, conflictos, un aviso y el editor, sin escribir nada.
- **Nunca** se prueba sobre la instalación real del juego. En ella solo se permiten lecturas, comprobando el SHA-256 de `gameinfo.txt` y `addonlist.txt` antes y después.
