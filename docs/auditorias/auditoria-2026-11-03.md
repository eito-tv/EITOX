# Segunda auditoría — EITOX — 2026-11-03

Repo `eito-tv/EITOX` · `main` @ `5835bfc` · 15 commits desde la primera auditoría (`3bd4e51`): 13 de eito-tv y 2 de Juan.
Sigue sin compilarse en esta máquina (no hay SDK de .NET 10). Todo sale de leer el código y el diff. Las cifras de pruebas (307/307) son las de la bitácora, no las he verificado.

## 1. Qué cambió
| Área | Commits | Contenido |
|---|---|---|
| Flujo de equipo | `707d89d`, `ab4d124` (Juan) | `AGENTES.md`, `CLAUDE.md`, `AGENTS.md`, `docs-proyecto/FLUJO_TRABAJO.md`, `ESTADO.md`, `DUDAS.md`, bitácora `docs/cambios.md`, hooks en `.claude/settings.json` |
| Orden y documentación | `3f088df` … `d2b9e89` (Eito) | `_archive/` y `reference/` fuera de git, `CHANGELOG.md`, `docs/WORKFLOW.md`, `EITOX_HANDOFF/BEHAVIOR/REPORT/REVERSE_ENGINEERING.md`, `CONTEXTO_PARA_CLAUDE.md`, `docs/examples/` |
| Producto | `99feca5`, `2c4fbca`, `5835bfc` (Eito) | Paquete «estricto» (`cleanInstall`), limpieza de temporales en `mods\`, límite de 2,5 GB, «Seleccionar todos» sin «Solo si eres Host», modo protegido con el juego abierto, rediseño de la Biblioteca y de Conflictos, `ModListWindow` |
| Build | `99feca5` | Copia automática a `Escritorio\EITOX_Builds` en cada build Release; arreglo de las carpetas `*_wpftmp` |

## 2. El flujo de trabajo: valoración
**Bien:**
- Reglas claras: `pull --ff-only`, nada de `--force` ni `add -A`, sandbox con `MODLOADER_DATA` y una bitácora con formato fijo.
- Eito lo está cumpliendo: cada sesión tiene su entrada en `docs/cambios.md` con validación y pendientes, y los commits van por cambio lógico.
- Hooks sencillos e inofensivos: `git fetch` + `git status` al empezar, y aviso de cambios sin commit al terminar. No ejecutan nada más.
- Decisiones registradas con responsable (`DUDAS.md`, DU1–DU4).

**Huecos (por orden de importancia):**
| # | Problema | Por qué importa | Arreglo mínimo |
|---|---|---|---|
| F-1 | **Sigue sin haber CI** | El flujo se basa en «`dotnet test` en verde», pero solo lo comprueba quien hace el commit. Nada impide subir a `main` algo que no compila | `.github/workflows/ci.yml` en `windows-latest` con `dotnet test -c Release -p:EitoxCopyBuild=false` |
| F-2 | **Todo va directo a `main`**, sin ramas ni PR | Con dos personas y dos agentes, el primero que hace push gana y el otro hace rebase a ciegas. Ya pasó: «rediseño visual» se rebasó sobre «Activar hooks» | Ramas cortas + PR + protección de `main` (exigir CI). El flujo ya prevé ramas en los «cambios grandes» |
| F-3 | **Sin `global.json`** | Las reglas exigen el SDK de .NET 10, pero ninguno queda fijado (aquí ni siquiera hay SDK) | `global.json` con `rollForward: latestFeature` |
| F-4 | **Sin `.gitattributes`** | En el diff, `App.xaml.cs` perdió el BOM de la primera línea: es la deriva de codificación que se avisó en la primera auditoría | `* text=auto` + binarios marcados |
| F-5 | **Demasiados documentos de contexto que se solapan** | `AGENTES.md`, `CLAUDE.md`, `AGENTS.md`, `CONTEXTO_PARA_CLAUDE.md` (248 líneas), `docs/EITOX_HANDOFF.md`, `docs/WORKFLOW.md`, `FLUJO_TRABAJO.md`, `EITOX_REPORT.md`… Ya se contradicen (ver F-6). Cada agente lee unos u otros | Una sola fuente (`AGENTES.md` + `FLUJO_TRABAJO.md`). Convertir `CONTEXTO_PARA_CLAUDE.md` y `EITOX_HANDOFF.md` en anexos o borrarlos. Que `WORKFLOW.md` remita a `FLUJO_TRABAJO.md` |
| F-6 | **Ruta personal en git**, contra su propia regla 5 | Una ruta absoluta de la máquina de un desarrollador en `docs/WORKFLOW.md:6`, `CONTEXTO_PARA_CLAUDE.md:93` y `docs/EITOX_REPORT.md:6,42,52`. Además `WORKFLOW.md` dice que es «la única carpeta de trabajo», lo que no vale para Juan | Hablar de «la raíz del repo», sin ruta absoluta |
| F-7 | **`ESTADO.md` desactualizado** | Fecha 2026-11-01 y sin los cambios del 11-03. Las ramas remotas viejas `feat/rediseno-eitox` y `fix/activar-mods-versus` siguen existiendo | Actualizarlo en cada cierre de sesión. Borrar las ramas |
| F-8 | **Cambio de comportamiento sin cambio de versión** | `99feca5` quita «cada paquete creado en el ModLoader se guarda solo», que `CHANGELOG.md` anuncia como función de la v0.5.0. La versión sigue en 0.5.0 | Abrir `## Sin publicar` en el CHANGELOG y subir a 0.6.0 al publicar |
| F-9 | DU1–DU3 abiertas | Sin lista de integrantes, sin canal y con la lista de «nunca» provisional; el flujo cita un canal que no existe | Cerrarlas (Juan) |

