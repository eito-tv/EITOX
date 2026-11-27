# Flujo de trabajo del equipo

Varias personas, cada una con su agente de IA, trabajan en EITOX a la vez. Estas reglas evitan que nos pisemos. Canal del equipo: **[pendiente, ver DU2 en DUDAS.md]**.

## Git
- Un commit por cambio lógico, solo con tus archivos: `git add <ruta>`, nunca `git add -A` ni `git add .`.
- Prohibido: `git push --force`, `git reset --hard` y descartar cambios ajenos. Si hay cambios de otro sin commit, no se incluyen ni se borran: se avisa.
- Con cambios locales, primero commit y después `git pull --ff-only`. Si el pull no es fast-forward, `git pull --rebase` sobre tus commits sin publicar o se pregunta; nunca se borra la carpeta para volver a clonar.
- Sin coautoría de Claude o Anthropic en commits ni PR, y sin cambiar autor ni correo: ver «Commits y autoría» en [AGENTS.md](../AGENTS.md). Tras clonar: `git config core.hooksPath .githooks`.
- Nada se sube directo a `main`: rama propia y PR (`gh pr create`). GitHub no permite proteger ramas en un repositorio privado del plan gratuito, así que lo hace en local el hook `.githooks/pre-push`, que rechaza cualquier push con destino `main` (se activa con el mismo `core.hooksPath`). Saltarse los hooks con `--no-verify` está prohibido salvo acuerdo de los dos.
- Antes de cualquier `gh pr merge` hay que ejecutar `gh pr checks <N>`; si algún check no está en verde, NO se fusiona y se avisa.
- Nada de secretos, IDs de cuentas (Steam ID, claves de la Web API) ni nombres de cuentas de prueba en git: se tapan (`ID_REDACTADO`, `User_<id de la cuenta de prueba>`). Tampoco rutas personales (`C:\Users\<nombre>`). No se reescribe el historial para quitarlos; se quitan de ahí en adelante.

## Al empezar cada sesión
1. `git status -sb`, `git fetch`, `git pull --ff-only`.
2. Leer las entradas nuevas de [docs/cambios.md](../docs/cambios.md).
3. Si vas a tocar un sistema grande (un proyecto de `src/` entero, el motor de instalación, la clasificación Versus, el formato `.mlpack`), avisar en el canal antes.

## Al cerrar cada sesión
1. `dotnet test` en verde (o anotar por qué no).
2. Entrada en [docs/cambios.md](../docs/cambios.md), arriba, con la línea `Agente · Rama · Commits`. La bitácora se une sola (`merge=union` en `.gitattributes`): si dos ramas añaden entradas, git conserva las dos sin conflicto. Tras cada merge, revisar solo el orden de las entradas (y la línea en blanco entre ellas). `ESTADO.md` no se une así: es una tabla y `union` duplicaría filas.
3. `git fetch`, `git push` de tu rama y PR a `main`; comprobar que `git status -sb` dice `## <tu rama>...origin/<tu rama>` sin `ahead`/`behind`.
4. Informe final con 4 secciones:
   - **Trabajo realizado**
   - **Estado de git**: rama, commits, conflictos, sin `--force`
   - **Validación**: qué se probó y qué quedó sin probar
   - **Continuidad**: pendientes y dónde quedaron anotados (`ESTADO.md`, `DUDAS.md`)

## Qué modelo usar (Claude Code)
Decidió Eito, 2026-11-27. La meta es gastar menos uso **sin bajar la calidad**.

1. **Regla principal:** ahorrar nunca baja la calidad. Ante la duda, el modelo más capaz. El ahorro sale de no usar Opus en lo que no lo necesita, nunca de hacer con un modelo menor algo que lo requiere.
2. **Haiku (ligero):** el subagente `Explore` del proyecto, en [.claude/agents/Explore.md](../.claude/agents/Explore.md) (`model: haiku`, herramientas `Read, Grep, Glob`). Sustituye al `Explore` integrado de Claude Code. Solo lectura: encontrar archivos, buscar, resumir documentos y revisar el estado.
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
- Lo que se activa solo para probar (banderas, `MODLOADER_DATA`, registros extra, mods de prueba en el juego) se quita al terminar.

### Lista de «nunca»
*Provisional hasta que Juan la confirme (DU3).*
- Nunca probar sobre la instalación real del juego sin respaldo; lo normal es un sandbox con `MODLOADER_DATA`. Lecturas de la instalación real, solo de lectura y comprobando SHA-256 antes y después.
- Nunca borrar definitivamente archivos del usuario ni del juego: papelera o confirmación.
- Nunca tocar líneas ajenas de `gameinfo.txt` ni saltarse `TransactionJournal` para escribir en el juego.
- Nunca subir a git VPK de terceros, respaldos del juego, `build/` ni registros con rutas o cuentas personales.
- Nunca añadir funciones que den ventaja sobre otros jugadores, salvo las que permite el [ADR 0004](../docs/adr/0004-vision-de-infectado-y-null-movement.md).
- Nunca publicar (release, instalador, versión nueva) sin avisar.

## Entre sesiones de agentes
- Cada sesión tiene un alcance escrito (en su primer mensaje o en la bitácora). Si otra sesión está editando ciertos documentos, tú solo creas archivos nuevos y tocas los compartidos (`ESTADO.md`, `DUDAS.md`, `docs/cambios.md`, `README.md`) al final.
- Si una sesión no ha hecho commit, se le pide al terminar su tanda, sin interrumpirla.

## Cambios grandes (migraciones o sistemas nuevos)
1. Auditoría de solo lectura con plan (como [docs/auditoria-2026-11-01.md](../docs/auditoria-2026-11-01.md)).
2. Implementación por tandas; cada tanda cierra con informe y espera autorización.
3. Respaldo antes de cada tanda (commit o rama; para datos del juego, la copia verificada).
4. Reutilizar funciones en vez de reconstruirlas y conservar lo viejo mientras dure la migración.
5. Interruptor para probar lo nuevo sin afectar lo publicado.
6. Pruebas automáticas (`tests/ModLoader.Tests`) que se vuelven a correr en cada tanda.
7. Cambios de riesgo detrás de una bandera apagada, que se activa con datos reales.
8. Borrar lo viejo va al final y solo con autorización explícita.
9. Cuando se acumulan cambios grandes de varias personas: auditoría de solo lectura, incluyendo revisar que los recursos nuevos (`assets/`, VPK de prueba) no traigan scripts ni binarios escondidos.

## Publicación
- Pruebas a mano antes: `build.ps1` completo, la app instalada desde el instalador, cada página y sus botones, y el juego con un paquete Versus activo.
- Anotar en `ESTADO.md` la versión publicada actual por si hay que volver.
- Avisar en el canal y publicar una sola vez, con los cambios de todos.
- Revisar los errores después de publicar (registros de la app y `console.log` del juego).

## Hooks de Claude Code (activos)
Están en [.claude/settings.json](../.claude/settings.json) del repo (activados por Juan, DU4). Solo los usa Claude Code; con otro agente, haz los pasos a mano.
- `SessionStart`: la salida entra en el contexto del agente, que ve si va por detrás de `origin`.
- `Stop`: se ejecuta al final de cada respuesta y solo muestra el aviso si hay cambios sin commit.
