# Git sin cabos sueltos

## Objetivo
Dejar el repositorio limpio para empezar a añadir funciones: nada sin commit, nada sin subir, ramas que ya no sirven archivadas y un resumen claro de qué PR siguen abiertos. Hazlo al final, después de los demás encargos de esta tanda.

## Contexto
- ESTADO.md, «Versión»: hay 6 ramas remotas ya contenidas en `main` y está pendiente decidir si se archivan como etiquetas `archivo/<rama>` y se borran.
- Regla 3 de AGENTES.md: prohibido `push --force`, `reset --hard` y `git clean`.

## Decisiones
Decidió Eito, 2026-11-26:
1. **Revisión (solo lectura):** `git status`, commits locales sin subir en cada rama (`git log @{u}..`), ramas locales sin remota, `git stash list` y PR abiertos (`gh pr list`). Entrégame una tabla con lo que encuentres.
2. **Nada se borra sin etiqueta:** cada rama ya contenida en `main` se archiva como etiqueta `archivo/<rama>` y solo después se borra la rama. Las ramas remotas se borran solo con el OK de Juan: pídeselo en un comentario del PR o del issue que corresponda y espera su respuesta.
3. **Stashes y commits sueltos:** no los descartes. Dime qué contienen y propón dónde va cada uno.
4. Anota en FLUJO_TRABAJO.md, «Al cerrar cada sesión», que no se termina una sesión con commits sin subir ni ramas locales sin PR, salvo que se diga por qué en la «Última sesión» de ESTADO.md.

## Área que toca
Ramas y etiquetas de git, `ESTADO.md` (sección «Versión») y `docs-proyecto/FLUJO_TRABAJO.md`. Nada de código.

## Riesgo
Bajo, con una excepción: borrar ramas remotas, que requiere el OK de Juan.

## Terminado cuando
- La tabla del paso 1 está entregada.
- Cada rama contenida en `main` tiene su etiqueta `archivo/<rama>`, y las ramas borradas tienen el OK de Juan por escrito.
- `git status` limpio y ningún commit local sin subir.
- ESTADO.md ya no tiene la línea «Pendiente decidir si se archivan…».
- PR abierto con el cambio de FLUJO_TRABAJO.md y este archivo movido a `hechos/`.

Resultado: #91 (rama `fix/cabos-sueltos`). Las ramas propias ya no estaban en GitHub; las que quedan son de Juan.
