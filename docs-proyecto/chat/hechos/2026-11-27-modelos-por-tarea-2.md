# Usar el modelo adecuado para cada tarea en Claude Code, sin bajar la calidad

Sustituye a `2026-11-27-modelos-por-tarea.md` (aún sin tomar): añade la regla de calidad. Borra el anterior de `entrantes/` al tomar este.

## Objetivo
Gastar menos uso sin bajar la calidad del trabajo: un modelo ligero para leer y buscar, uno medio para lo de rutina y el más capaz (Opus) para planear y para lo difícil. Que quede configurado en el repositorio y escrito en el flujo, para Eito y para Juan.

## Contexto
- Claude Code permite elegir el modelo de cada subagente con el campo `model` (`haiku`, `sonnet`, `opus` o `inherit`) en su archivo de `.claude/agents/`.
- Un subagente del proyecto llamado `Explore` sustituye al integrado y usa su propio `model`: así la exploración corre en Haiku.
- El alias de modelo `opusplan` usa Opus en el modo de planificación y cambia solo a Sonnet al ejecutar.
- Hay reportes de versiones en que el `model` de un subagente se ignora. Hay que comprobar que funciona y no darlo por hecho.
- Reglas del equipo: `AGENTES.md` (contexto) y `docs-proyecto/FLUJO_TRABAJO.md`.

## Decisiones
Decidió Eito, 2026-11-27:
1. **Regla principal: ahorrar nunca baja la calidad.** Ante la duda, se usa el modelo más capaz. El ahorro sale de no usar Opus en lo que no lo necesita, nunca de hacer con un modelo menor algo que lo requiere.
2. **Ligero (Haiku):** subagente `Explore` del proyecto, solo lectura (leer, buscar, listar), para encontrar archivos, resumir documentos y revisar el estado. Nunca decide ni escribe código.
3. **Medio (Sonnet):** lo de rutina con el plan ya hecho: textos, estilos, documentos, pruebas sencillas y cambios acotados.
4. **Pesado (Opus):** planear (modo plan), lo de riesgo alto (Install, Backup y TransactionJournal, Config, Sprays, la escritura en el juego, la conversión de video), la depuración difícil y la revisión final de cada PR antes de abrirlo.
5. **Modelo por defecto: `opusplan`** (Opus planea y Sonnet ejecuta). Para una tarea de riesgo alto, `/model opus` durante toda la tarea. Si Sonnet se atasca o la tarea resulta más difícil de lo previsto, se cambia a Opus sin esperar.
6. Si al comprobarlo el modelo del subagente se ignora, dilo en el PR y propón la alternativa que sí funcione en la versión instalada.

## Área que toca
`.claude/agents/` (nuevo `Explore.md`, y otros solo si hacen falta), `AGENTES.md` (una sección corta «Qué modelo usar») y `docs-proyecto/FLUJO_TRABAJO.md`. Nada de código de la app.

## Riesgo
Bajo: configuración y documentos.

## Terminado cuando
- `Explore.md` existe con `model: haiku` y herramientas solo de lectura, y hay prueba de que corre en Haiku (por ejemplo, el desglose de uso de la sesión).
- AGENTES.md y FLUJO_TRABAJO.md dicen en pocas líneas qué modelo usar para qué, la regla de calidad del punto 1 y cómo cambiar de modelo (`/model opusplan`, `/model opus`).
- `2026-11-27-modelos-por-tarea.md` ya no está en `entrantes/`, hay PR abierto y este archivo está movido a `hechos/`.

Resultado: rama `docs/modelos-por-tarea` (PR pendiente de abrir). Falta comprobar en el CLI que Explore corre en Haiku (sesión de Claude Code sin iniciar en esta máquina).
