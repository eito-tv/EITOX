# EITOX — Handoff para otro asistente

Leer primero: este archivo, `AGENTES.md` (reglas del equipo) y `docs-proyecto/FLUJO_TRABAJO.md`. Después, según la tarea: `docs/referencia/EITOX_BEHAVIOR.md` (qué hace y qué toca) y `docs/referencia/EITOX_REVERSE_ENGINEERING.md` (de dónde sale cada decisión).

## 1. Resumen ejecutivo
**EITOX** es una suite de escritorio para Left 4 Dead 2, de la marca personal Eito. Está hecha en C# con .NET 10 y WPF, sobre un motor independiente de la interfaz.

Su núcleo es el **ModLoader**:
- biblioteca de mods del Workshop y locales;
- clasificación de compatibilidad con Versus a partir de los archivos reales;
- detección de conflictos;
- generación de un paquete `pak01_dir.vpk` que el juego carga también en Versus;
- «Paquetes de mods» guardados, que se activan con un clic.

Incluye además herramientas de `autoexec.cfg`, mira, cámara, ajustes visuales, sprays, diagnóstico y restauración. Todo cambio en el juego va con respaldo verificado, transacción con diario y reversión.

- **Versión:** 0.5.0 (`Directory.Build.props`).
- **Repositorio:** `github.com/eito-tv/EITOX`, rama `main`. Coordinador del equipo: Juan.
- **Pruebas:** 298 automáticas, todas en verde.

## 2. Estado de implementación
✅ funciona y está probado · 🟡 funciona, falta comprobarlo en el juego o a mano · 🟠 parcial · 🔴 no implementado

| Área | Estado | Notas |
|---|---|---|
| Biblioteca (escaneo, Workshop, búsqueda, categorías, favoritos, lista y cuadrícula) | ✅ / 🟡 | Cuadrícula sin probar a mano |
| Clasificación Versus por contenido | ✅ | Bloquea solo mapas oficiales modificados y funciones de campaña |
| Conflictos (solo los implicados, arrastrar para priorizar) | ✅ / 🟡 | Lógica probada; el arrastre con ratón, sin probar a mano |
| Paquete Versus `pak01_dir.vpk` | ✅ | Cargado en el juego en local (H12); en servidores con `sv_pure`, sin verificar (D1/D2) |
| Paquetes de mods (crear, activar, cambiar, editar, portada, exportar, acceso directo, eliminar) | ✅ / 🟡 | Probado con el motor en sandbox; los botones, sin probar a mano |
| Mods locales inteligentes (menú y pantallas de carga) | ✅ / 🟡 | Que se vean en Versus online, sin verificar (D6) |
| Avisos propios (`EitoxDialog`) | ✅ | Ya no quedan `MessageBox` |
| Autoexec, mira, cámara, visual | ✅ / 🟡 | Efecto de las variables en el juego, sin verificar (D5) |
| Sprays (imagen o GIF → VTF) | ✅ / 🟡 | Límites del juego, sin verificar (D3) |
| Juego (respaldos, papelera, restaurar) y Diagnóstico | ✅ | |
| CLI | ✅ | `detect`, `library`, `diagnose`, `inspect`, `download`, `versus` |
| HUD, Optimización, presets Casual/FPS/Competitivo, «Limpiar caché» | 🔴 | En la interfaz aparecen como «Próximamente» |
| Viewmodel, glows, sprays de vídeo, actualizador | 🔴 | Aplazados (`docs/paridad.md`) |
| Publicación del instalador 0.5.0 | 🟠 | Generado en local; sin publicar ni probar instalado |

## 3. Arquitectura real
```
ModLoader.App (WPF, MVVM, CommunityToolkit.Mvvm)   ModLoader.Cli (modloader-cli)
              └──────────────┬───────────────────────────┘
                     ModLoader.Services  ← fachada: ModLoaderContext, GameServices,
                             │              ModPresentation, PackageGuide
   ┌──────────┬──────────┬───┴──────┬───────────┬──────────┬────────────┐
 Install    Library    Modpacks   Config      Sprays    Diagnostics
 (único      (escáner,  (paquetes,  (autoexec,  (VTF,      (diagnóstico,
  escritor   clasif.,   .mlpack,    cvars)      instalar)  reparaciones)
  del juego) conflictos) activación)
   └──────────┴────── Vpk · Steam · Backup (diario, respaldos, papelera) · Logging · Core
```
- 15 proyectos en `ModLoader.sln`; todos `net10.0` salvo la app (`net10.0-windows`).
- Solo `Install`, `Config` y `Sprays` escriben en el juego, siempre dentro de una transacción de `TransactionJournal`.
- **Matices de capas:**
  - la app referencia solo a `Services`, pero algunos ViewModels usan tipos del motor (`InstallEngine`, `VersusPlanner`, `PackArchive`) a través de esa referencia;
  - el CLI referencia directamente las capas del motor.

