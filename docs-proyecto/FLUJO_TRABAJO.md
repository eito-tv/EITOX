# Flujo de trabajo del equipo

Varias personas, cada una con su agente de IA, trabajan en EITOX a la vez. Estas reglas evitan que nos pisemos. Canal del equipo: **[pendiente, ver DU2 en DUDAS.md]**.

## Git
- Un commit por cambio lógico, solo con tus archivos: `git add <ruta>`, nunca `git add -A` ni `git add .`.
- Prohibido: `git push --force`, `git reset --hard` y descartar cambios ajenos. Si hay cambios de otro sin commit, no se incluyen ni se borran: se avisa.
- Con cambios locales, primero commit y después `git pull --ff-only`. Si el pull no es fast-forward, `git pull --rebase` sobre tus commits sin publicar o se pregunta; nunca se borra la carpeta para volver a clonar.
- Nada de secretos, IDs de cuentas (Steam ID, claves de la Web API) ni nombres de cuentas de prueba en git: se tapan (`ID_REDACTADO`, `User_<id de la cuenta de prueba>`). Tampoco rutas personales (`C:\Users\<nombre>`). No se reescribe el historial para quitarlos; se quitan de ahí en adelante.

## Al empezar cada sesión
1. `git status -sb`, `git fetch`, `git pull --ff-only`.
2. Leer las entradas nuevas de [docs/cambios.md](../docs/cambios.md).
3. Si vas a tocar un sistema grande (un proyecto de `src/` entero, el motor de instalación, la clasificación Versus, el formato `.mlpack`), avisar en el canal antes.

## Al cerrar cada sesión
1. `dotnet test` en verde (o anotar por qué no).
2. Entrada en [docs/cambios.md](../docs/cambios.md), arriba, con la línea `Agente · Rama · Commits`.
3. `git fetch`, `git pull --ff-only`, `git push` y comprobar que `git status -sb` dice `## main...origin/main` sin `ahead`/`behind`.
4. Informe final con 4 secciones:
   - **Trabajo realizado**
   - **Estado de git**: rama, commits, conflictos, sin `--force`
   - **Validación**: qué se probó y qué quedó sin probar
   - **Continuidad**: pendientes y dónde quedaron anotados (`ESTADO.md`, `DUDAS.md`)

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
- Nunca añadir funciones que den ventaja sobre otros jugadores.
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

## Hooks de Claude Code (propuestos, NO activos)
Se activarían creando `.claude/settings.json` en la raíz del repo con este contenido. Pendiente del OK de Juan (DU4).
```json
{
  "hooks": {
    "SessionStart": [
      { "hooks": [ { "type": "command", "command": "git fetch -q; git status -sb" } ] }
    ],
    "Stop": [
      { "hooks": [ { "type": "command", "command": "test -z \"$(git status --porcelain)\" || echo '{\"systemMessage\":\"Hay cambios sin commit. Antes de cerrar: commit, entrada en docs/cambios.md y push.\"}'" } ] }
    ]
  }
}
```
- `SessionStart`: la salida entra en el contexto del agente, que ve si va por detrás de `origin`.
- `Stop`: se ejecuta al final de cada respuesta y solo muestra el aviso si hay cambios sin commit.
