# Auditoría de lo nuevo de Eito — 2026-11-12

> **Nota (2026-12-06):** auditoría de Juan sobre #43 y #45, escrita para él (de ahí el «tú») y guardada aquí tal cual el 2026-12-06; hasta entonces estaba fuera de git. Las citas `archivo:línea` son de `4c696ae` y pueden no coincidir con `main`. Seguimiento: E-2 y E-5 en #46; E-1 y E-7 en #47 ([ADR 0004](../adr/0004-vision-de-infectado-y-null-movement.md)); E-9 a E-19 en #48, salvo E-18 (probar en partida). E-8 sigue pendiente, y E-3, E-4 y E-6 se deciden en el issue #15 ([ESTADO.md](../../ESTADO.md)). La siguiente es [auditoria-2026-11-13.md](auditoria-2026-11-13.md).

Solo lectura. Sha auditado: `4c696ae` (main). Todas las citas `archivo:línea` son de ese sha.

## 1. Resumen

| | |
|---|---|
| Rango auditado | `3aad2c8..4c696ae` (base: tu PR #42, el último tuyo en main) |
| Entrada | **Por PR, sin push directo a main.** #43 `feat/sprays-motor-calidad` → `61fd86f` (squash, CI en verde) y #45 `feat/eitox-beta` → `4c696ae` (squash). Las dos las fusionó `JuanVelasco-tsx`. Los padres de cada commit de main son lineales (`61fd86f`←`3aad2c8`, `4c696ae`←`61fd86f`). |
| Ramas de Eito sin fusionar | `feat/eitox-beta` (árbol idéntico a `4c696ae`: `b6b7501…`), `feat/herramientas-autoexec` y `feat/sprays-capas-marcos` (PR #44 cerrado): sus commits están dentro del squash de #45. `feat/rediseno-eitox` es del 2026-11-01, anterior al rango. |
| CI | PR #45: **CI failure** (2026-11-12 20:58). Main tras fusionar: **CI failure** (21:16). Se fusionó con la CI en rojo. |
| Build (worktree en `4c696ae`) | `Compilación correcta. 0 Advertencia(s) 0 Errores` |
| Tests | `Con error: 3, Superado: 514, Omitido: 0, Total: 517` (las mismas 3 fallan en la CI de GitHub) |
| Tamaño | 84 archivos, +19 262 / −996 (`61fd86f`: 16 archivos, +1 734/−416; `4c696ae`: 78 archivos, +17 532/−584). ~7 900 líneas son textos de licencias en `licenses/`. |
| Pruebas | +65 atributos `[Fact]/[Theory]`, 0 borrados, ningún `Skip`. 6 pruebas de sprays se renombraron y reescribieron porque cambió el comportamiento (sin «Brillo Neón», 510 KB, lados que no son potencia de dos). Nuevas: `AutoexecTests.cs` (31), `SprayQualityTests.cs` (23), `DataFolderMigrationTests.cs` (6). Sin pruebas: `SubjectSegmenter`, `FeedbackViewModel`, `AppEdition`, el instalador y los ViewModels de Herramientas. |

Pruebas que fallan (resultado literal):
- `AutoexecDocumentTests.OnlyTheManagedLineChanges`: `Expected: "cl_crosshair_green 0"` / `Actual: "cl_crosshair_green 0\r"`
- `AutoexecDocumentTests.UpdatesExistingValueInPlaceWithoutDuplicates`: `Not found: "\ncl_crosshair_red 10\n"`
- `AutoexecServiceTests.ImportReplaceKeepsTheSprayBlock`: `Expected start: "fps_max 200\n"`, recibido `"fps_max 200\r\n\r\n// >>> ModLoader:spray (ge"···`

Causa: `.gitattributes` fija `*.cs text eol=crlf`, así que el texto de ejemplo (`SampleAutoexec.Text`, un literal `"""` en `AutoexecTests.cs:14`) sale con CRLF al hacer checkout, y las pruebas esperan `\n`. El código conserva bien el CRLF (igual que `GameInfoEditor`). **El error está en las pruebas, no en el producto.**

## 2. Hallazgos

| ID | Severidad | Archivo:línea | Qué pasa | Arreglo propuesto | ¿Bloquea v0.6.0? |
|---|---|---|---|---|---|
| E-1 | Crítica | `src/ModLoader.Config/InfectedVisionManager.cs:55-75`, `src/ModLoader.App/ViewModels/ToolsViewModel.cs:433`, `src/ModLoader.Diagnostics/DiagnosticsService.cs:288` | Herramientas → «Visión de infectado» renombra `materials/correction/infected.raw`, `ghost.raw`… para quitar el filtro naranja y azul. El ADR la excluye de forma expresa: `docs/adr/0001-stack-y-decisiones-base.md:15` «Excluidas: quitar la visión de infectado…». Choca también con `README.md:21` («No incluye funciones que den ventaja»). El texto anterior de Diagnóstico decía que «es una ventaja injusta en Versus y algunos servidores lo sancionan»; ahora es `Severity.Info` y remite a Herramientas. Está visible también en la edición Beta (`Shell.cs`: `Tools` está en las dos listas de `NavPages`). | Quitar el módulo (o desactivarlo en las dos ediciones) y devolver a Diagnóstico el aviso como `Warning`. Si el equipo quiere la función, hay que cambiar el ADR con una decisión DU, no por la vía de los hechos. | Sí |
| E-2 | Alta | `tests/ModLoader.Tests/Config/AutoexecTests.cs:143`, `:157`, `:458`; `docs/cambios.md:23` | 3 pruebas fallan en local y en la CI (sección 1). La bitácora dice «Validación: 517/517 pruebas», pero eso solo pasa con un checkout en LF. Main está en rojo. | En las pruebas, normalizar el ejemplo (`SampleAutoexec.Text.ReplaceLineEndings("\n")`) o comparar sin depender del final de línea. No tocar el código, que conserva CRLF a propósito. | Sí |
| E-3 | Alta | `LICENSE.txt:3`, `LICENSE.txt:13`, `Directory.Build.props:15`, `CREDITOS.md:4-8`, `src/ModLoader.App/Infrastructure/Branding.cs:37-38` | Cambio de licencia y autoría sin decisión registrada: `docs/LICENCIA.txt` («ModLoader contributors») pasa a `LICENSE.txt` con «Copyright (c) 2026 Eito. Todos los derechos reservados.» y «El código fuente de EITOX es privado». `Company`/`Copyright` = Eito. El milestone v0.6.0 se llama «Lanzamiento público» y tiene #13 (preparar el repo para hacerlo público). La bitácora lo llama «borrador para revisar». | Decidirlo entre los dos (DU nueva en `DUDAS.md`) antes de publicar: titularidad, licencia y si el repositorio sale público. | Sí |
| E-4 | Alta | `src/ModLoader.Config/Autoexec/*.cs` (8 archivos nuevos), `src/ModLoader.App/ViewModels/ToolModules.cs`, `ToolsViewModel.cs`, `Views/ToolsPage.xaml(.cs)` | El constructor de autoexec es el issue #18, del milestone **v0.7** y asignado a ti. Entró en la v0.6.0 (unas 3 500 líneas) y sustituye la Herramientas anterior. Técnicamente está bien hecho: escribe por `TransactionJournal` con respaldo base (`AutoexecService.cs:293`), solo toca las líneas de cada módulo, limita la importación a .cfg/.txt de 1 MB (`AutoexecService.cs:199`) y valida los binds contra comillas, saltos de línea y `;` (`Modules.cs:511-517`). | Pasarlo a la v0.7 (ocultarlo en la v0.6.0 o revertirlo de main) y acordar con Eito quién sigue con #18. | Sí (decisión de alcance) |
| E-5 | Media | `scripts/pruebas/preparar.ps1:54-57`, `scripts/pruebas/danar.ps1:29` | El cambio de nombre rompe el kit de pruebas #35: `preparar.ps1` busca `ModLoader.exe`, pero ahora se compila `EITOX.exe`. La primera protección de `danar.ps1` compara con `%LOCALAPPDATA%\ModLoader`, que ya no es la carpeta real. La segunda (el archivo de marca de `preparar.ps1`) sigue protegiendo, así que hoy no hay riesgo para los datos. Además, `EITOX_DATA` tiene prioridad sobre `MODLOADER_DATA` (`DataFolderMigration.cs:49`), y el kit solo fija la segunda. | Actualizar el kit: buscar `EITOX.exe`, usar `%LOCALAPPDATA%\EITOX` y fijar `EITOX_DATA`. Actualizar también `scripts/pruebas/LEEME.md:12,48,52,63,70`. | Sí (#35 está en el milestone) |
| E-6 | Media | `src/ModLoader.Core/DataFolderMigration.cs:46-98`, `src/ModLoader.Core/AppDataPaths.cs:19-24`, `installer/EITOX.iss:117-133` | El issue #12 (H-14, tuyo, v0.6.0) queda resuelto de hecho sin cerrar la decisión: la carpeta de datos se renombra a `%LOCALAPPDATA%\EITOX` y el AppId del instalador es nuevo (el issue pedía no cambiarlo), y el instalador ejecuta en silencio el desinstalador antiguo. Revisado: el traslado no sobrescribe datos (`BothExist`), los registros guardan rutas relativas (`BackupEntry.StoredName`), el desinstalador antiguo no borraba datos (`ModLoader.iss` de `3aad2c8` no tiene `[Code]` ni `UninstallDelete`) y hay 6 pruebas. | Aceptar o rechazar la solución en #12 y cerrarlo con la decisión. | Sí (hay que decidir antes de publicar) |
| E-7 | Media | `src/ModLoader.Config/Autoexec/Modules.cs:364-375` | El módulo Controles escribe un script de «null movement» (alias `+mfwd`…). Es un tipo de script que algunas comunidades consideran ventaja. Sin confirmar si choca con la regla «nada que dé ventaja»: no hay ninguna decisión escrita sobre él. | Decisión DU antes de publicarlo. | No |
| E-8 | Media | `src/ModLoader.App/Infrastructure/SubjectSegmenter.cs:53-94`, `src/ModLoader.App/ViewModels/SprayCreatorViewModel.cs:1660-1696` | Quitar el fondo con IA (#17, milestone v0.7) descarga un modelo de 176 MB desde Hugging Face. La descarga y la inferencia ONNX están en `ModLoader.App`, y la regla de diseño dice que la interfaz solo habla con `ModLoader.Services`. La parte buena: pide confirmación antes de descargar, la revisión está fijada y comprueba el SHA-256 antes de mover el archivo. | Pasar a la v0.7 con las capas, marcos y texto, y mover la descarga a un servicio. | No |
| E-9 | Baja | `src/ModLoader.Core/AppDataPaths.cs:19-24`, `src/ModLoader.Cli/Program.cs:51` | `eitox-cli detect` y `diagnose`, anunciados como solo lectura, renombran `%LOCALAPPDATA%\ModLoader` la primera vez que se ejecutan (`ModLoaderContext.Create()` → `AppDataPaths.Default()` → `Directory.Move`). | Migrar solo desde la app, o avisarlo en la ayuda del CLI. | No |
| E-10 | Baja | `src/ModLoader.Config/Autoexec/AutoexecService.cs:336-345` | El JSON de estado nuevo (`eitox-estado.json`) solo captura `JsonException`: un `"Applied": null` lanza `ArgumentNullException` en la línea 338, y un `IOException` tampoco se captura. No sigue el patrón tolerante de #26 (copia del dañado y empezar de cero). | Tratar `Applied` nulo y capturar `IOException`, guardando una copia del archivo dañado. | No |
| E-11 | Baja | `SprayCreatorViewModel.cs:3176`, `:3244`; `AutoexecService.cs:94`; `ToolsViewModel.cs:273-275` | Dos sistemas escriben `autoexec.cfg`: equipar un spray pasa por `ConfigManager.ApplyBlock`, que no actualiza `LastWrittenSha`, así que después Herramientas avisa por error «El autoexec cambió fuera de EITOX». | Que `AutoexecService` reconozca los bloques protegidos o que el spray escriba a través de él. | No |
| E-12 | Baja | `AutoexecService.cs:276` | «Importar (reemplazar)» une con `\n` un texto que puede estar en CRLF y deja finales de línea mezclados (el juego lo tolera). | Usar el final de línea del documento. | No |
| E-13 | Baja | `SubjectSegmenter.cs:41`, `:58`, `:71-80`; `SprayCreatorViewModel.cs:1689` | La descarga no tiene tope mientras lee (el tamaño solo se comprueba al final), no tiene timeout (`InfiniteTimeSpan`) y no se puede cancelar. `IsInstalled` solo compara el tamaño, no el hash, antes de cargar el modelo. | Cortar la descarga si pasa de `FileSize`, pasar un `CancellationToken` y comprobar el hash una vez antes de cargarlo. | No |
| E-14 | Baja | `SprayCreatorViewModel.cs:777`, `:794-803` | Pegar una imagen decodifica el portapapeles entero antes de `LimitSize`, sin el límite de píxeles que sí tienen los archivos (`GifPixelBudget`, línea 235). Si falla la decodificación, el error acaba en el manejador global (`App.xaml.cs:185`) y el usuario no ve ningún aviso. | Comprobar el ancho por el alto antes de `ToRgba` y capturar `FormatException`/`NotSupportedException` con un mensaje. | No |
| E-15 | Baja | `CHANGELOG.md:5`, `CHANGELOG.md:12`, `src/ModLoader.App/app.manifest:3`, `docs/hallazgos.md:35`, `docs-proyecto/LEEME.md:8,18` | Versiones y documentos desincronizados: el CHANGELOG no tiene 0.6.0-beta.1 y sigue anunciando «Brillo Neón», que #43 quitó. `app.manifest` vuelve a escribir la versión a mano (`0.6.0.1`, la regresión de H-15). D3 dice 511 KB y el código usa 510. El mapa del proyecto sigue diciendo `modloader-cli` y `ModLoader.iss`. | Actualizar el CHANGELOG, dejar la versión del manifest en `1.0.0.0` (o generarla) y corregir D3 y LEEME. | No |
| E-16 | Baja | `CREDITOS.md:7`, `Branding.cs:38` | Tu apellido aparece como «Velazco». | Corregirlo (queda dentro de E-3). | No |
| E-17 | Baja | `src/ModLoader.App/App.xaml.cs:265-266`, `:463-487` | El modo de capturas `EITOX_SCREENSHOT_TOOLS=apply` aplica binds, glows y mira en el autoexec del juego que detecte. El comentario dice «sandbox games only», pero el código no lo comprueba. | Negarse a ejecutarlo si no hay `EITOX_DATA`/`MODLOADER_DATA` y `L4D2_DIR`. | No |
| E-18 | Baja (sin confirmar) | `src/ModLoader.Sprays/VtfFile.cs:88-93` | Ahora los sprays salen con lados que no son potencia de dos (1020, 720, 252…, sin mipmaps). Solo hay evidencia de que funcionan sprays de terceros de 1020×1024 (D3). Ningún spray de EITOX con esos tamaños se ha probado en una partida. | Probar en partida (sandbox) antes de publicar. | No |
| E-19 | Baja (sin confirmar) | `src/ModLoader.App/ViewModels/FeedbackViewModel.cs:110` | `explorer.exe` recibe la ruta de registros sin comillas. Con un nombre de usuario con espacios podría abrir otra carpeta. No lo verifiqué ejecutándolo. | Pasar la ruta entre comillas, igual que en `ToolsViewModel.cs:482`. | No |

### 3b. Seguridad y datos (resumen de lo revisado)
- **Escrituras en la carpeta del juego:** solo en `InfectedVisionManager` (E-1), `AutoexecService` y `SprayInstaller`, las tres por `TransactionJournal`. Fuera del juego: la carpeta de datos (modelo, estado de Herramientas, migración) y el Escritorio (`FeedbackViewModel.cs:96-100`, reporte `.txt`).
- **Path traversal:** no encontré. Los nombres de spray pasan por `[^a-z0-9_\-]` (`SprayBuilder.cs:313-318`), la ruta del autoexec es fija (`GameInstallation.cs:22`) y la importación solo lee.
- **Entradas sin límite de tamaño:** el portapapeles (E-14), la descarga del modelo (E-13) y `AutoexecDocument.Load` (lee el autoexec del juego sin tope, riesgo bajo). Imágenes de archivo: límite de 48 Mpx y 500 fotogramas; vídeo: 10 s y 512 px; importar .cfg: 1 MB.
- **Procesos:** solo `explorer.exe` (`ToolsViewModel.cs:482`, `SprayCreatorViewModel.cs:3418/3435`, `FeedbackViewModel.cs:110`). `build.ps1` añade `signtool` con `EITOX_SIGN_ARGS -split ' '` (solo en compilación, con `-Sign`).
- **Excepciones tragadas:** ningún `catch` genérico sin filtro en los archivos cambiados.
- **gameinfo.txt:** sin cambios de lógica. `GameInfoEditor.cs` no se tocó; en `DiagnosticsService.cs` solo cambian textos (y la severidad de E-1).
- **Recursos binarios nuevos:** `assets/eitox.ico` (icono de 9 tamaños) y 4 `.bmp` del asistente del instalador. Los tamaños coinciden con sus cabeceras; no hay scripts ni ejecutables.

### 3c. Conversor de sprays
- **Validación de la entrada:** extensión (`IsSupportedImage`), decodificación WIC con presupuesto de píxeles y de fotogramas, y `LimitSize` al lado máximo (`SprayCreatorViewModel.cs:1071-1078`, `:1278-1300`). El portapapeles queda sin presupuesto (E-14).
- **Dónde escribe:** `materials/vgui/logos/custom/<n>.vtf/.vmt` y `materials/vgui/logos/UI/<n>.vmt/.vtf` (`SprayInstaller.cs:118-139`) y el bloque `ModLoader:spray` del autoexec (`cl_logofile`) a través de `ConfigManager`.
- **Deshacer:** `Remove` manda los archivos a la papelera; solo reemplaza sprays propios (`SprayInstaller.cs:105-116`). Los VMT que la 0.6.0 dejó en solo lectura se desbloquean antes de escribir; ya no se vuelven a proteger.
- **Si falla a mitad:** la escritura y el registro van en un mismo `tx.Step`, y el journal revierte. El desbloqueo de solo lectura (línea 121) se hace antes de abrir la transacción y no se revierte (sin impacto real).
- **Cambios de este rango:** el límite pasa a 510 KB, el material a `LightmappedGeneric` (sin «Brillo Neón»), lados múltiplos de 4 sin potencia de dos (E-18), sangrado de color bajo la transparencia contra los halos (`VtfFile.cs:141-143`), capas Imagen/Marco/Texto, fondo plano y quitar el fondo con IA (E-8). Los borradores viven solo en memoria.

### 3d. Alcance

| Parte | Milestone |
|---|---|
| #43 «motor de calidad» de sprays (510 KB, material del juego, sin halos, editor sencillo) | v0.6.0: mejora la Spray Maker ya incluida en la 0.6.0 |
| Identidad EITOX, instalador nuevo, migración de datos, edición Beta/Full, Feedback | v0.6.0 (#12, #15), pendiente de tu decisión (E-6) |
| Licencia, créditos y copyright | v0.6.0 (#13, #15), pendiente de decisión (E-3) |
| Herramientas: constructor de autoexec | **v0.7** (#18), adelantado (E-4) |
| Sprays: capas, marcos RGB, texto, fondo, IA | **v0.7** (#17), adelantado (E-8) |
| Visión de infectado | Ningún milestone: excluida por el ADR (E-1) |

### 3f. Flujo de trabajo
- `docs/cambios.md`: 7 entradas nuevas con la línea `Agente · Rama · Commits`. La validación «517/517» no se cumple (E-2).
- Coautoría de IA: ninguna línea `Co-authored-by`/Claude/Anthropic en los commits de main ni en los de las ramas de Eito. `CREDITOS.md` menciona herramientas de IA, pero eso no es coautoría de commits.
- Versiones: E-15.
- Rutas personales o secretos: `grep` del diff añadido (`C:\Users`, SteamID `7656119…`, `api_key`, `token`, `password`, correos): sin coincidencias.

## 3. Regresiones (3a)
- CRLF de `GameInfoEditor.cs`: **OK** (archivo sin cambios; pasan las pruebas de Install).
- `CleanOrphans` (N-2): **OK** (`InstallEngine.cs` solo cambia un texto en la línea 173).
- Argumentos del acceso directo (H-3): **OK** (`PackagesViewModel.cs` y `ShortcutService` sin cambios). Aparte: los accesos creados antes del cambio de nombre apuntan a `ModLoader.exe`, que el instalador nuevo desinstala, así que dejan de funcionar (lo reconoce `docs/cambios.md:24`). La 0.6.0 no llegó a publicarse, así que solo afecta a quien la probó.
- Límites de `ReadEntry` (H-7): **OK** (`src/ModLoader.Vpk` sin cambios; el código nuevo solo usa `VpkArchive.Open` y `Entries`, en `InfectedVisionManager.cs:138`).
- Orden transaccional de `Mount` (H-1): **OK** (sin cambios de lógica).
- Parseo tolerante de los JSON de perfiles, biblioteca y propiedad: **OK** (`Modpacks`, `Library` y `Install` sin cambios). El JSON nuevo de Herramientas no es tolerante del todo (E-10).

## 4. Choques con tu trabajo
Archivos que tocasteis los dos (#37, #39, #41 y #42 frente a #43 y #45): `docs/cambios.md`, `src/ModLoader.App/App.xaml.cs`, `Infrastructure/Branding.cs`, `Infrastructure/UiServices.cs`, `ViewModels/GameViewModel.cs`, `ViewModels/HomeViewModel.cs`, `ViewModels/Shell.cs`, `ViewModels/SprayCreatorViewModel.cs`, `ViewModels/ToolsViewModel.cs`, `Views/LibraryPage.xaml`, `Views/Pages.xaml`.
- Lo que añadiste en #37 y #42 sigue en `4c696ae`. La única línea que se perdió es tu texto «Bloques de EITOX en autoexec.cfg» (`ToolsViewModel.DescribeBlocks`), porque Eito reescribió esa pantalla entera.
- Issues tuyos que pisa: #12 (E-6), #18 (E-4) y #35 (E-5). También #13 y #15 por la licencia (E-3).
- No tienes ramas locales sin fusionar: `fix/ventana-vanilla` ya está en main (#42) y el árbol de trabajo estaba limpio.

## 5. Recomendación
Pedir cambios a Eito y separar: que la v0.6.0 lleve #43, la identidad, el instalador y la migración (si apruebas #12) y el arreglo de las 3 pruebas; que Herramientas/autoexec (#18) y las capas e IA de sprays (#17) pasen a la v0.7; que se quite «Visión de infectado» (ADR-0001), y que la licencia y los créditos se decidan entre los dos antes de publicar.

---
*Sin revisar: la interfaz XAML línea a línea (`ToolsPage.xaml`, `SprayCreatorPage.xaml`), la lectura de binarios de `GameCommandCatalog` y el comportamiento en una partida real (prohibido en esta tarea).*
