# Política de trabajo limpio

Complementa a `docs-proyecto/FLUJO_TRABAJO.md`, que tiene las reglas del equipo (git, sesiones, convivencia, publicación). Si algo choca, manda `FLUJO_TRABAJO.md`. Este documento trata del **orden de las carpetas y las versiones**.

## 1. Una sola carpeta vigente
- Se trabaja en un clon del repositorio, sincronizado con `github.com/eito-tv/EITOX` (`main`). Las rutas se dan relativas a la raíz del repo.
- No hay versiones paralelas: nada de copias en el Escritorio, en Descargas ni en ZIP. Para tener el proyecto en otro equipo se clona el repositorio.
- Dentro de esa carpeta, solo estas zonas están **fuera de git**:

| Carpeta | Para qué | Se puede borrar |
|---|---|---|
| `build\` | Lo que genera la compilación | Sí; se regenera con `build.ps1` |
| `reference\` | Material de ingeniería inversa de DCE y registros de pruebas en el juego | No; es la fuente de `docs/hallazgos.md` |
| `_archive\<AAAA-MM-DD>_<motivo>\` | Lo retirado (versiones publicadas antiguas, copias encontradas) | Solo con permiso del dueño |
| `_backup_<AAAA-MM-DD_HHMM>\` | Copia temporal antes de una reorganización | Cuando se confirme que todo funciona |

## 2. Versionado formal
- **Código:** git. Un commit por cambio lógico, añadiendo los archivos uno a uno (`git add <ruta>`), como pide `FLUJO_TRABAJO.md`.
- **Número de versión:** semver en `Directory.Build.props` (`<Version>`) y en `installer/ModLoader.iss` (`AppVersion`), siempre iguales.
  - `MAJOR`: cambios de formato incompatibles (`.mlpack`, datos de usuario).
  - `MINOR`: funciones nuevas.
  - `PATCH`: correcciones.
- **Publicar una versión:** etiqueta git `vX.Y.Z` sobre el commit publicado, entrada en `CHANGELOG.md` y versión anotada en `ESTADO.md`.
- **Binarios publicados:** no van a git. El instalador de cada versión publicada se guarda una vez en `_archive\<fecha>_release-vX.Y.Z\`. No se guardan las compilaciones intermedias.

## 3. Procedimiento para actualizar
1. Comprobar que se parte de algo sano: `git status -sb`, `git pull --ff-only` y `dotnet test` en verde.
2. Hacer los cambios **en la misma carpeta**, en `main` o en una rama.
3. Verificar: `dotnet build` y `dotnet test`. Si hay cambios en la interfaz, `--screenshots` en el sandbox.
4. Guardar: commit(s) con mensaje claro.
5. Si sale versión nueva: subir `Version`, entrada en `CHANGELOG.md`, `build.ps1` completo y, al publicar, etiqueta, `ESTADO.md` y archivo del instalador anterior en `_archive`.
6. Cerrar: entrada en `docs/cambios.md`, `git pull --ff-only` y `git push`.
7. Verificar que el build sigue bien después de integrar (`dotnet build`).

Volver a una versión anterior es `git checkout vX.Y.Z` (o el commit). Nunca se hace buscando una carpeta vieja.

## 4. Carpetas manuales = deuda
Cualquier `X_old`, `X_final`, `X - copia`, `X_v2`, ZIP del proyecto o carpeta `anterior` es **deuda**. Se registra en `docs/MOVES_LOG.md` y se mueve a `_archive\<fecha>_<motivo>\` (nunca se borra sin permiso). Si contiene algo útil, ese contenido se lleva al repositorio con un commit.

## 5. Datos de usuario fuera del código
- Configuración, paquetes guardados (`profiles\`), `.mlpack` importados, papelera, respaldos, diario y registros van en `%LOCALAPPDATA%\ModLoader`, o en la carpeta de `MODLOADER_DATA`.
- Nunca dentro del repositorio ni de `build\`.
- Las pruebas usan siempre un `MODLOADER_DATA` y un `L4D2_DIR` de sandbox; al terminar se quitan, como pide `FLUJO_TRABAJO.md`.
- No se suben a git rutas personales, IDs de cuentas, tokens, `config.cfg` del usuario ni registros del juego.

## 6. Sin copias manuales antes de actualizar
- **Antes de tocar el proyecto**, no se copia la carpeta a mano: el historial de git es la copia, y una rama o un commit sirve de punto de retorno.
- **Antes de tocar el juego**, tampoco: EITOX ya hace respaldo verificado, diario y línea base.
- Solo una reorganización de archivos fuera de git (como la del 2026-11-02) justifica un `_backup_…` temporal, que se elimina al confirmar.
