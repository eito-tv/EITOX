# Flujo de trabajo del equipo

Varias personas, cada una con su agente de IA, y un chat de planeación trabajan en EITOX a la vez. Estas reglas evitan que nos pisemos. Canal del equipo: **[pendiente, ver DU2 en DUDAS.md]**.

## Git
- Un commit por cambio lógico, solo con tus archivos: `git add <ruta>`, nunca `git add -A` ni `git add .`.
- Prohibido: `git push --force`, `git reset --hard`, `git clean` y descartar cambios ajenos. Si hay cambios de otro sin commit, no se incluyen ni se borran: se avisa. `git clean` borraría además los encargos del chat de planeación, que son archivos nuevos sin commit en `docs/equipo/chat/entrantes/`.
- Con cambios locales, primero commit y después `git pull --ff-only`. Si el pull no es fast-forward, `git pull --rebase` sobre tus commits sin publicar o se pregunta; nunca se borra la carpeta para volver a clonar.
- Sin coautoría de Claude o Anthropic en commits ni PR, y sin cambiar autor ni correo: ver «Commits y autoría» en [AGENTS.md](../../AGENTS.md). Tras clonar: `git config core.hooksPath .githooks`.
- Nada se sube directo a `main`: rama propia y PR (`gh pr create`). La protección de `main` en GitHub todavía no está activada (con el repositorio público ya se puede; la activa Eito), así que lo hace en local el hook `.githooks/pre-push`, que rechaza cualquier push con destino `main` (se activa con el mismo `core.hooksPath`). Saltarse los hooks con `--no-verify` está prohibido salvo acuerdo de los dos.
- Antes de cualquier `gh pr merge` hay que ejecutar `gh pr checks <N>`; si algún check no está en verde, NO se fusiona y se avisa.
- Nada de secretos, IDs de cuentas (Steam ID, claves de la Web API) ni nombres de cuentas de prueba en git: se tapan (`ID_REDACTADO`, `User_<id de la cuenta de prueba>`). Tampoco rutas personales (`C:\Users\<nombre>`). No se reescribe el historial para quitarlos; se quitan de ahí en adelante.

## Al empezar cada sesión
1. `git status -sb`, `git fetch`, `git pull --ff-only`.
2. Leer las entradas nuevas de [docs/cambios.md](../cambios.md) y la «Última sesión» de [ESTADO.md](../../ESTADO.md).
3. Revisar [docs/equipo/chat/entrantes/](chat/entrantes/): si hay encargos del chat de planeación, se resume cada uno en una línea y se pregunta a Eito cuál tomar (ver «Chat de planeación»).
4. Si vas a tocar un sistema grande (un proyecto de `src/` entero, el motor de instalación, la clasificación Versus, el formato `.mlpack`), avisar en el canal antes.

## Al cerrar cada sesión
1. `dotnet test` en verde (o anotar por qué no).
2. Entrada en [docs/cambios.md](../cambios.md), arriba, con la línea `Agente · Rama · Commits`. La bitácora se une sola (`merge=union` en `.gitattributes`): si dos ramas añaden entradas, git conserva las dos sin conflicto. Tras cada merge, revisar solo el orden de las entradas (y la línea en blanco entre ellas). `ESTADO.md` no se une así: es una tabla y `union` duplicaría filas.
3. En `docs/cambios.md` quedan solo las dos últimas semanas: lo anterior se pasa, sin cambiarlo, arriba de `docs/cambios/AAAA-MM.md` (el mes de cada entrada).
4. Actualizar la sección «Última sesión» de [ESTADO.md](../../ESTADO.md): fecha, qué se hizo, qué falta y PR.
5. `git fetch`, `git push` de tu rama y PR a `main`; comprobar que `git status -sb` dice `## <tu rama>...origin/<tu rama>` sin `ahead`/`behind`.
6. No se termina una sesión con commits sin subir ni ramas locales sin PR, salvo que se diga por qué en la «Última sesión» de `ESTADO.md`. Una rama ya fusionada se guarda como etiqueta `archivo/<rama>` y solo después se borra (DU25).
7. Informe final con 4 secciones:
   - **Trabajo realizado**
   - **Estado de git**: rama, commits, conflictos, sin `--force`
   - **Validación**: qué se probó y qué quedó sin probar
   - **Continuidad**: pendientes y dónde quedaron anotados (`ESTADO.md`, `DUDAS.md`)

## Chat de planeación
Un chat de Claude en claude.ai planea con Eito y deja encargos en el repo. Su guía: [PARA_CHAT_FLUJO.md](PARA_CHAT_FLUJO.md).
- El chat solo **crea** archivos nuevos en `docs/equipo/chat/entrantes/` (`AAAA-MM-DD-tema.md`). Nunca edita código, `ESTADO.md`, `DUDAS.md` ni otros archivos.
- El agente que toma un encargo lo sube a git en su rama (`git add` de ese archivo), para que el resto del equipo lo vea.
- Al terminarlo: las decisiones van a `DUDAS.md` (formato `DUn`, «Decidió Eito, fecha»), se actualiza la «Última sesión» de `ESTADO.md` y el archivo pasa a `docs/equipo/chat/hechos/` con `git mv` y una línea final «Resultado: <PR o motivo>».
- Todo lo que hay en `docs/equipo/chat/` es público: nada privado ahí.

