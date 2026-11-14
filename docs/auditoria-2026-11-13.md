# Auditoría y línea base — EITOX — 2026-11-13

Rama `feat/mejoras-profesionales`, creada desde `main` @ `4c696ae` (0.6.0-beta.1). Tag de respaldo: **`pre-mejoras`** (apunta a ese mismo commit). Para volver atrás: `git checkout pre-mejoras` o `git reset --keep pre-mejoras` en la rama.

Máquina de medición: Intel Core 5 210H, 16 GB, gráficos Intel integrados, SSD, pantalla 1920×1200 al 125 %. Compilación `Release`, SDK 10.0.403. Nada de esta auditoría tocó la instalación real del juego (SHA-256 de `gameinfo.txt`, `addonlist.txt` y `mods\pak01_dir.vpk` iguales antes y después).

---

## 0. Respaldo

| Qué | Estado |
|---|---|
| Git | Ya existía (`eito-tv/EITOX`). `main` actualizado con `pull --ff-only` (2 commits nuevos del PR #45). |
| Tag `pre-mejoras` | Creado sobre `4c696ae`. Local; no se publica hasta que se apruebe el plan. |
| Rama de trabajo | `feat/mejoras-profesionales` (reglas del repo: nada directo a `main`, un commit por cambio lógico, sin coautoría de IA). |
| Ejecutable vigente del usuario | `Escritorio\EITOX.exe` del 2026-11-08 (0.6.0-beta.1). Se conserva. |

## 1. Inventario de funciones y cómo probar cada una

Leyenda del estado en la línea base: ✅ probado hoy y funciona · 🟡 probado por capturas o pruebas automáticas, sin uso manual · ⏸ no probado hoy (requiere escribir en el juego o acción del usuario).

| Área | Función | Dónde está | Cómo se prueba | Línea base |
|---|---|---|---|---|
| Arranque | Detección del juego (ruta personalizada → `L4D2_DIR` → registro de Steam → `libraryfolders.vdf`) | `ModLoader.Steam/GameLocator.cs`, `SteamLocator.cs` | `eitox-cli detect`; pruebas `SteamTests` (15) | ✅ detecta `C:\Program Files (x86)\Steam\...\Left 4 Dead 2` |
| Arranque | Migración de datos `%LOCALAPPDATA%\ModLoader` → `EITOX` | `Core/DataFolderMigration.cs` | `DataFolderMigrationTests` (6) | ✅ pruebas |
| Arranque | Recuperación de operación interrumpida (diario `Pending`) | `Backup/InterruptedRecoveryService.cs`, `App.xaml.cs` | `scripts/pruebas/danar.ps1 -Que interrumpida` + abrir EITOX | ⏸ |
| Arranque | Una sola instancia (mutex) | `App.xaml.cs` | Abrir EITOX dos veces | ⏸ |
| Biblioteca | Escaneo de `addons\*.vpk` y `addons\workshop\*.vpk` con caché por (ruta, tamaño, fecha); clasificación Versus; recursos de menú; vistas previas | `Library/LibraryScanner.cs`, `VersusClassifier.cs`, `LocalResourceClassifier.cs` | `eitox-cli library`; `LibraryTests` (16); arranque de la app | ✅ 85 mods; frío 6,6 s, caliente 2,2 s |
| Biblioteca | Metadatos del Workshop (Web API oficial, HTTPS) | `Library/WorkshopClient.cs` | Arranque con red; `LibraryTests` | ✅ (con red) |
| Biblioteca | Búsqueda sin acentos, categorías, compatibilidad, origen, favoritos, orden, cuadrícula/lista, «solo marcados» | `App/ViewModels/LibraryViewModel.cs`, `Library/LibraryStore.cs` | `--screenshots` (`library-*.png`); a mano | 🟡 capturas |
| Biblioteca | Detalle del mod: veredicto, qué modifica, archivos, descripción | `LibraryViewModel.ModItemViewModel`, `Services/ModPresentation.cs` | `ModPresentationTests` (13); a mano | 🟡 |
| Paquete Versus | Marcar/desmarcar, «Seleccionar todos» (solo seguros), «Desmarcar todos» (ofrece Vanilla), barra de peso 2,5 GB | `LibraryViewModel.cs`, `Services/PackageGuide.cs` | capturas `library-selected`, `library-vanilla-offer`; `CleanPackageTests` (9) | 🟡 |
| Paquete Versus | Planificar (exclusiones, conflictos por contenido, copias idénticas, piezas de modelo, sobrantes) | `Install/VersusPlanner.cs`, `Library/ConflictDetector.cs` | `VersusScenarioTests` (17), `ModLoaderRefinementTests` (13); ventana de conflictos | ✅ pruebas; sandbox: plan de 80 mods, 5 grupos |
| Paquete Versus | Resumen antes de escribir; ventana de conflictos (elegir, ordenar, quitar) | `Views/PackageSummaryWindow`, `ConflictsWindow`, `ConflictResolutionViewModel` | capturas `conflicts-window`, `package-vanilla` | 🟡 |
| Paquete Versus | Crear/actualizar: fusión en `mods\pak01_dir.vpk`, verificación CRC, línea `Game mods // ModLoader`, apagado en `addonlist.txt`, marcador | `Install/InstallEngine.cs` (`Mount`), `Vpk/VpkMerger.cs`, `VpkWriter.cs` | `eitox-cli versus --activate-compatible` en sandbox; `InstallTests` (32), `RemountTests` (5) | ✅ sandbox: 80 mods, 1,9 GB en 24 s; verificado |
| Paquete Versus | Dejar Vanilla / Desactivar (quitar pak y línea; reactivar addons) | `InstallEngine.Unmount` | `eitox-cli versus --deactivate` en sandbox | ✅ sandbox: 4,5 s |
| Paquete Versus | Acceso directo de escritorio con activación sin ventana (`--activate-package`) | `App.xaml.cs`, `Infrastructure/UiServices.cs` | Crear acceso directo desde Paquetes | ⏸ |
| Paquetes de mods | Crear, editar (arrastrar), renombrar, portada, exportar/importar `.mlpack`, activar/desactivar, modo de carga, eliminar | `App/ViewModels/PackagesViewModel.cs`, `Modpacks/*` | `ModpackTests` (21); capturas `package-editor`; a mano | 🟡 (lista vacía en el PC de prueba) |
| Mods locales | Instalar como local / quitar instalación local (menú y pantallas de carga) | `InstallEngine.InstallAsLocal`, `RemoveLocalInstall` | `LocalModAndPackageTests` (19); captura `notice.png` | ✅ pruebas |
| Instalación | Instalar un VPK propio (copia verificada, `addonlist.txt`); desinstalar a la papelera | `InstallEngine.Install`, `Uninstall` | `InstallTests` | ✅ pruebas |
| Workshop | Descargar un elemento (Full), con verificación de tamaño, estructura y CRC | `Install/WorkshopDownloader.cs` | `eitox-cli download <id>` | ⏸ (requiere red y elemento con `file_url`) |
| Juego | Ruta del juego (elegir, detectar), estado de la ruta de carga, auditoría de `gameinfo.txt` | `App/ViewModels/GameViewModel.cs` | captura `6-Game.png` | ✅ |
| Juego | Copias de seguridad (SHA-256) y restaurar; «Restaurar originales» (línea base) | `Backup/BackupStore.cs`, `InstallEngine.RestoreOriginals` | `BackupTests` (19), `AuditFixTests` (9) | ✅ pruebas |
| Juego | Papelera: recuperar, eliminar definitivamente | `Backup/TrashBin.cs` | `BackupTests` | ✅ pruebas |
| Diagnóstico | Registros dañados, operaciones interrumpidas/abandonadas, `gameinfo.txt`, huérfanos de `addonlist.txt`, visión de infectado, VPK dañados, duplicados, conflictos, modelos rechazados (`console.log`), permisos, espacio, cierres del juego | `Diagnostics/DiagnosticsService.cs` | `eitox-cli diagnose`; `DiagnosticsTests` (12) | ✅ CLI |
| Herramientas | Autoexec por módulos (Glows, Crosshair, LERP, Binds, FPS, Controles, Imagen, Audio), importar cfg, edición manual, copias | `Config/Autoexec/*`, `App/ViewModels/ToolsViewModel.cs`, `ToolModules.cs` | `AutoexecTests` (31) · capturas `tools-*.png` · `EITOX_SCREENSHOT_TOOLS=apply` en sandbox | 🟡 3 pruebas fallan (ver A1) |
| Herramientas | Visión de infectado (renombrar tablas de color, con diario) | `Config/InfectedVisionManager.cs` | `ConfigTests` | ✅ pruebas |
| Sprays | Lienzo 256×256, estático/GIF/lenticular, capas (marco, texto), fondo, quitar fondo (colores + IA local), VTF < 510 KB, instalar, Mis Sprays, equipar | `App/ViewModels/SprayCreatorViewModel.cs`, `Sprays/*` | `SprayTests` (14), `SprayModesTests` (13), `SprayCreatorTests` (28), `SprayQualityTests` (23); `EITOX_SCREENSHOT_SPRAY` | ✅ pruebas; captura `4-SprayCreator.png` |
| Feedback | Reporte copiable/guardable, registros, créditos | `App/ViewModels/FeedbackViewModel.cs` | captura `9-Feedback.png` | ✅ |
| Actividad (Full) | Registro en vivo | `Shell.cs` (`ActivityViewModel`) | captura `8-Activity.png` | ✅ |
| CLI | `detect`, `library`, `diagnose`, `inspect`, `download`, `versus [--activate-enabled|--activate-compatible|--deactivate]` | `ModLoader.Cli/Program.cs` | Ejecutar cada comando | ✅ `library`, `versus` (sandbox) |

Arneses que ya existen y se reutilizan en la Fase 5: `EITOX.exe --screenshots <carpeta>` (todas las páginas, filtros, conflictos, resumen, editor), `EITOX_SCREENSHOT_TOOLS=1|only|apply`, `EITOX_SCREENSHOT_SPRAY=<png>`, `scripts/pruebas/*.ps1` (sandbox, foto, comparar, dañar).

## 2. Línea base medida

### 2.1 Compilación y pruebas

| Métrica | Valor |
|---|---|
| `dotnet build ModLoader.sln -c Release` | 34 s · 0 advertencias · 0 errores (`TreatWarningsAsErrors` + `latest-recommended`) |
| `dotnet test` (Release, sin recompilar) | **514 correctas, 3 con error, 517 en total** · 10 s |
| Pruebas con error | `AutoexecDocumentTests.OnlyTheManagedLineChanges`, `AutoexecDocumentTests.UpdatesExistingValueInPlaceWithoutDuplicates`, `AutoexecServiceTests.ImportReplaceKeepsTheSprayBlock` (causa en A1) |
| Código | 36 824 líneas de C#/XAML en 15 proyectos; 396 métodos de prueba (517 casos) |

### 2.2 Arranque y memoria (app `Release` de `build\bin`, datos reales copiados sin papelera ni modelo)

| Escenario | Ventana visible | Biblioteca lista | Memoria (working set) | CPU acumulada en 10 s |
|---|---|---|---|---|
| Frío (sin caché de escaneo) | 4,6 s | 6,6 s | 207 MB | 8,3 s |
| Caliente (caché) · 1 | 1,87 s | 2,15 s | 192 MB | 8,3 s |
| Caliente (caché) · 2 | 1,85 s | 2,15 s | 189 MB | 6,9 s |

Los registros reales del usuario (8 al 11 de noviembre, 84–85 mods) dan 1,6–2,5 s de «inicio → biblioteca escaneada», coherente con la medida caliente.

El ejecutable publicado (single-file autoextraíble, el que se entrega en el Escritorio) se mide aparte en la sección 2.4.

### 2.3 Operaciones clave (sandbox: copia del juego con enlaces duros, 85 VPK reales, datos nuevos)

| Operación (CLI, incluye arranque de la CLI) | Tiempo | Detalle |
|---|---|---|
| Escaneo frío (`library`) | 5,1 s | 85 mods, con consulta a la Web API |
| Activar todos los compatibles (plan + fusión + verificación CRC) | **24,4 s** | 80 mods, 1 924 MB, pak de 2 012 857 139 bytes, 26 colisiones resueltas |
| Reactivar el mismo conjunto | 2,6 s | atajo «mismo paquete», solo `addonlist.txt` |
| Desactivar | 4,5 s | quita pak, línea y reactiva addons |
| Activar de nuevo | 23,7 s | repetible |

### 2.4 Ejecutable publicado (single-file)

Publicado con los mismos parámetros que `build.ps1` (`PublishSingleFile`, `IncludeNativeLibrariesForSelfExtract`, sin ReadyToRun): **160 MB**; en el primer arranque extrae 25 MB a `%TEMP%\.net\EITOX`.

| Escenario | Ventana visible | Biblioteca lista | Memoria (working set) | CPU acumulada en 10 s |
|---|---|---|---|---|
| Frío (sin caché) | 3,8 s | 5,0 s | 209 MB | 8,1 s |
| Caliente · 1 | 1,96 s | 2,29 s | 192 MB | 7,3 s |
| Caliente · 2 | 1,94 s | 2,28 s | 193 MB | 7,1 s |

### 2.5 Estado del PC del usuario que afecta a la app

- Carpeta de datos `%LOCALAPPDATA%\EITOX`: 2,1 GB, de los cuales **la papelera ocupa 2,0 GB (292 elementos)** y el modelo de IA 168 MB.
- Paquete Versus real: 70 mods, 1,66 GB; 82 mods del Workshop + 3 locales; 3 volcados `.mdmp` de septiembre en la raíz del juego.
- `git config core.autocrlf = true` y `.gitattributes` con `*.cs eol=crlf`.

---

## 3. Auditoría (solo lectura), priorizada por impacto

Prioridad: **Alta** = afecta a usuarios o a la fiabilidad del proyecto hoy; **Media** = caso límite real o coste de rendimiento perceptible; **Baja** = mejora de calidad sin síntoma visible.

### 3.1 Bugs y casos límite

| Id | Prioridad | Hallazgo | Dónde | Efecto |
|---|---|---|---|---|
| A1 | Alta | **3 pruebas fallan en cualquier clon nuevo.** La muestra `SampleAutoexec.Text` es un literal en `AutoexecTests.cs`; `.gitattributes` fuerza `*.cs eol=crlf`, así que el texto lleva `\r\n` y las aserciones esperan `\n`. En el PC del autor el archivo quedó en LF. CI (`ci.yml`, `windows-latest`) debería estar en rojo por lo mismo. | `tests/ModLoader.Tests/Config/AutoexecTests.cs:14,143,157,458` | La suite no sirve de red de seguridad hasta corregirlo. |
| A2 | Alta | **Ventana sin manejo de errores al arrancar.** `ModLoaderContext.Create()` corre antes de `DispatcherUnhandledException += …`; `SettingsStore.Load` solo captura `JsonException` (no `IOException`/`UnauthorizedAccessException`); `JsonlOperationLog` crea carpetas sin captura. Un `settings.json` bloqueado o una carpeta de datos sin permisos cierra la app con el diálogo genérico de Windows y sin registro. | `App.xaml.cs:36-51`, `Services/ModLoaderContext.cs:30-40`, `Logging/OperationLog.cs:62` | Cierre en seco en vez de aviso claro. |
| A3 | Alta | **Excepciones fuera del hilo de interfaz no se registran.** No hay `AppDomain.UnhandledException` ni `TaskScheduler.UnobservedTaskException`. `_ = State.WatchGameAsync()` (N-4) muere en silencio si `Process.GetProcessesByName` lanza; `GameRunning` se queda congelado. | `Shell.cs:61-69, 227` | Botones bloqueados o permitidos por un estado viejo; crash sin rastro en registros. |
| A4 | Alta | **No cabe en 1080p con escalado 150 %.** Ventana 1400×860, mínimo 1140×680. A 150 % el área útil es 1280×~672 lógicos; a 125 % es 1536×~816 (sin barra de tareas): el tamaño por defecto excede la pantalla y el mínimo excede la altura. No se recuerda tamaño/posición ni el estado maximizado. | `MainWindow.xaml:5` | Parte inferior (barra del paquete) fuera de pantalla; la app se abre descolocada en portátiles. |
| A5 | Media | `RunAsync` convierte en aviso solo `ModLoaderException`, `IOException`, `UnauthorizedAccessException` y `HttpRequestException`. Un tiempo de espera HTTP (`TaskCanceledException` a los 60 s), un ZIP ilegible (`InvalidDataException`), un JSON de la Web API inesperado o una imagen que WIC no decodifica (`NotSupportedException`) llegan al manejador global como «Algo ha fallado». | `Shell.cs:112-148`, `LibraryViewModel.cs:968-1016` | Mensajes genéricos; la operación queda a medias desde el punto de vista del usuario. |
| A6 | Media | `Process.Start("steam://rungameid/550")` sin captura (×4 copias) y `explorer.exe` (×3). Sin Steam o sin el protocolo registrado → `Win32Exception` no controlada. | `Shell.cs:57`, `App.xaml.cs:157,172`, `LibraryViewModel.cs:987,1164` | Crash dialog al pulsar «Jugar». |
| A7 | Media | `DriveInfo` con ruta de red o unidad desconectada: `FreeBytes` solo captura `ArgumentException`; `CheckEnvironment` no captura nada. | `InstallEngine.cs:1030-1040`, `DiagnosticsService.cs:383` | Instalar o diagnosticar falla con error técnico si el juego está en una ruta UNC o en un disco extraído. |
| A8 | Media | **Escritura en el juego fuera del diario:** la reparación «Restaurar archivos originales» de la visión de infectado hace `File.Move` directo, sin respaldo, sin bloqueo de operación y sin comprobar el juego cerrado dentro del bloqueo. Contradice la regla «solo a través de `TransactionJournal`». Existe ya `InfectedVisionManager.Restore()` con diario. | `DiagnosticsService.cs:288-304` | Un fallo a medias deja la carpeta `materials\correction` inconsistente sin forma de revertir. |
| A9 | Media | `OnLibraryReloaded` es `async void`; `LibraryScanner.FindUnsupported` (E/S de disco) queda fuera del `try`; además reconstruye la lista dos veces por recarga. | `LibraryViewModel.cs:685-714` | Una unidad desconectada durante el uso cierra el flujo con «Algo ha fallado»; trabajo doble. |
| A10 | Media | El tiempo de espera de la Web API (60 s) retiene la pantalla de carga: `LoadLibraryAsync` espera los metadatos antes de mostrar la biblioteca. Sin red con DNS lento, hasta un minuto de splash. Además, un `JsonException`/`ModLoaderException` de `ParseDetails` no se captura ahí. | `ModLoaderContext.cs:162-191`, `WorkshopClient.cs:18-35` | Arranque bloqueado por la red. |
| A11 | Media | TOCTOU y propiedad fuera de la transacción (H-10, H-4 de auditorías previas, siguen abiertos): `EnsureGameClosed()` se comprueba antes de tomar el bloqueo; `ownership.Register` se escribe antes de `Commit`. | `InstallEngine.cs:240-259, 736-758` | Ventana de milisegundos; riesgo bajo pero conocido. |
| A12 | Baja | Carpeta de datos nueva (PC nuevo, datos borrados) con un paquete de EITOX ya en el juego: `FolderOwned` es falso porque `ownership.json` no existe → la biblioteca dice «Todavía no has creado tu paquete» aunque el juego cargue 70 mods; «Crear paquete» funciona (adopta el marcador) pero el estado intermedio confunde. | `InstallEngine.GetMountState`, `ReadMarker` | Mensajes contradictorios tras reinstalar. |
| A13 | Baja | Los volcados `.mdmp` antiguos (septiembre) generan un aviso permanente en Diagnóstico sin forma de descartarlo. | `DiagnosticsService.CrashAnalyzer:419` | Diagnóstico nunca llega a «Todo en orden». |
| A14 | Baja | `SettingsStore.Load` y `ModPackageService.ReadActive` descartan en silencio un JSON dañado: se pierde la ruta personalizada del juego sin aviso ni copia (los demás registros ya lo resolvieron en #26). | `ModLoaderContext.cs:30-40`, `ModPackageService.cs:185-195` | «Juego no encontrado» sin explicación tras un apagado brusco. |
| A15 | Baja | `GameViewModel.Refresh` hace E/S en el hilo de interfaz al abrir la página: lee `gameinfo.txt` 3 veces, lista respaldos 2 veces (50 manifiestos) y recorre la papelera (292 carpetas en este PC). | `GameViewModel.cs:38-82` | Microcongelación al entrar en «Juego» con papelera grande. |
| A16 | Baja | ESTADO.md desactualizado: H-11 («Guardar VTF») ya no existe en el código; H-13/H-15 corregidos. `GetPreviewAsync` y `DependencyResolver` solo los usan las pruebas (código muerto en la app). | `ESTADO.md`, `WorkshopClient.cs:63`, `Modpacks/DependencyResolver.cs` | Ruido para quien mantiene. |

### 3.2 Rendimiento

| Id | Prioridad | Hallazgo | Medida / evidencia |
|---|---|---|---|
| B1 | Alta | **Sin ReadyToRun en la publicación.** Todo el código (37 k líneas + WPF) se compila JIT en cada arranque: 1,9 s hasta la ventana en caliente y 7–8 s de CPU en 10 s de vida. `PublishReadyToRun` precompila y suele bajar el arranque un 30–50 % en apps WPF. | 2.2 · publicación en `build.ps1` y entrega de Escritorio |
| B2 | Alta | **Escaneo frío secuencial.** `LibraryScanner.Scan` abre cada VPK, lo valida, clasifica y extrae la vista previa uno tras otro; con 85 mods son 6,6 s (y crecerá lineal con la biblioteca). Es paralelizable por archivo (CPU + E/S). | 2.2 frío vs caliente |
| B3 | Media | **Reconstrucción O(N²) de la lista.** `Rebuild()` crea los 85 `ModItemViewModel` y, al asignar `IsSelected` en el inicializador, cada mod marcado dispara `UpdateSelection()` (recorre toda la biblioteca y notifica 8 propiedades). Con 70 marcados: 70 recorridos completos por cada tecla de búsqueda (tras el `Delay=150`). Además `Rebuild` corre 2 veces por recarga. | `LibraryViewModel.cs:603-668` |
| B4 | Media | **Vistas previas re-decodificadas en cada filtro.** `PathToImageConverter` crea un `BitmapImage` nuevo (lectura de disco + decodificación a 400 px) por cada tarjeta cada vez que la lista se reconstruye. Sin caché. | `UiServices.cs:538-566` |
| B5 | Media | **Efectos de sombra por tarjeta.** Cada mod marcado lleva un `DropShadowEffect` (blur 14) y la cuadrícula no virtualiza (`WrapPanel`): 70 tarjetas con efecto se recomponen en cada scroll/hover. Es el candidato principal al consumo de CPU en reposo (con gráficos integrados el efecto puede caer a software). | `Theme.xaml:515-521`, `LibraryPage.xaml:362-364` |
| B6 | Media | Fusión del paquete: 24 s para 1,9 GB. Escribe con búfer de 64 KB, verifica releyendo todo (necesario) y abre el árbol una tercera vez. Hay margen con búferes de 1 MB y `FileOptions.SequentialScan`, y sobre todo falta **progreso determinado** (hoy barra indeterminada 24 s). | 2.3 |
| B7 | Baja | `OwnershipRegistry.Package`/`LocalCopies` releen JSON en cada acceso; `GetMountState()` reparsea `gameinfo.txt` en cada llamada (3–4 por acción). | `OwnershipRegistry.cs:151,169` |
| B8 | Baja | `LibraryStore.Query` recalcula el texto normalizado (título + descripción) de cada mod en cada búsqueda. Irrelevante con 85, notable con 500+. | `LibraryStore.cs:110` |

### 3.3 Calidad de código

| Id | Prioridad | Hallazgo |
|---|---|---|
| C1 | Media | Clases enormes: `SprayCreatorViewModel` **3 313 líneas** (71 propiedades observables, 38 comandos, 16 `Task.Run`), `InstallEngine` 950, `LibraryViewModel` 910, `ToolsViewModel` 612. 32 métodos superan 60 líneas (`ScreenshotMode.RunAsync` 153, `Dxt.EncodeColorBlock` 151). No se propone reescribir: solo partir en archivos `partial` por región donde se toque. |
| C2 | Baja | Duplicación pequeña: lanzar Steam (×4), abrir Explorador (×3), `FormatSize` vive en `ModItemViewModel` y lo usan Paquetes y el editor. |
| C3 | Baja | Manejo de errores en general correcto (captura por tipo, 4 `catch (Exception)` justificados en el diario). Huecos: A5, A14. |
| C4 | Baja | Sin pruebas de ViewModels (todo lo de `ModLoader.App` se prueba solo por capturas). La lógica de selección/filtros de la biblioteca (B3) no tiene red. |
| C5 | Info | Analizadores al máximo y 0 advertencias; capas respetadas (la UI solo habla con `Services`); comentarios útiles; nombres claros. CI existe (`ci.yml`). |

### 3.4 Seguridad e integridad del juego

| Id | Prioridad | Hallazgo |
|---|---|---|
| D1 | Info | **Bien:** toda escritura pasa por `TransactionJournal` (respaldo SHA-256, diario, bloqueo entre procesos, reversión), `AtomicFile` (temporal + `Flush(true)` + `Move`), `OwnershipRegistry` (solo se borra lo propio), papelera para todo lo demás, línea base permanente, límites contra VPK/ZIP hostiles (árbol 64 MB, 500 k entradas, `ReadEntry` acotado, rutas validadas), HTTPS obligatorio, modelo de IA con SHA-256 fijo. |
| D2 | Media | A8: una reparación de Diagnóstico escribe en el juego sin diario. |
| D3 | Baja | A11 (H-4/H-10). `DeleteOwnPackage` borra el pak definitivamente (documentado: es regenerable). `BackupStore.Prune` conserva 50 + líneas base. |
| D4 | Baja | Papelera sin límite (H-8): 2,0 GB en este PC. No se propone borrado automático (regla: nada se borra sin confirmación), sí mostrar el tamaño y un «Vaciar papelera» con confirmación. |

### 3.5 UX / UI (observado en las capturas de hoy y en el XAML)

| Id | Prioridad | Hallazgo |
|---|---|---|
| E1 | Alta | **ModLoader denso a 1400 px:** banner 92 px + 5 tarjetas de estadísticas + buscador + barra de paquete de dos filas (~120 px) dejan ~450 px para la lista; la cuadrícula muestra **solo 2 columnas** porque el panel de detalle (370 px) está siempre abierto aunque esté vacío («Selecciona un mod…»). A 150 % quedaría 1 columna. |
| E2 | Alta | **Ruido de estado:** chip «Versus ✓» en 79 de 85 tarjetas; «Sin usar» en ámbar (color de advertencia) en todo lo no marcado; en la lista, hasta 4 chips por fila. La información útil (lo que *no* es normal) se pierde. |
| E3 | Alta | **Feedback de operaciones:** la fusión de 24 s muestra una barra indeterminada y una píldora de texto; no hay porcentaje ni «quedan ~X s». Los mensajes de éxito se quedan fijos en la píldora superior hasta que otro los sustituye (no hay toasts con cierre automático); los errores van a un diálogo modal. |
| E4 | Media | **Escalado:** A4. Textos de 11 px (chips, subtítulos) y glifos de 9 px son pequeños al 100 %; a 150 % los paneles fijos (236 + 214 + 370 px) no dejan sitio. |
| E5 | Media | **Estados vacíos y de error:** Diagnóstico queda en blanco mientras analiza (captura `7-Diagnostics.png`) y tras un error; «Juego» muestra la ruta en minúsculas y un bloque de texto corrido para rutas de carga; las listas de respaldos y papelera no tienen tamaño ni acciones en lote. |
| E6 | Media | **Indicador del juego:** el lateral muestra punto + «Left 4 Dead 2 · Steam», pero no la versión/build (ya se lee `appmanifest_550.acf`), ni «juego abierto» (solo se deshabilitan botones), ni el estado del paquete. |
| E7 | Media | «Jugar» deshabilitado sin paquete (N-5): quien usa addons normales no puede lanzar el juego desde EITOX. |
| E8 | Baja | Efectos: brillo neón en navegación, «Jugar», CTA, casillas y tarjetas marcadas a la vez → jerarquía plana (ya anotado en `CONTEXTO_PARA_CLAUDE.md`). Las animaciones existentes (220 ms de página, elevación de tarjeta, diálogo) son adecuadas. |
| E9 | Baja | Tipografía: Segoe UI Variable (sistema) correcta y nítida; sin fuente de titulares con carácter propio. Contraste texto tenue `#95A3C7` sobre `#0A0F1E` ≈ 7,5:1 (bien); `#5D6B94` de la versión ≈ 3,2:1 (bajo para texto de 11 px). |
| E10 | Baja | «Próximamente» ocupa 4 tarjetas en Inicio (Full). La Beta las oculta; para el usuario final conviene mostrarlas como una sola línea. |

## 4. Lo que no conviene tocar

- El motor de instalación (`InstallEngine`, `VersusPlanner`, `TransactionJournal`, `VpkMerger/Writer`) funciona, está probado y es la parte sensible: solo se tocan A8, A11 y el progreso de B6, cada uno con pruebas.
- La clasificación Versus y los textos de `ModPresentation` (probados, con decisiones del dueño detrás).
- El creador de sprays: funciona; su tamaño (C1) se deja para otra iteración.

## 5. Reproducir las mediciones

Los guiones quedaron en `scripts/medicion/` (`medir-arranque.ps1`, `activar-en-sandbox.ps1`, con su README).

Scripts usados hoy (quedan en la carpeta de trabajo de la sesión y se copiarán a `scripts/medicion/` en la Fase 3 para repetirlos en la Fase 5):
- `measure-startup.ps1 -Exe <EITOX.exe> -Data <carpeta de datos> -Label <nombre>`: tiempo hasta la ventana, hasta «Biblioteca escaneada» (por el registro JSONL), memoria y CPU tras 8 s.
- `sandbox-activate.ps1 -Cli <eitox-cli.exe> -Sandbox <carpeta> -Data <carpeta>`: sandbox con enlaces duros a los VPK reales y cronometraje de `versus --activate-compatible` / `--deactivate`; comprueba SHA-256 del juego real antes y después.
- `EITOX.exe --screenshots <carpeta>` con `MODLOADER_DATA` apuntando a una copia ligera de los datos reales.


---

## 6. Cierre (2026-11-13): qué cambió y qué se midió después

Rama `feat/mejoras-profesionales` (desde el tag `pre-mejoras` = `main` en `4c696ae`). Para volver atrás: `git checkout pre-mejoras` o `git revert` de los commits de la rama; no hay migración de datos ni cambios de formato en disco.

### 6.1 Antes / después (mismo PC, mismos datos copiados, mismo sandbox)

| Métrica | Antes (línea base) | Después (cierre) | Lectura |
|---|---|---|---|
| Pruebas | 514/517 (3 con error por finales de línea) | **527/527** en la rama; **534/534** tras unir #47 y #48 | las 3 corregidas (C1) |
| Compilación | 34 s · 0 advertencias | 0 advertencias | igual |
| Ejecutable publicado | 160 MB (sin ReadyToRun) | 165 MB (ReadyToRun) | +5 MB a cambio del arranque en frío |
| Arranque publicado, frío (ventana / biblioteca) | 3,8 s / 5,0 s | **3,3 s / 3,7–4,0 s** (2 mediciones) | mejora del arranque en frío |
| Arranque publicado, caliente | 1,95 s / 2,29 s | 1,80 s / 2,15 s (mediana de 3: 1,82 / 2,17) | dentro del ruido (±0,4 s): no concluyente |
| Memoria tras el arranque (working set) | 192 MB | 199–201 MB | igual (±10 MB) |
| CPU en reposo real (8 s, tras 10 s de asentamiento) | 0,06 s (medido hoy con la base) | 0,05 s | igual: la app está quieta en reposo |
| CPU en los 8 s siguientes a la biblioteca | 2,9–4,3 s | 2,9–4,3 s | igual: son las miniaturas y la consulta al Workshop, no temporizadores |
| Caché de escaneo tras paralelizar (O2) | 85 entradas | 85 entradas, bytes idénticos | sin cambio de resultado |
| Activar 80 mods (1 924 MB) en sandbox | 24,4 s | 23,7 · 24,2 · 27,6 · 26,0 · 33,6 s (5 ejecuciones) | ligado al disco; sin ganancia ni regresión demostrable (la primera versión del cambio O6 sí la tenía: 28,8 s, corregida con el búfer compartido) |
| Pak fusionado | 2 012 857 139 bytes, SHA-256 `ef4f6767…` | mismos bytes y hash | fusión idéntica |
| Reactivar el mismo conjunto / desactivar | 2,6 s / 4,5 s | 2,9 s / 4,8 s | igual |
| Juego real durante todas las pruebas | — | SHA-256 de `gameinfo.txt`, `addonlist.txt` y `mods\pak01_dir.vpk` iguales antes y después | intacto |

Lo que no se pudo medir: la mejora de los temporizadores de Herramientas (antes la mira animaba a 60 Hz y los glows a 30 Hz desde que se visitaba la página y para siempre); el guion de arranque no visita esa página. Se verificó en el código (`DispatcherTimer` creados parados y `OnHidden` los detiene) y en que los módulos no arrancan temporizador alguno en el arranque.

### 6.2 Inventario probado al cierre

Leyenda: ✅ ejecutado hoy y funciona · 🟡 comprobado por capturas (`--screenshots`) o pruebas automáticas, sin uso manual · ⏸ no se pudo probar (requiere acción del usuario, red o escribir en el juego real).

| Función | Resultado | Cómo |
|---|---|---|
| Detección del juego | ✅ | `eitox-cli detect` sobre la instalación real (solo lectura): Steam, biblioteca y L4D2 encontrados, 117 suscripciones |
| Migración `ModLoader` → `EITOX` | 🟡 | pruebas automáticas |
| Recuperación de operación interrumpida | ⏸ | no probado (requiere dañar un diario) |
| Una sola instancia | ⏸ | no probado a mano |
| Escaneo de la biblioteca | ✅ | app (85 mods, caché idéntica) y `eitox-cli library`; sandbox en frío 1,9–2,5 s |
| Metadatos del Workshop | 🟡 | la fase 2 de la carga se ejecuta y no bloquea la lista; no se verificó hoy la respuesta de la Web API |
| Búsqueda, filtros, orden, vistas, favoritos | 🟡 | capturas `2-Library`, `library-*.png` a 1440×900 y 1280×672 |
| Detalle del mod (cajón) | 🟡 | captura `library-detail.png` (nueva) en los dos tamaños |
| Marcar/desmarcar, «Seleccionar todos», oferta Vanilla, peso | 🟡 | capturas `library-selected`, `library-vanilla-offer`; pruebas `CleanPackageTests` |
| Planificar el paquete (exclusiones, conflictos) | ✅ | sandbox: 80 mods, 0 excluidos, 5 grupos; pruebas |
| Resumen y ventana de conflictos | 🟡 | capturas `conflicts-window`, `package-vanilla` |
| Crear/actualizar el paquete Versus | ✅ | sandbox (CLI): pak verificado, juego real intacto; la barra de progreso de la app no se probó a mano |
| Dejar Vanilla / desactivar | ✅ | sandbox (CLI) |
| Acceso directo de escritorio | ⏸ | no probado |
| Paquetes de mods (crear, editar, exportar…) | 🟡 | pruebas `ModpackTests`; captura `package-editor` |
| Instalar como local / quitar | 🟡 | pruebas; captura `notice.png` |
| Instalar un VPK propio / desinstalar | 🟡 | pruebas |
| Descargar del Workshop | ⏸ | requiere red y un elemento con `file_url` |
| Página Juego (ruta, rutas de carga, copias, papelera, «Vaciar papelera») | 🟡 | captura `6-Game` (rutas con mayúsculas reales); pruebas de papelera (`PurgeAll`) |
| Copias de seguridad y restaurar | 🟡 | pruebas |
| Diagnóstico | ✅ | `eitox-cli diagnose` sobre la instalación real (4 hallazgos, solo lectura); captura `7-Diagnostics` con estado y lista |
| Herramientas (autoexec por módulos) | 🟡 | 31 pruebas (las 3 que fallaban, corregidas); capturas `tools-*.png`; `apply` en sandbox no ejecutado hoy |
| Visión de infectado | 🟡 | pruebas; la reparación desde Diagnóstico con diario (C6) tiene prueba |
| Sprays | 🟡 | pruebas (78); captura `4-SprayCreator` |
| Feedback / Actividad | 🟡 | capturas `9-Feedback`, `8-Activity` |
| CLI | ✅ | `detect`, `library`, `diagnose`, `versus` (sandbox) ejecutados hoy |
| Avisos (toasts), lateral plegable, ventana recordada, modo compacto | 🟡 | capturas a 1280×672; el guardado de la posición no se probó a mano |

### 6.3 Pendientes que quedan abiertos

- Probar a mano en el juego real: crear/actualizar un paquete desde la app con la barra de progreso, «Vaciar papelera» (2,0 GB en el PC del dueño), el acceso directo y la recuperación de operaciones interrumpidas.
- E4 (escalado al 150 %): el modo compacto cubre 1280×672, pero los textos de 11–12 px siguen pequeños al 100 %.
- A16: `GetPreviewAsync` y `DependencyResolver` siguen sin uso en la app.
- C1 (tamaño de `SprayCreatorViewModel`) y las «Próximamente» de Inicio (E10) se dejaron fuera a propósito.