## 3. Hallazgos nuevos en el código
**N-1 (media). El límite de 2,5 GB solo se aplica en la interfaz.** `PackageGuide.MaxRecommendedBytes` bloquea en la Biblioteca y en Paquetes (a través de `Summarize`), pero:
- el acceso directo (`App.xaml.cs:102`) sigue usando `versus.TooLarge` (4 GB);
- el CLI (`modloader-cli versus --activate-compatible`) y el motor (`InstallEngine.Mount`) también usan 4 GB.

Si 2,5 GB es el límite real de memoria del juego, desde el acceso directo o el CLI se puede crear justo el paquete que se quiere evitar.
→ Comprobar 2,5 GB en `ActivateHeadlessAsync` y en el CLI, o decidir de forma explícita que fuera de la interfaz se permite hasta 4 GB.

**N-2 (media). `CleanOrphans` borra o mueve archivos de una carpeta `mods` ajena antes de comprobar si es de EITOX.** `InstallEngine.cs:142-170, 706`
En `Mount` se ejecuta como primer paso, antes de `previous is null && Directory.Exists(MountDir)` (carpeta de otra herramienta, por ejemplo DCE). Consecuencias:
- cualquier `.<algo>.tmp` se **borra definitivamente**, aunque no sea de EITOX (el criterio «empieza por punto y acaba en `.tmp`» no basta);
- los `.tmp`/`.bak` ajenos van a la papelera.

Ninguno de los dos borrados se deshace si la transacción se revierte.
→ Limitar el borrado al patrón exacto que usa `AtomicFile` (`.{nombre}.{guid32}.tmp`) y a `pak01_dir.vpk.modloader-building`, y ejecutar el paso solo si la carpeta es de EITOX (`previous is not null`).

**N-3 (baja-media). Cada build Release toca el Escritorio.** `ModLoader.App.csproj:27-41`
- `RemoveDir` + `Copy` en `Escritorio\EITOX_Builds\EITOX-<versión>` en **todo** build Release sin RID, y eso incluye el `dotnet test -c Release` de `build.ps1`.
- Borra en recursivo lo que haya en esa carpeta.
- Si el Escritorio está en OneDrive, sube unos 100 MB por build.
- En una CI futura escribiría en el escritorio del runner.

