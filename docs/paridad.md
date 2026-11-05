# Matriz de paridad funcional

Referencia: `reference/DCE/analisis/INFORME_TECNICO.md` (solo en local, fuera de git). **Estado:**
- ✅ implementado y probado
- 🟡 implementado, pendiente de comprobar en el juego
- ⛔ excluido a propósito
- ⏸ aplazado (información insuficiente)

| Capacidad del programa analizado | ModLoader | Estado | Evidencia |
|---|---|---|---|
| Detectar L4D2 (ruta manual, variable de entorno, registro de Steam, bibliotecas) | `GameLocator`, `SteamLocator` (parser VDF real) | ✅ | `SteamTests`; CLI `detect` en la instalación real |
| Listar addons locales y del Workshop, suscripciones | `LibraryScanner`, `WorkshopSubscriptions` | ✅ | `LibraryScannerTests`; 82 mods reales |
| Leer VPK, metadatos `addoninfo` | `VpkArchive`, `AddonInfo` | ✅ | `VpkTests`; VPK reales validados con CRC (H4) |
| Detectar VPK incompletos | `VpkValidator` (+ CRC opcional) | ✅ | `DetectsTruncatedDownload`, `DetectsCorruptedData` |
| Conflictos entre mods | `ConflictDetector.FindConflicts` | ✅ | `ConflictDetectorTests` |
| Duplicados | `ConflictDetector.FindDuplicates` (por tamaño y SHA-256) | ✅ | `FindsByteIdenticalDuplicatesOnly` |
| Biblioteca, búsqueda, categorías, favoritos, orden | `LibraryStore` | ✅ | `LibraryStoreTests` |
| Vistas previas | `<id>.jpg` del Workshop (H3) + `preview_url` oficial en caché | ✅ | `ScansLocalAndWorkshop…`, `PreviewIsCachedAfterFirstDownload` |
| Activar y desactivar mods (`addonlist.txt`) | `InstallEngine.SetEnabled` (formato conservado byte a byte) | ✅ | `RoundTripsRealFormatByteForByte` |
| Instalar VPK | `PlanInstall` / `Install` (validación, conflictos, espacio, sin sobrescribir) | ✅ | `InstallEngineTests` |
| Eliminar mods | `Uninstall` → papelera recuperable; los del Workshop se derivan a Steam | ✅ | `UninstallRequiresConfirmation…` |
| Fusionar VPK + línea `Game` en `gameinfo.txt` | Modo opcional SearchPath: `VpkMerger` + `GameInfoEditor` (línea marcada) | 🟡 | `MountTests` (reversión byte a byte). Falta prueba en el juego (D1/D2) |
| Copia de `gameinfo.txt` | `BackupStore` con SHA-256 + línea base que nunca se poda | ✅ | `BackupStoreTests` |
| Restaurar el estado original | `RestoreOriginals` (con confirmación) | ✅ | `RestoreOriginalsReturnsBaseline` |
| Limpiar líneas heredadas y huérfanos | Diagnóstico: rutas ajenas rotas, huérfanos en `addonlist`, montaje incoherente | ✅ | `DiagnosticsTests`; caso real H7/H10 |
| Recuperar operaciones interrumpidas | `TransactionJournal` (diario antes de cada paso) + aviso al arrancar | ✅ | `CrashLeavesPendingRecord…` |
| Modpacks: crear, activar, desactivar | `Profile`, `ProfileActivator` (modos Addons y SearchPath) | ✅ | `ProfileActivatorTests` |
| Exportar e importar paquetes | `.mlpack` propio (`modloader.json` v1, SHA-256 por VPK) | ✅ | `PackArchiveTests` (incluye ataques de rutas) |
| Análisis de seguridad de paquetes | `PackArchive.Validate` (rutas, lista blanca, límites, hash, CRC) | ✅ | `RejectsTraversalAndForeignFiles`, `ImportRejectsHashMismatch…` |
| Dependencias | `DependencyResolver` (`addoninfo` + enlaces en la descripción + manuales; cierre transitivo, ciclos) | ✅ | `DependencyResolverTests` |
| Persistencia de los VPK de un modpack | VPK incluidos en el `.mlpack` y extraídos al almacén de ModLoader | ✅ | `ExportImportRoundTrip…` |
| Accesos directos por modpack | `.lnk` con `--activate-profile "<nombre>" --launch` (IShellLink) | 🟡 | Compila y lo usa la interfaz; sin prueba automatizada (COM de escritorio) |
| Descargas del Workshop | Solo vía oficial: Web API + `file_url` HTTPS, verificación completa | ✅ | `WorkshopDownloaderTests`; descarga real con SHA-256 idéntico a la copia de Steam |
| Buscador del Workshop (scraping HTML) | — | ⏸ | Depende de scraping no documentado; se ofrece abrir Steam |
| Gestor de `autoexec.cfg` | `CfgDocument` (bloques gestionados) + presets | ✅ | `CfgDocumentTests`, `ConfigManagerTests` |
| Crosshair | Variables `cl_crosshair_*` con rangos | 🟡 | `CvarTests`. Variables sin verificar en consola (D5) |
| Tercera persona | Bind de `thirdpersonshoulder` + detección de conflictos de teclas | ✅ / 🟡 | `DetectsKeyConflictsAcrossFiles` |
| Viewmodel | — | ⏸ | Sin información verificada (D5) |
| Configuración visual | `fps_max`, `cl_showfps`, `net_graph`, `mat_monitorgamma` (rango del menú) | 🟡 | `CvarTests` |
| Colores de siluetas (glows) | — | ⏸ | No se sabe si las variables están protegidas por `sv_cheats` ni si dan ventaja |
| Sprays: imagen o GIF → VTF/VMT | `Dxt`, `VtfFile` 7.2 (lee 7.0–7.5), `SprayBuilder.BuildForGame`, `BackgroundRemover`, `SprayInstaller` (formato del menú del juego) + `cl_logofile` | ✅ / 🟡 | `SprayTests`, `SprayCreatorTests`. Límite de 512 KB con evidencia parcial (D3) |
| Sprays desde vídeo (ffmpeg) | — | ⏸ | Añadiría 87 MB; se puede incorporar como descarga opcional |
| Diagnóstico y análisis de cierres | `DiagnosticsService`, `CrashAnalyzer` | ✅ | `DiagnosticsTests`; diagnóstico real H10 |
| Discord Rich Presence | — | ⏸ | No forma parte de los requisitos |
| Actualizador | — | ⏸ | Requiere un canal de publicación propio y firma; no hay infraestructura |
| Quitar la visión de infectado | — | ⛔ | Ventaja competitiva injusta |
| Telemetría | — | ⛔ | Privacidad |
| Cierre forzado del juego | Se bloquea la operación y se pide cerrar el juego | ⛔ | `RefusesWhileGameRunning` |
| «Dark Fix» (`video.txt`) | — | ⏸ | Efecto real desconocido |
