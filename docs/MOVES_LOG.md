# Registro de movimientos

Movimientos de carpetas y archivos del proyecto, el más reciente arriba. Las rutas personales se escriben como `%USERPROFILE%`; `<repo>` es la carpeta del repositorio y `<archivo>` es `<repo>\..\_archive-ModLoader` (fuera del repositorio desde el 2026-11-26).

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
