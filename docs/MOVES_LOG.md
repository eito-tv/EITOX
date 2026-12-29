# Registro de movimientos

Movimientos de carpetas y archivos del proyecto, el más reciente arriba. Las rutas personales se escriben como `%USERPROFILE%`; `<repo>` es la carpeta del repositorio y `<archivo>` es `<repo>\..\_archive-ModLoader` (fuera del repositorio desde el 2026-11-26).

## 2026-12-27 — Copias viejas del código

**Motivo:** lo pidió Eito. Antes se comprobó que casi todo es idéntico a lo actual o está en el historial de git; lo único distinto se conserva.

| Qué | Destino |
|---|---|
| En `C:\Respaldos\EITOX-migracion-2026-12-15\copia\`: `ModLoader` (307 MB), `ModLoader-alto` y `EITOX_Builds` | Papelera; la nota `CLAUDE.local.md`, única, pasa a `C:\Respaldos\EITOX-migracion-2026-12-15\CLAUDE.local-antes.md` |
| `<archivo>\2026-11-02_copias-paralelas` y `2026-11-02_capturas-0.1` (versión 0.1) | Papelera |

**Se conserva:** `EITOX-todas-las-refs.bundle` (todo el historial, verificado), los inventarios, las notas y `copia\claude-proyecto`. De `reference/`, que no está en git, queda solo la copia de `<repo>`.

**Sin vuelta atrás:** el mismo día Eito pidió vaciar de la Papelera todo lo de EITOX (26 elementos, 7,3 GB), también lo de la entrada siguiente. El código y el historial siguen en git y en el bundle.

## 2026-12-27 — Una sola copia de EITOX en el equipo de Eito

**Motivo:** lo pidió Eito: solo la última versión, sin copias viejas. Queda `%USERPROFILE%\Desktop\EITOX.exe`, que crea y renueva `C:\Proyectos\EITOX\actualizar-escritorio.ps1` desde `origin/main`.

| Qué | Destino |
|---|---|
| `C:\Proyectos\EITOX\Builds\` e `Instaladores\` | Papelera |
| `<archivo>\2026-11-02_builds-anteriores` (0.1.0 a 0.4.0) | Papelera |
| `<repo>\build` (se regenera) | Papelera |
| `C:\Respaldos\_respaldo-ModLoader-2026-12-10\escritorio-EITOX-2026-11-27` (solo un `EITOX.exe`) | Papelera |
| `%USERPROFILE%\Downloads\EITOX-Setup-0.6.0-beta.1.exe` y `beta.2.exe` | Papelera |
| `%LOCALAPPDATA%\Programs\EITOX` (beta.2 instalada) y su acceso del menú Inicio | Papelera; retirada su entrada de «Aplicaciones instaladas» |
| En `C:\Respaldos\EITOX-migracion-2026-12-15\copia\`: `ModLoader\build`, `ModLoader-alto\build` y las compilaciones e instalador de `EITOX_Builds` | Papelera; el resto del respaldo, igual (3.281 archivos) |
| `C:\workspace\EITOX-UI` (propuesta de interfaz del 2026-12-15, sin aplicar) | Parche, capturas y nota en `<archivo>\2026-12-15_propuesta-interfaz`; el resto, a la Papelera |
| Worktree `C:\Proyectos\EITOX\repo-alto` | `git worktree remove`; su rama queda como etiqueta `archivo/fix/revision-juan-49-alto` |
| `<repo>\docs\archivo\` (`cambios-historico.md` y `contexto-v0.5.md`, nunca estuvieron en git) | `<archivo>\2026-12-27_docs-historicos\`, mismo SHA-256 |

**Sin tocar:** `%LOCALAPPDATA%\EITOX` (688 archivos antes y después), `reference/`, el stash y el código, historial, notas y `reference\` del respaldo `C:\Respaldos\EITOX-migracion-2026-12-15`.

**Cómo deshacerlo:** lo de la Papelera ya se borró para siempre (ver la entrada anterior); el worktree, con `git worktree add -b fix/revision-juan-49-alto ..\repo-alto archivo/fix/revision-juan-49-alto`.

## 2026-12-15 — El proyecto en una sola carpeta en el equipo de Eito

**Antes de mover:** `main` en `a38cf3c`, al día con `origin/main`; 1 stash y archivos sin seguimiento en `docs/`. Respaldo completo fuera del proyecto (`C:\Respaldos\EITOX-migracion-2026-12-15\`): copia de todo lo que se movía comprobada archivo por archivo con SHA-256, `git bundle --all` (50 referencias, incluido `refs/stash`) y el estado de git antes y después. Nada pasó por git: es un cambio de carpetas del equipo, no del repositorio.

| # | Origen | Destino | Archivos | Motivo |
|---|---|---|---:|---|
| 1 | `C:\REA-Projects\software\ModLoader` | `C:\Proyectos\EITOX\repo` | 6.836 | Una sola carpeta de trabajo, ruta corta y junto a los demás proyectos. Mismo disco: renombrado, sin copia |
| 2 | `C:\REA-Projects\software\ModLoader-alto` (worktree de `fix/revision-juan-49-alto`) | `C:\Proyectos\EITOX\repo-alto` | 926 | Va con el repo; enlace rehecho con `git worktree repair` |
| 3 | `C:\REA-Projects\software\_archive-ModLoader` | `C:\Proyectos\EITOX\_archive-ModLoader` | 80 | Sigue siendo `<repo>\..\_archive-ModLoader`, como dice `FLUJO_TRABAJO.md` |
| 4 | `C:\REA-Projects\software\_respaldo-ModLoader-2026-12-10` | `C:\Respaldos\_respaldo-ModLoader-2026-12-10` | 12 | Respaldo: fuera del proyecto |
| 5 | `%USERPROFILE%\Desktop\EITOX_Builds\EITOX-<versión>` (0.5.0, 0.6.0, 0.6.0-beta.1) | `C:\Proyectos\EITOX\Builds\` | 69 | Compilaciones fuera del repo |
| 6 | `%USERPROFILE%\Desktop\EITOX_Builds\EITOX-Setup-0.5.0.exe` | `C:\Proyectos\EITOX\Instaladores\` | 1 | Instaladores aparte |
| 7 | `%USERPROFILE%\Desktop\EITOX_Builds\pruebas-menu-principal` | `C:\Proyectos\EITOX\Pruebas\` | 5 | Material de pruebas manuales |

**Ediciones:** ninguna de código. Fuera de git: variable de usuario `EitoxBuildsDir=C:\Proyectos\EITOX\Builds` (la lee `ModLoader.App.csproj`; sin ella sigue siendo `Escritorio\EITOX_Builds`, así que nada cambia para el resto del equipo), `CLAUDE.local.md` y la memoria local de Claude Code copiada a la clave de la nueva ruta.

**Verificación:** los 7.929 archivos movidos tienen el mismo SHA-256 que antes; `git fsck` sin errores; referencias, stash, estado y configuración de git iguales salvo las rutas de los worktrees. `dotnet test` 599/599 antes y después; `build.ps1` completo (pruebas Release, publicación e instalador) sin errores; `EITOX.exe --screenshots` con `EITOX_DATA` y un `L4D2_DIR` de prueba genera las 22 capturas.

**Sin mover:** quedan vacías y sin borrar `C:\REA-Projects\software` y `%USERPROFILE%\Desktop\EITOX_Builds`, y la memoria y sesiones antiguas de Claude Code en su clave anterior.

**Cómo deshacerlo:** devolver cada destino a su origen con `Move-Item`, ejecutar `git -C C:\REA-Projects\software\ModLoader worktree repair C:\REA-Projects\software\ModLoader-alto` y borrar la variable `EitoxBuildsDir`. Si algo faltara, la copia y el bundle del respaldo lo recuperan.

## 2026-12-06 — Un solo sitio para documentos y `AGENTS.md` como contexto

**Antes de mover:** rama `docs/estructura-final` desde `main` (`c76c584`), limpia. Todo con `git mv` (historial conservado); nada sale del repositorio.

| # | Origen | Destino | Motivo |
|---|---|---|---|
| 1 | `docs-proyecto/` (con `chat/`) | `docs/equipo/` | Una sola carpeta de documentos en la raíz |
| 2 | `AGENTES.md` | `AGENTS.md` (sustituye al puntero que había) | Nombre estándar que Codex, Cursor y otros leen solos; ya no hay dos archivos casi iguales |
| 3 | `docs/banner-propuestas/` | `docs/planes/banner-propuestas/` | Material de una decisión ya cerrada (#52), junto a los planes |

**Ediciones:** enlaces y rutas en los documentos vigentes, `CLAUDE.md` (`@AGENTS.md`), el hook `Stop` de `.claude/settings.json`, `.githooks/commit-msg` y `pre-push`, el workflow «Autoría de commits», `.gitignore` y la carpeta por defecto de `scripts/arte/banner_eitox.py`. La bitácora, las auditorías, este registro y `chat/hechos/` conservan las rutas antiguas como historia (sus enlaces sí se corrigen).

**Cómo deshacerlo:** revertir el commit del PR.

## 2026-11-26 — Documentación agrupada y `_archive` fuera del repositorio

**Antes de mover:** rama `docs/reorganizar-carpeta` desde `main` (`d726a27`), limpia. Dentro de git todo se movió con `git mv` (historial conservado) o se archivó tras copiar el archivo y comprobar su SHA-256.

| # | Origen | Destino | Motivo |
|---|---|---|---|
| 1 | `<repo>\_archive\` (4 carpetas: 75 archivos, 1.027.892.002 bytes; incluye un `.git` viejo en `2026-11-02_copias-paralelas`) | `<archivo>\` | Que ningún agente lea copias ni documentos viejos dentro del repo. Mismo disco: renombrado, sin copia |
| 2 | `CONTEXTO_PARA_CLAUDE.md`, `docs/EITOX_HANDOFF.md`, `docs/EITOX_REPORT.md`, `docs/WORKFLOW.md` | `<archivo>\2026-11-26_reorganizacion\` (y fuera de git) | Contextos de la 0.5.0 duplicados; `WORKFLOW.md` se fusionó en `docs-proyecto/FLUJO_TRABAJO.md` |
| 3 | `CLAUDE.local.md` (copia de respaldo; el original sigue en `<repo>`) | `<archivo>\2026-11-26_reorganizacion\CLAUDE.local.md.respaldo` | Respaldo antes de editarlo |
| 4 | `docs/auditoria-*.md` (4) | `docs/auditorias/` | Agrupar por tipo |
| 5 | `docs/plan-mejoras-2026-11-13.md` | `docs/planes/` | Ídem |
| 6 | `docs/EITOX_BEHAVIOR.md`, `docs/EITOX_REVERSE_ENGINEERING.md` | `docs/referencia/` | Ídem |
| 7 | Entradas de `docs/cambios.md` del 1 al 11 de noviembre (42) | `docs/cambios/2026-11.md` | La bitácora guarda solo las dos últimas semanas |

**Verificación:** `<archivo>` tiene después 80 archivos y 1.027.937.490 bytes (75 + los 5 de la reorganización, mismos bytes). Las 48 entradas de la bitácora están una sola vez entre los dos archivos. Enlaces Markdown: 0 rotos.

**Cómo deshacerlo:** `Move-Item <archivo> <repo>\_archive` y revertir los commits de la rama (o el merge del PR).

## 2026-11-02 — Opción A

**Antes de mover:** repositorio limpio y al día con `origin/main` (`524df59`). Copia completa de todo lo que se movía en `<repo>\_backup_2026-11-02_1512\` (14 elementos, comprobados por número de archivos y bytes).

**Destinos fuera de git** (añadidos a `.gitignore`): `_archive/`, `_backup_*/` y `reference/`. Así no se suben binarios de terceros, copias del juego ni versiones antiguas.

| # | Origen | Destino | Archivos | Tamaño | Motivo |
|---|---|---|---:|---:|---|
| 1 | `<repo>\build\anterior\0.1.0` | `<repo>\_archive\2026-11-02_builds-anteriores\0.1.0` | 4 | 270,1 MB | Copia manual de una versión antigua; git guarda el historial |
| 2 | `<repo>\build\anterior\0.2.0` | `…\2026-11-02_builds-anteriores\0.2.0` | 5 | 270,3 MB | Ídem |
| 3 | `<repo>\build\anterior\0.3.0` | `…\2026-11-02_builds-anteriores\0.3.0` | 4 | 271,6 MB | Ídem |
| 4 | `<repo>\build\installer\ModLoader-Setup-0.2.0.exe` | `…\2026-11-02_builds-anteriores\duplicados\` | 1 | 65,5 MB | Idéntico (SHA-256) al de `anterior\0.2.0` |
| 5 | `<repo>\build\installer\ModLoader-Setup-0.3.0.exe` | `…\2026-11-02_builds-anteriores\duplicados\` | 1 | 66,2 MB | Idéntico (SHA-256) al de `anterior\0.3.0` |
| 6 | `<repo>\build\installer\ModLoader-Setup-0.4.0.exe` | `…\2026-11-02_builds-anteriores\0.4.0\` | 1 | 66,2 MB | Versión antigua |
| 7 | `<repo>\logs\screenshots` | `<repo>\_archive\2026-11-02_capturas-0.1\screenshots` | 6 | 0,6 MB | Capturas de la 0.1 |
| 8 | `%USERPROFILE%\Downloads\Software Eito Mod loader\analisis_DCE_Mods_Loader` | `<repo>\reference\DCE\analisis` | 2.378 | 295,8 MB | Material de ingeniería inversa en la carpeta vigente |
| 9 | `%USERPROFILE%\Downloads\Software Eito Mod loader\original-referencia` | `<repo>\reference\DCE\instalador-original` | 1 | 101,3 MB | Ídem |
| 10 | `%USERPROFILE%\Downloads\Software Eito Mod loader\respaldos_juego` | `<repo>\reference\pruebas-juego` | 9 | 0,1 MB | Registros de las pruebas en el juego (H12, H14) |
| 11 | `%USERPROFILE%\Downloads\DCE_Mods_Loader_Setup.exe` | `<repo>\_archive\2026-11-02_duplicados\` | 1 | 101,3 MB | Idéntico (SHA-256) al del punto 9 |
| 12 | `%USERPROFILE%\Downloads\DCE MODPACK VERSUS SIMPLE.dcepack` | `<repo>\reference\DCE\ejemplos\` | 1 | 0,1 MB | Ejemplo real del formato del original |
| 13 | `%USERPROFILE%\Desktop\EITOX` | `<repo>\_archive\2026-11-02_copias-paralelas\Desktop-EITOX` | 45 | 0,1 MB | Copia paralela: git de la 0.1 solo con documentación, nunca publicado |
| 14 | `%USERPROFILE%\Downloads\Mod loader EITOX zip` | `<repo>\_archive\2026-11-02_copias-paralelas\Mod loader EITOX zip` | 9 | 0,05 MB | Duplicado de esa documentación (carpeta y `.zip`) |

**Ediciones (no de código):** `.gitignore`, y la ruta del informe técnico en `docs/paridad.md` y `docs/adr/0001-stack-y-decisiones-base.md`.

**Sin mover:** `src/`, `tests/`, `ModLoader.sln`, `build.ps1`, `installer/`, `assets/`, `config/`, los documentos del equipo, `build\bin`, `build\obj`, `build\publish` e `build\installer\ModLoader-Setup-0.5.0.exe` (vigentes), los datos de usuario de EITOX y la instalación del juego. Quedan vacías y sin borrar `<repo>\build\anterior` y la carpeta de trabajo de Downloads.

**Verificación:** `dotnet build` sin errores y `dotnet test` 298/298 después de mover.

**Cómo deshacerlo:** devolver cada destino de la tabla a su origen (`Move-Item`). La copia previa `_backup_2026-11-02_1512` se eliminó el 2026-11-02 con autorización del dueño, después de comprobar que los 14 destinos coincidían con ella en número de archivos y bytes.