## 4. Archivos clave
| Qué | Dónde |
|---|---|
| Fachada | `src/ModLoader.Services/ModLoaderContext.cs` |
| Paquete Versus, instalación, copias locales | `src/ModLoader.Install/InstallEngine.cs`, `VersusPlanner.cs`, `GameInfoEditor.cs`, `OwnershipRegistry.cs` |
| Clasificación y conflictos | `src/ModLoader.Library/VersusClassifier.cs`, `ConflictDetector.cs`, `LocalResourceClassifier.cs`, `LibraryScanner.cs`, `ModRecord.cs` |
| Paquetes de mods y `.mlpack` | `src/ModLoader.Modpacks/Profile.cs` (`ProfileStore`), `ModPackageService.cs`, `PackArchive.cs` |
| VPK | `src/ModLoader.Vpk/*` |
| Transacciones y respaldos | `src/ModLoader.Backup/*` |
| Texto para el usuario (estados, explicaciones) | `src/ModLoader.Services/ModPresentation.cs`, `PackageGuide.cs` |
| Interfaz | `src/ModLoader.App/` (ver la sección 9) |

## 5. Interfaz y paleta
Tema oscuro azul marino con cian y violeta neón (`src/ModLoader.App/Themes/Theme.xaml`).

| Clave | Color | Uso |
|---|---|---|
| `Bg` / `Surface` / `Surface2` / `Surface3` | `#0A0F1E` / `#10182F` / `#16203D` / `#1E2A4D` | Fondo y tarjetas |
| `Border` | `#24325A` | Bordes |
| `Text` / `TextDim` | `#EAF0FF` / `#95A3C7` | Texto |
| `Accent` (cian) | `#22D3EE` | Acciones secundarias, selección |
| `Violet` / `NeonGradient` | `#A855F7` / `#7C3AED → #C026D3` | Identidad, acción principal, navegación activa |
| `Ok` / `Warn` / `Danger` / `Orange` / `Blue` | `#34D399` / `#FBBF24` / `#F87171` / `#FB923C` / `#60A5FA` | Estados: compatible, advertencia, incompatible, campaña, información |

- **Fuentes:** Segoe UI Variable y Segoe Fluent Icons (del sistema).
- **Logos:** `src/ModLoader.App/Assets/eito-rgb.png` y `eito-white.png`, propiedad de Eito. El icono `assets/modloader.ico` se genera desde el logo.
- **Estilos reutilizables:** `Card`, `Cta`, `Primary`, `Ghost`, `DangerButton`, `CardButton`, `StatCard`, `NavItem`, `TickBox`, `Chip`, `ModRow`, `CardRow`, `ViewToggle`, `BarPill`.
- **Animaciones:** fundido al cambiar de página, elevación de las tarjetas al pasar el ratón, entrada de los avisos.