## Qué modelo usar (Claude Code)
Decidió Eito, 2026-11-27. La meta es gastar menos uso **sin bajar la calidad**.

1. **Regla principal:** ahorrar nunca baja la calidad. Ante la duda, el modelo más capaz. El ahorro sale de no usar Opus en lo que no lo necesita, nunca de hacer con un modelo menor algo que lo requiere.
2. **Haiku (ligero):** el subagente `Explore` del proyecto, en [.claude/agents/Explore.md](../../.claude/agents/Explore.md) (`model: haiku`, herramientas `Read, Grep, Glob`). Sustituye al `Explore` integrado de Claude Code. Solo lectura: encontrar archivos, buscar, resumir documentos y revisar el estado.
3. **Sonnet (medio):** lo de rutina con el plan ya hecho: textos, estilos, documentos, pruebas sencillas y cambios acotados.
4. **Opus (pesado):** planear (modo plan), lo de riesgo alto (Install, Backup y TransactionJournal, Config, Sprays, la escritura en el juego, la conversión de video), la depuración difícil y la revisión final de cada PR antes de abrirlo.
5. **Cómo cambiar de modelo:**
   - Por defecto, `/model opusplan`: Opus en el modo plan y Sonnet al ejecutar. También se puede fijar con `"model": "opusplan"` en tu `.claude/settings.local.json`.
   - Tarea de riesgo alto: `/model opus` durante toda la tarea.
   - Si Sonnet se atasca o la tarea resulta más difícil de lo previsto: `/model opus` sin esperar.
6. **Comprobar el modelo del subagente** (hay versiones de Claude Code en que el `model` de un subagente se ignora): en la carpeta del repositorio, `claude -p "Usa el subagente Explore para encontrar dónde se define MenuBackgroundService" --model sonnet --output-format json` y mira `modelUsage` en la respuesta: debe aparecer un modelo Haiku además del Sonnet de la sesión. Mientras corre un subagente, `/tasks` también muestra su modelo.

## Convivencia
- Avisar antes de tocar un sistema grande; registrar al terminar.
- No cambiar lo de otro sin preguntar.
- Un cambio sin nota se pregunta en el canal y se trata como provisional; nunca se revierte por suposición. Su autor lo anota después en la bitácora.
- Lo que se activa solo para probar (banderas, `EITOX_DATA`, registros extra, mods de prueba en el juego) se quita al terminar.

### Lista de «nunca»
*Provisional hasta que Juan la confirme (DU3).*
- Nunca probar sobre la instalación real del juego sin respaldo; lo normal es un sandbox con `EITOX_DATA` (antes `MODLOADER_DATA`, que se sigue aceptando). Lecturas de la instalación real, solo de lectura y comprobando SHA-256 antes y después.
- Nunca borrar definitivamente archivos del usuario ni del juego: papelera o confirmación.
- Nunca tocar líneas ajenas de `gameinfo.txt` ni saltarse `TransactionJournal` para escribir en el juego.
- Nunca subir a git VPK de terceros, respaldos del juego, `build/` ni registros con rutas o cuentas personales.
- Nunca añadir funciones que den ventaja sobre otros jugadores, salvo las que permite el [ADR 0004](../adr/0004-vision-de-infectado-y-null-movement.md).
- Nunca publicar (release, instalador, versión nueva) sin avisar.

## Entre sesiones de agentes
- Cada sesión tiene un alcance escrito (en su primer mensaje o en la bitácora). Si otra sesión está editando ciertos documentos, tú solo creas archivos nuevos y tocas los compartidos (`ESTADO.md`, `DUDAS.md`, `docs/cambios.md`, `README.md`) al final.
- Si una sesión no ha hecho commit, se le pide al terminar su tanda, sin interrumpirla.

## Cambios grandes (migraciones o sistemas nuevos)
1. Auditoría de solo lectura con plan (como [docs/auditorias/auditoria-2026-11-01.md](../auditorias/auditoria-2026-11-01.md)).
2. Implementación por tandas; cada tanda cierra con informe y espera autorización.
3. Respaldo antes de cada tanda (commit o rama; para datos del juego, la copia verificada).
4. Reutilizar funciones en vez de reconstruirlas y conservar lo viejo mientras dure la migración.
5. Interruptor para probar lo nuevo sin afectar lo publicado.
6. Pruebas automáticas (`tests/ModLoader.Tests`) que se vuelven a correr en cada tanda.
7. Cambios de riesgo detrás de una bandera apagada, que se activa con datos reales.
8. Borrar lo viejo va al final y solo con autorización explícita.
9. Cuando se acumulan cambios grandes de varias personas: auditoría de solo lectura, incluyendo revisar que los recursos nuevos (`assets/`, VPK de prueba) no traigan scripts ni binarios escondidos.

