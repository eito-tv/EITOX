# Plan de mejoras — EITOX — 2026-11-13 (Fase 2, pendiente de aprobación)

Base: [auditoría y línea base del mismo día](../auditorias/auditoria-2026-11-13.md). Rama `feat/mejoras-profesionales`; vuelta atrás con el tag `pre-mejoras`.

Regla de todo el plan: **nada de lo que hoy funciona cambia de comportamiento**, salvo donde la tabla lo dice en «Qué cambia». La lógica de negocio (`InstallEngine`, `VersusPlanner`, clasificación, diario) no se toca por el rediseño; la interfaz se adapta a los ViewModels existentes.

Impacto: lo que gana el usuario. Riesgo: probabilidad de romper algo, con la red de seguridad entre paréntesis.

## A. Correcciones

| Id | Qué cambia | Por qué | Impacto | Riesgo | Cómo se verifica |
|---|---|---|---|---|---|
| C1 | `AutoexecTests`: la muestra se normaliza a `\n` al cargarla (`ReplaceLineEndings`) | 3 pruebas fallan en cualquier clon (A1); CI en rojo | Alto | Nulo (solo pruebas) | `dotnet test` 517/517 en este PC con `autocrlf=true` |
| C2 | Arranque robusto: manejadores globales (`Dispatcher`, `AppDomain`, `TaskScheduler`) registrados antes de crear el contexto; creación del contexto en `try/catch` con aviso propio y registro; `SettingsStore.Load` captura E/S y guarda copia `.corrupt-` (como #26) | Hoy un `settings.json` bloqueado o una carpeta sin permisos cierra la app sin rastro (A2, A3) | Alto | Bajo (código nuevo alrededor del existente) | Prueba unitaria de `SettingsStore` con JSON dañado y archivo bloqueado; prueba manual con `settings.json` abierto en exclusiva → aviso claro |
| C3 | `WatchGameAsync` con `try/catch` por tick (sigue vigilando); lanzar Steam/Explorador en un helper único con captura de `Win32Exception` y aviso | N-4 abierto; «Jugar» sin Steam cierra la app (A3, A6); cuatro copias del mismo código | Medio | Bajo | Revisión + prueba manual: desregistrar el protocolo no es viable, se prueba con una ruta de `explorer` inválida; pruebas existentes |
| C4 | Ventana: tamaño inicial según el área de trabajo (`SystemParameters.WorkArea`), mínimo 1024×600, recuerda tamaño/posición/maximizado en `settings.json` (validando que siga dentro de una pantalla) | No cabe en 1080p al 150 % (A4); se abre descolocada en portátiles | Alto | Bajo | Nuevo parámetro `EITOX_SCREENSHOT_SIZE=1280x672` en el modo capturas: todas las páginas a ese tamaño; prueba manual al 125 % en este PC |
| C5 | `RunAsync` convierte en aviso también `OperationCanceledException` (tiempo de espera), `InvalidDataException`, `JsonException`, `NotSupportedException` y `Win32Exception`, con mensaje propio por caso | Hoy acaban en «Algo ha fallado» (A5) | Medio | Bajo | Revisión; prueba manual de descarga del Workshop con red cortada → «La descarga tardó demasiado» |
| C6 | La reparación «Restaurar archivos originales» (visión de infectado) de Diagnóstico llama a `InfectedVisionManager.Restore()` (con diario) en vez de `File.Move` directo | Única escritura en el juego fuera del diario (A8) | Medio (integridad) | Bajo (ya existe el método con pruebas) | Prueba unitaria nueva en `DiagnosticsTests`: queda respaldo y registro en el diario |
| C7 | `DriveInfo` capturado en `InstallEngine.FreeBytes` y `DiagnosticsService.CheckEnvironment` (ruta UNC o unidad desconectada = «desconocido», no error) | A7 | Bajo | Nulo | Prueba unitaria con `GameInstallation` sobre `\\localhost\nada` en el diagnóstico de entorno |
| C8 | `OnLibraryReloaded` deja de ser `async void` (Task con captura), `FindUnsupported` dentro del `try`, una sola reconstrucción por recarga | A9; mitad de trabajo en cada recarga | Medio | Bajo | Registro `Debug` con el tiempo de `Rebuild` antes/después; capturas idénticas |
| C9 | Arranque en dos pasos: la biblioteca local se muestra en cuanto termina el escaneo; los metadatos del Workshop llegan después (segunda notificación `LibraryReloaded`), con tiempo de espera de 15 s y captura de `JsonException` | La red retiene la pantalla de carga hasta 60 s (A10) | Medio | Medio (dos recargas: hay que conservar marcas y selección; cubierto por C8) | Medición «biblioteca lista» con red; prueba manual sin red (Wi-Fi apagado): la lista aparece igual de rápido |
| C10 | `ModPackageService.ReadActive` registra el JSON dañado y guarda copia | A14 | Bajo | Nulo | Prueba unitaria |
| C11 | Diagnóstico: volcados `.mdmp` solo de los últimos 30 días; «Juego» muestra el tamaño de la papelera y un botón «Vaciar papelera» con confirmación (permanente, como «Eliminar definitivamente» pero en lote) | A13; 2 GB de papelera sin forma cómoda de vaciarla (D4) | Medio | Bajo (borrado solo con confirmación explícita) | Pruebas unitarias (`CrashAnalyzer` por fecha, `TrashBin.TotalBytes`/`PurgeAll`); prueba manual con la papelera real **solo si el usuario lo pide** |
| C12 | Comprobación «juego cerrado» repetida justo después de tomar el bloqueo de operación (H-10) | Ventana de carrera conocida (A11) | Bajo | Bajo | `InstallTests`: monitor falso que cambia a «abierto» entre la comprobación y el bloqueo → la operación se niega y no escribe nada |
| C13 | `ESTADO.md` al día (H-11 obsoleto, H-13/H-15 corregidos, nuevos ids); anotar código sin uso en la app (`GetPreviewAsync`, `DependencyResolver`) sin borrarlo | A16; mantener la bitácora fiable | Bajo | Nulo | Lectura |

Fuera del plan (siguiente versión): A12 (adopción del paquete propio sin `ownership.json`), partición de `SprayCreatorViewModel` (C1 de la auditoría), pruebas de ViewModels.

## B. Optimización

| Id | Qué cambia | Por qué | Impacto | Riesgo | Cómo se verifica |
|---|---|---|---|---|---|
| O1 | Publicación con `PublishReadyToRun` (+ `TieredPGO`) en `ModLoader.App.csproj` y `build.ps1`; también para la CLI | Todo se compila JIT en cada arranque (B1): 1,9 s hasta la ventana, 7–8 s de CPU | Alto (arranque) | Bajo (opción estándar de .NET; el exe crece ~30–40 MB) | `measure-startup.ps1` con el exe publicado antes/después: ventana, biblioteca, CPU. Objetivo: ventana < 1,2 s en caliente |
| O2 | Escaneo paralelo por archivo en `LibraryScanner.Scan` (`Parallel.ForEach`, grado = núcleos), resultados en el mismo orden, caché fusionada al final; `StockGameIndex` compartido (ya es `Lazy` seguro) | Escaneo frío secuencial: 6,6 s con 85 mods y lineal con la biblioteca (B2) | Alto (primer arranque, «volver a analizar») | Medio (concurrencia: registro y caché; cubierto por `LibraryTests` y comparación de resultados) | `scan-cache.json` byte a byte igual antes/después sobre los mismos VPK; medición frío. Objetivo: < 3 s |
| O3 | `Rebuild` lineal: sin callbacks de selección durante la reconstrucción, una sola `UpdateSelection`; los `ModItemViewModel` se reutilizan por id entre reconstrucciones (conservan la lista de archivos cargada) | O(N²) en cada tecla de búsqueda (B3) | Medio | Medio (lógica de marcas; es la parte más delicada de la interfaz) | Tiempo de `Rebuild` en registro `Debug`; capturas `library-*` idénticas; prueba manual: marcar, filtrar, buscar, «Seleccionar todos», «Desmarcar todos», Vanilla |
| O4 | Caché de miniaturas decodificadas en `PathToImageConverter` (clave ruta+ancho, `BitmapImage` congelado, máximo 300) | Cada filtro vuelve a leer y decodificar todas las miniaturas (B4) | Medio | Bajo | Tiempo de reconstrucción; memoria estable tras 20 búsquedas (medida con el script) |
| O5 | Sin `DropShadowEffect` por tarjeta ni en navegación; un solo halo (botón principal). Si la medición lo pide, cuadrícula virtualizada por filas | 70 tarjetas con efecto de desenfoque (B5); CPU en reposo | Medio | Bajo (solo estilos) | CPU acumulada en 10 s (línea base 7–8 s) y desplazamiento fluido; capturas |
| O6 | Progreso real de la fusión: `VpkWriter` informa bytes escritos; búferes de 1 MB con `SequentialScan` en lectura y escritura; la verificación CRC se mantiene | 24 s sin porcentaje (B6, E3) | Medio (sensación) / bajo (tiempo) | Medio (toca el escritor de VPK; cubierto por `VpkTests` y por la verificación CRC del propio motor) | Sandbox: activar antes/después (24,4 s) y **SHA-256 del `pak01_dir.vpk` generado idéntico** (misma entrada → mismo archivo); 517 pruebas |
| O7 | `GameViewModel.Refresh` en segundo plano con una sola lectura de respaldos; `OwnershipRegistry` cachea `Package`/`LocalCopies` e invalida al escribir | E/S en el hilo de interfaz al abrir «Juego» (B7, A15) | Bajo | Bajo | Pruebas existentes; apertura de «Juego» con la papelera real |

## C. Interfaz

Dirección visual: **evolución de la identidad EITOX, no reinvención.** Se conserva el azul profundo como suelo, el violeta como color de marca (logo, navegación activa) y el cian como color de acción. Lo que cambia es la jerarquía: menos brillo, más orden, estado visible de un vistazo. Boceto interactivo: [lienzo «EITOX ModLoader rediseño»](https://claude.ai/artifact/N6VUnpoHYuzknTAgiQ9Jk7) (tres mesas: ModLoader a 1440×900, detalle con operación en curso, versión compacta a 1280×672 que equivale a 1080p al 150 %).

- **Paleta**: suelo `#0A0F1E`, superficies `#10182F` / `#16203D` / `#1E2A4D`, borde `#24325A`; violeta `#A855F7` solo para marca y navegación; cian `#22D3EE` para la acción principal y lo marcado; verde `#34D399` = en el paquete, ámbar `#FBBF24` = advertencia/conflicto, rojo `#F87171` = error, gris `#7D8BB2` = local/neutro. Texto tenue sube de `#5D6B94` a `#7D8BB2` (contraste 4,5:1 en 12 px). Un solo halo (botón principal); lo marcado se distingue por borde cian + relleno, sin desenfoques.
- **Tipografía**: títulos y cifras en **Bahnschrift** (fuente del sistema en Windows 10/11, estilo DIN condensado, sin licencias ni archivos que empaquetar; reserva Segoe UI Semibold); cuerpo Segoe UI Variable. Escala 28 / 20 / 15 / 13 / 12; nada por debajo de 12 px (hoy hay 11 y 9). En el boceto web se usa Barlow Semi Condensed, la familia más parecida disponible.
- **Layout de ModLoader**: cabecera de 56 px (título + estadísticas como chips clicables, sin banner); barra de búsqueda con vista/orden; panel de filtros plegable (al plegarse queda un carril de iconos); cuadrícula de 3–4 columnas; el detalle del mod pasa a ser un **cajón lateral** que solo ocupa sitio cuando hay un mod seleccionado (y se puede fijar); barra del paquete de **una sola fila** fija abajo (marcados · peso con barra · acciones).
- **Tarjetas**: miniatura 16:9, nombre, categoría · autor, tamaño; el estado va en una pastilla pequeña solo cuando no es lo normal («En el paquete» verde, «Advertencia»/«Conflicto» ámbar, «Local» gris); desaparece el chip «Versus ✓» repetido y el «Sin usar» ámbar; añadir = «+ Añadir» (fantasma) que pasa a «✓ Añadido» cian.
- **Feedback**: **toasts** abajo a la derecha (éxito e información se cierran solos a los 5 s; los errores se quedan hasta cerrarlos, con «Ver detalles» que abre el aviso completo); **progreso determinado** en la barra del paquete mientras se fusiona (MB escritos, porcentaje, tiempo estimado) y durante el escaneo (n de N mods). Los diálogos de confirmación siguen siendo modales (son decisiones).
- **Indicador del juego** (lateral, abajo): nombre, origen y build (de `appmanifest_550.acf`), estado con punto de color (listo · abierto, no se puede instalar · no encontrado), paquete actual (n mods · GB), y «Jugar» siempre disponible con el juego detectado (el tooltip explica si no hay paquete).
- **Estados vacíos y de error**: Diagnóstico muestra «Analizando… n de 12 comprobaciones» y un «Todo en orden» con icono; «Juego» presenta las rutas de carga como filas con icono y la ruta con sus mayúsculas; papelera con tamaño y acciones en lote; errores con «qué hacer» (ya existen en los textos del motor; se muestran en el toast/aviso).
- **Animaciones**: se mantienen las actuales (cambio de página 220 ms, elevación de tarjeta 120 ms, entrada de diálogo); se añade la entrada/salida del toast (200 ms) y el llenado de la barra de progreso. Ningún efecto decorativo nuevo; el RGB queda reservado al logo.
- **Escalado**: con C4, por debajo de 1200 px lógicos los paneles laterales se pliegan solos; todo sigue usable a 1280×672.

| Id | Qué cambia | Por qué | Impacto | Riesgo | Cómo se verifica |
|---|---|---|---|---|---|
| I1 | Marco de ventana y paneles plegables (navegación en carril de iconos, filtros plegados) por debajo de 1200 px; junto con C4 | E1, E4 | Alto | Bajo (solo XAML + 2 propiedades en `MainViewModel`) | Capturas a 1440×900 y 1280×672 de todas las páginas |
| I2 | Tipografía y escala (Bahnschrift para títulos, mínimos de 12 px, contraste del texto tenue) en `Theme.xaml` | E9; legibilidad al 100 % y al 150 % | Medio | Bajo | Capturas; cálculo de contraste de los pares usados |
| I3 | Página ModLoader: cabecera compacta con chips, filtros plegables, cuadrícula de 3–4 columnas, detalle como cajón, barra del paquete de una fila | E1 | Alto | Medio (es la página con más XAML; los ViewModels no cambian) | Capturas de todos los filtros y estados (`library-*`), prueba manual completa del inventario de la biblioteca |
| I4 | Tarjetas y filas: pastilla de estado solo cuando no es lo normal, sin «Versus ✓», «Sin usar» neutro, «+ Añadir»/«✓ Añadido» | E2 | Alto | Bajo (plantillas) | Capturas `library-selected`, `library-Conflicts`, `library-LocalCapable` |
| I5 | Toasts y progreso determinado (servicio `IToastService` en `UiServices`, cola de hasta 3; `IProgress` desde O6 y el escaneo) | E3 | Alto | Bajo-medio (sustituye la píldora `Status`: se mantiene `Status` como fuente, el toast la muestra) | Capturas con `EITOX_SCREENSHOT_TOAST=1`; prueba manual en sandbox: activar un paquete y ver el porcentaje |
| I6 | Indicador del juego en el lateral y «Jugar» siempre disponible con juego detectado (N-5) | E6, E7 | Medio | Bajo (`CanLaunch` deja de exigir paquete; el tooltip sigue informando) | Capturas; prueba manual con el juego abierto (solo se comprueba el estado, no se instala nada) |
| I7 | Estados vacíos/de análisis en Diagnóstico; «Juego» con filas estructuradas, ruta con mayúsculas, papelera con tamaño | E5 | Medio | Bajo | Capturas `7-Diagnostics`, `6-Game` |
| I8 | Efectos: un halo, sin brillos en navegación/tarjetas; animación del toast | E8, B5 | Medio | Nulo | Capturas; CPU de O5 |

## D. Orden de trabajo (tandas; cada una termina con compilación, `dotnet test`, capturas y medición)

1. **Base y robustez**: C1, C2, C3, C5, C7, C10, C13 → suite en verde, commit por cambio.
2. **Integridad del motor**: C6, C12, C11 → pruebas nuevas.
3. **Optimización**: O1, O2, O3, O4, O6, O7 → mediciones contra la línea base (arranque, escaneo frío, activación en sandbox con SHA-256 del pak).
4. **Interfaz**: C4, C8, C9, O5, I1–I8 → capturas a dos tamaños, prueba manual del inventario.
5. **Verificación y entrega**: scripts de medición a `scripts/medicion/`, `docs/cambios.md`, `ESTADO.md`, `CHANGELOG.md` («Sin publicar»), `EITOX.exe` publicado en el Escritorio, informe antes/después.

Estimación: tandas 1–2 cortas (código pequeño y acotado); tanda 3 media; tanda 4 es la larga (ModLoader concentra el XAML). Cada tanda es un punto de parada natural: se puede aprobar por partes.

## E. Decisiones que necesito de ti antes de empezar

1. **Alcance de la Fase 3/4**: ¿todo el plan, o primero las tandas 1–3 (correcciones y rendimiento) y la interfaz en una segunda aprobación tras ver las mediciones?
2. **Tipografía de títulos**: Bahnschrift (propuesta, del sistema) o mantener Segoe UI Variable Display como hasta ahora.
3. **Toasts**: ¿de acuerdo con que los mensajes de éxito/información desaparezcan solos (5 s) y solo los errores se queden?
4. **«Jugar» sin paquete** (I6): hoy está bloqueado a propósito (N-5). Propongo habilitarlo siempre que el juego esté detectado. ¿Sí?
5. **Papelera**: ¿añadir «Vaciar papelera» (borrado permanente con confirmación) y el aviso de tamaño? Tu PC tiene 2 GB ahí.
6. **Versión**: al cerrar, ¿`0.6.0-beta.2` (misma línea) o `0.7.0-beta.1`? Solo cambia `Directory.Build.props` y el `CHANGELOG`. **Decisión final (revisión de #49):** se queda en 0.6.0, el primer lanzamiento público.
7. **Tag `pre-mejoras`**: hoy es local. ¿Lo subo a `origin` para que el equipo también pueda volver a él?