→ Ponerlo como opt-in (`EitoxCopyBuild == 'true'`) o hacerlo solo desde `build.ps1`.

**N-4 (baja). La vigilancia del juego puede morir sin avisar.** `Shell.cs`: `_ = State.WatchGameAsync()` es fire-and-forget sin `try/catch`. Si `Process.GetProcessesByName` lanza una excepción una vez, el bucle termina y `GameRunning` se queda con el último valor: los botones pueden quedar bloqueados («Cierra L4D2») o permitidos. El motor vuelve a comprobarlo con `EnsureGameClosed`, así que no hay riesgo para los datos.
→ Envolver la consulta en `try/catch` y seguir el bucle.

**N-5 (baja). «Jugar» exige tener paquete.** `CanLaunch = GameFound && HasPackage && !GameRunning`: quien solo usa addons normales no puede lanzar el juego desde EITOX. Si es intencionado, conviene documentarlo; si no, quitar `HasPackage`.

**N-6 (baja). La barra de peso suma también lo que no entrará en el paquete.** `SelectedBytes = Chosen().Sum(...)` incluye los mods marcados que no son compatibles con Versus (`Create` los filtra después), y el resumen usa `plan.TotalBytes`. Pueden no coincidir: la barra dice «Supera 2,5 GB» y el resumen no, o al revés.
→ Calcular la barra con `Chosen().Where(m => m.VersusCompatible)`.

**Bien hecho en esta tanda:**
- `cleanInstall` está en el planificador, que es puro y tiene pruebas, no en la interfaz.
- Los «Solo si eres Host» quedan fuera de «Seleccionar todos».
- Conflictos solo bajo demanda (arranque más rápido).
- Arreglo de las `*_wpftmp`.
- 7 pruebas nuevas en `CleanPackageTests`.
- No se tocó la instalación real (SHA-256 comprobado, según la bitácora).

## 4. Hallazgos de la primera auditoría
`Backup`, `Modpacks`, `Vpk`, `Library` y `Core` **no han cambiado** desde `3bd4e51`. Todos siguen abiertos:

| # | Hallazgo | Estado |
|---|---|---|
| H-1 | Si un remontaje falla, queda el pak nuevo con el marcador antiguo (`InstallEngine.Mount`) | Abierto (`Mount` solo ganó el paso `CleanOrphans`) |
| H-2 | `Dispose` oculta el error original; transacción `Pending` eterna | Abierto |
| H-3 | Inyección de argumentos en el acceso directo (`PackagesViewModel.cs:453`) | Abierto |
| H-4 | Registro de propiedad fuera de la transacción | Abierto |
| H-5 | Importar `.mlpack` con nombres duplicados deja huérfanos | Abierto |
| H-6 | Un JSON corrupto tumba Paquetes y la Papelera | Abierto |
| H-7 | `ReadEntry` sin límite de tamaño (memoria) | Abierto |
| H-8 | Papelera sin límite | Abierto |
| H-9 | `.part` y caché de vistas previas | Abierto |
| H-10 … H-15 | Menores (TOCTOU, `.vmt`, nombres reservados, User-Agent, marca mezclada, versión en 4 sitios) | Abiertos |

Ojo: el informe de la primera auditoría no está en el repo (se dejó fuera del repo), así que Eito no lo conoce. Conviene subirlo como `docs/auditorias/auditoria-2026-11-01-b.md` o pasar los H-* a `ESTADO.md`.

## 5. Prioridad sugerida
1. **F-1 + F-3 + F-4** (CI, `global.json`, `.gitattributes`): media hora y protege todo lo demás.
2. **F-2:** ramas + PR para lo que toque `Install`, `Backup` o `Modpacks`.
3. **H-1, H-3, N-2** (coherencia del paquete, inyección, borrado en carpeta ajena).
4. **N-1:** decidir el límite real (2,5 GB o 4 GB) y aplicarlo en un solo sitio.
5. **F-5 / F-6 / F-7:** limpiar documentos y rutas personales.
6. El resto, cuando se toque ese código.