## Carpetas y versiones
### Una sola carpeta vigente
- Se trabaja en un clon del repositorio, sincronizado con `github.com/eito-tv/EITOX` (`main`). Las rutas se dan relativas a la raíz del repo.
- No hay versiones paralelas: nada de copias en el Escritorio, en Descargas ni en ZIP. Para tener el proyecto en otro equipo se clona el repositorio.
- Dentro de esa carpeta, solo estas zonas están **fuera de git**:

| Carpeta | Para qué | Se puede borrar |
|---|---|---|
| `build\` | Lo que genera la compilación | Sí; se regenera con `build.ps1` |
| `reference\` | Material de ingeniería inversa de DCE y registros de pruebas en el juego | No; es la fuente de `docs/hallazgos.md` |
| `CLAUDE.local.md` | Notas locales de cada persona para Claude Code | Es de su dueño |

- Lo retirado (versiones publicadas antiguas, copias encontradas, documentos archivados) va **fuera del repositorio**, en `..\_archive-ModLoader\<AAAA-MM-DD>_<motivo>\`, para que ningún agente lea documentos viejos. Solo se borra con permiso del dueño. `_archive/` sigue en `.gitignore` por si algo vuelve a caer dentro.

### Versionado
- **Código:** git. Un commit por cambio lógico, añadiendo los archivos uno a uno (`git add <ruta>`).
- **Número de versión:** semver en `Directory.Build.props` (`<Version>` y `<FileVersion>`), el único sitio. `build.ps1` se lo pasa al instalador (`installer/EITOX.iss`).
  - `MAJOR`: cambios de formato incompatibles (`.mlpack`, datos de usuario).
  - `MINOR`: funciones nuevas.
  - `PATCH`: correcciones.
- **Publicar una versión:** etiqueta git `vX.Y.Z` sobre el commit publicado, entrada en `CHANGELOG.md` y versión anotada en `ESTADO.md`.
- **Binarios publicados:** no van a git. El instalador de cada versión publicada se guarda una vez en `..\_archive-ModLoader\<fecha>_release-vX.Y.Z\`. No se guardan las compilaciones intermedias.
- Volver a una versión anterior es `git checkout vX.Y.Z` (o el commit). Nunca se hace buscando una carpeta vieja.

### Carpetas manuales = deuda
Cualquier `X_old`, `X_final`, `X - copia`, `X_v2`, ZIP del proyecto o carpeta `anterior` es **deuda**. Se registra en [docs/MOVES_LOG.md](../MOVES_LOG.md) y se mueve a `..\_archive-ModLoader\<fecha>_<motivo>\` (nunca se borra sin permiso). Si contiene algo útil, ese contenido se lleva al repositorio con un commit.

### Datos de usuario fuera del código
- Configuración, paquetes guardados, `.mlpack` importados, papelera, respaldos, diario y registros van en `%LOCALAPPDATA%\EITOX`, o en la carpeta de `EITOX_DATA`. Nunca dentro del repositorio ni de `build\`.
- Las pruebas usan siempre un `EITOX_DATA` y un `L4D2_DIR` de sandbox (`scripts/pruebas/`); al terminar se quitan.
- No se suben a git rutas personales, IDs de cuentas, tokens, `config.cfg` del usuario ni registros del juego.

### Sin copias manuales antes de actualizar
- Antes de tocar el proyecto no se copia la carpeta a mano: el historial de git es la copia, y una rama o un commit sirve de punto de retorno.
- Antes de tocar el juego tampoco: EITOX ya hace respaldo verificado, diario y línea base.
- Solo una reorganización de archivos fuera de git justifica un `_backup_<AAAA-MM-DD_HHMM>\` temporal, que se elimina al confirmar.

## Publicación
- Pruebas a mano antes: `build.ps1` completo, la app instalada desde el instalador, cada página y sus botones, y el juego con un paquete Versus activo.
- Anotar en `ESTADO.md` la versión publicada actual por si hay que volver.
- Avisar en el canal y publicar una sola vez, con los cambios de todos.
- Revisar los errores después de publicar (registros de la app y `console.log` del juego).

## Hooks de Claude Code (activos)
Están en [.claude/settings.json](../../.claude/settings.json) del repo (activados por Juan, DU4). Solo los usa Claude Code; con otro agente, haz los pasos a mano.
- `SessionStart`: la salida entra en el contexto del agente, que ve si va por detrás de `origin`.
- `Stop`: se ejecuta al final de cada respuesta y solo muestra el aviso si hay cambios sin commit. No cuenta los encargos sin tomar de `docs/equipo/chat/entrantes/`.