## 6. Compilar, ejecutar y probar
```bash
dotnet test ModLoader.sln -c Release
dotnet build src/ModLoader.App/ModLoader.App.csproj -c Release
powershell -ExecutionPolicy Bypass -File build.ps1
```
- `build.ps1` hace pruebas, publicación autónoma (`build/publish/ModLoader/`) e instalador (`build/installer/ModLoader-Setup-<versión>.exe`, requiere Inno Setup 6).
- Ejecutable de desarrollo: `build/bin/ModLoader.App/Release/net10.0-windows/ModLoader.exe` (necesita el runtime de .NET 10).
- **Sandbox (obligatorio para probar escrituras):**
  - `L4D2_DIR` apunta a una copia del juego con `left4dead2\gameinfo.txt`, `addonlist.txt` y `addons\`;
  - `MODLOADER_DATA` apunta a una carpeta de datos de prueba.

  Nunca se prueba sobre la instalación real sin respaldo.
- **Capturas sin interacción:** `ModLoader.exe --screenshots <carpeta>`, con el sandbox. Muestra cada página, filtros, cuadrícula, la ventana de conflictos, un aviso y el editor de paquetes, sin escribir nada.
- **Activar un paquete sin ventana:** `ModLoader.exe --activate-package "<nombre>" [--launch]`. Se sigue aceptando `--activate-profile`.

## 7. Formato `.mlpack` (descripción, sin propuestas)
- ZIP con `modloader.json` (máx. 1 MB).
- **Campos:**

  | Campo | Valor |
  |---|---|
  | `Format` | `"modloader-pack"` |
  | `Version` | `1` |
  | `Name`, `Author`, `Description` | Texto |
  | `Mode` | `"Addons"` o `"SearchPath"` |
  | `CreatedAt` | Fecha |
  | `Mods[]` | Cada mod: `FileName`, `WorkshopId`, `Title`, `Included`, `Sha256`, `Size` |

- **Contenido opcional:**
  - `mods/<FileName>.vpk`, solo si `Included`, con `Sha256` y `Size` obligatorios;
  - `preview.png` o `preview.jpg`, la portada.

  No se admite ninguna otra entrada.
- **Al importar:**
  - se valida antes de extraer: rutas seguras, lista blanca, un máximo de 2.000 entradas y 16 GB, y tamaño, SHA-256 y CRC de cada VPK;
  - los VPK se extraen al almacén de EITOX, nunca al juego;
  - el nombre nunca sobrescribe otro paquete.
- Ejemplo real: `docs/examples/ejemplo.mlpack` y `ejemplo.mlpack.modloader.json`. Los paquetes guardados se escriben como `<datos>/profiles/<nombre>.json` (`Profile`: los mismos datos más `Cover` y `UpdatedAt`).

## 8. Pruebas
- Un proyecto xUnit (`tests/ModLoader.Tests`): 19 archivos, 230 `[Fact]` y 16 `[Theory]`, **298 casos** en verde.
- Cubre VPK, biblioteca y clasificación, instalación y escenarios Versus, paquetes, copias locales, respaldos y diario, configuración, sprays, Steam, diagnóstico y presentación.
- La interfaz (WPF) no tiene pruebas automáticas: se verifica con `--screenshots` en el sandbox.

## 9. Mapa para tocar la interfaz sin romper el motor
| Para cambiar… | Toca | No toques |
|---|---|---|
| Colores, estilos, botones | `Themes/Theme.xaml` | — |
| Página ModLoader | `Views/LibraryPage.xaml`, `ViewModels/LibraryViewModel.cs` | Las llamadas a `engine.PlanVersus` / `ApplyVersusPlan` y el orden plan → resumen → aplicar |
| Paquetes de mods | `Views/Pages.xaml` (plantilla `PackagesViewModel`), `ViewModels/PackagesViewModel.cs`, `PackageEditorViewModel.cs`, `Views/PackageEditorWindow.xaml` | `ModPackageService`, `ProfileStore` |
| Conflictos | `Views/ConflictsWindow.xaml`, `ViewModels/ConflictResolutionViewModel.cs` | `VersusPlanner.MergePriority` (decide el orden real) |
| Avisos | `Views/EitoxDialog.xaml(.cs)`, `Infrastructure/UiServices.cs` (`DialogService`) | — |
| Inicio, menú lateral | `Views/HomePage.xaml`, `MainWindow.xaml`, `ViewModels/Shell.cs`, `HomeViewModel.cs` | — |
| Herramientas, Juego, Diagnóstico | `Views/Pages.xaml`, `ToolsViewModel.cs`, `GameViewModel.cs` | `ConfigManager`, `SprayInstaller`, `DiagnosticsService` |
| Textos de estado y explicaciones | `ModLoader.Services/ModPresentation.cs` (tiene pruebas) | Los estados en sí (`VersusClassifier`) |

Regla: la interfaz nunca escribe archivos del juego. Si hace falta una operación nueva, se añade al motor con pruebas y la interfaz la llama.

## 10. Paquete para compartir con otro asistente
Pegar en este orden (todo está en git, sin rutas personales ni secretos):
1. `docs/EITOX_HANDOFF.md` (este archivo).
2. `AGENTES.md` y `docs-proyecto/FLUJO_TRABAJO.md`: reglas del equipo.
3. `docs/referencia/EITOX_BEHAVIOR.md`: qué hace y qué archivos toca.
4. `docs/referencia/EITOX_REVERSE_ENGINEERING.md`: de dónde sale cada decisión.
5. `docs/WORKFLOW.md` y `CHANGELOG.md`.
6. Ejemplos: `docs/examples/gameinfo.original.txt`, `gameinfo.con-paquete-versus.txt`, `autoexec.cfg`, `ejemplo.mlpack.modloader.json` (y el ZIP `ejemplo.mlpack` si se puede adjuntar).
7. Capturas de `docs/screenshots/` cuando existan (ver su `LEEME.md`).
8. Según la tarea: `docs/hallazgos.md`, `docs/paridad.md`, `ESTADO.md`, `DUDAS.md` y el código del área que se vaya a tocar (sección 9).

**No compartir:**
- `reference/`: binarios de DCE, código extraído, un token de terceros y tu `config.cfg`;
- `_archive/` y `_backup_*`;
- `build/`;
- los datos de `%LOCALAPPDATA%\ModLoader`.

**Ejecutable vigente** (no se sube: se genera con `build.ps1`): `build/publish/ModLoader/ModLoader.exe` y `build/installer/ModLoader-Setup-0.5.0.exe`, versión 0.5.0, construidos con el contenido del commit `e9e63a8`.

## 11. Problemas abiertos
- **Comprobaciones en el juego:** D1/D2 (`sv_pure` y servidores dedicados), D3, D5 y D6 (`docs/hallazgos.md`); H14 (modelos rotos en partidas seguras, solo se diagnostica).
- **Pruebas a mano pendientes:** cuadrícula, arrastre, botones de Paquetes de mods y la app instalada desde el instalador 0.5.0.
- **Marca:** el ejecutable, el instalador y los metadatos siguen llamándose «ModLoader» (`AppName`, `Company`, `Product`). La interfaz muestra «EITOX».
- **`docs/paridad.md`** conserva filas de antes de la 0.5.0 (accesos directos con `--activate-profile`, «Perfiles»).
- **Capas:** el CLI referencia el motor directamente y algunos ViewModels usan tipos del motor.
- **Decisiones del equipo abiertas:** DU1–DU4 (`DUDAS.md`).
- **Auditoría del 1/11:** algunos puntos se corrigieron después, sin comprobación específica (`docs/auditorias/auditoria-2026-11-01.md`).
