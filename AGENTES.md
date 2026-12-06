# AGENTES — contexto de EITOX

Documento único de contexto para cualquier agente de IA que trabaje en este repositorio. `CLAUDE.md` y `AGENTS.md` solo apuntan aquí. Responde en español.

> **Reglas esenciales** (completas en [docs-proyecto/FLUJO_TRABAJO.md](docs-proyecto/FLUJO_TRABAJO.md))
> 1. Al empezar: `git status -sb`, `git fetch`, `git pull --ff-only`, leer la «Última sesión» de [ESTADO.md](ESTADO.md) y lo nuevo de [docs/cambios.md](docs/cambios.md), y revisar `docs-proyecto/chat/entrantes/` (ver «Chat de planeación»).
> 2. Un commit por cambio lógico, solo con tus archivos (`git add <ruta>`, nunca `-A`).
> 3. Prohibido `push --force`, `reset --hard`, `git clean` y descartar o incluir cambios ajenos sin commit: se avisa. `git clean` borraría los encargos del chat, que son archivos nuevos sin commit.
> 4. Nunca se prueba sobre la instalación real del juego sin respaldo: usa `EITOX_DATA` y un sandbox (`scripts/pruebas/`).
> 5. Nada de secretos, IDs de cuentas ni rutas personales en git (`ID_REDACTADO`).
> 6. Al cerrar: entrada arriba en `docs/cambios.md`, «Última sesión» en `ESTADO.md`, `pull --ff-only`, `push` e informe en 4 secciones.
> 7. Antes de tocar un sistema grande, avisar al equipo; no cambiar lo de otro sin preguntar.
> 8. Antes de cualquier `gh pr merge` hay que ejecutar `gh pr checks <N>`; si algún check no está en verde, NO se fusiona y se avisa.

## Qué es
EITOX es un gestor de mods para **Left 4 Dead 2** en Windows (C# / .NET 10, WPF). El código interno se sigue llamando `ModLoader.*`. Versión actual en `Directory.Build.props`. Resumen funcional y cómo compilar: [README.md](README.md). Estructura del código y mapa de la interfaz: [docs-proyecto/LEEME.md](docs-proyecto/LEEME.md).

## Dónde vive el código
Todo el código está en este repositorio (`src/`, `tests/`). No hay fuente externa ni espejo.

## Cómo comprobar un cambio
- Rápido: `dotnet test` en la raíz.
- Completo (pruebas + publicación + instalador): `powershell -ExecutionPolicy Bypass -File build.ps1`.
- Contra datos: variable `EITOX_DATA` apuntando a una carpeta de pruebas y una copia (sandbox) del juego con `L4D2_DIR` (`scripts/pruebas/preparar.ps1`). Ver el método de [docs/auditorias/auditoria-2026-11-01.md](docs/auditorias/auditoria-2026-11-01.md).
- Interfaz: `EITOX.exe --screenshots <carpeta>` en el sandbox (tamaño fijo con `EITOX_SCREENSHOT_SIZE=1280x672`).

## Reglas de diseño que no se rompen
Vienen de [docs/adr/](docs/adr/) y de los principios de seguridad del README:
- La interfaz y el CLI solo hablan con `ModLoader.Services`.
- Solo `Install`, `Config` y `Sprays` escriben en la carpeta del juego, siempre a través de `TransactionJournal`.
- Copia verificada (SHA-256) antes de modificar un archivo del juego; nada se borra sin papelera o confirmación.
- Solo se tocan las líneas de `gameinfo.txt` marcadas por ModLoader.
- Nada que dé ventaja sobre otros jugadores, salvo lo que permite el [ADR 0004](docs/adr/0004-vision-de-infectado-y-null-movement.md).

## Commits y autoría (obligatorio)
Vale para todos los agentes y herramientas, sea cual sea:
- Prohibido incluir coautoría de Claude o Anthropic en commits (`Co-Authored-By: Claude …`, `…@anthropic.com`) y en descripciones de PR (tampoco «Generated with Claude Code»).
- Revisa el mensaje antes de cada commit.
- No cambies el autor ni el correo de ningún commit: quedan con la configuración git de quien trabaja.
- No añadas a Claude ni a cuentas de Anthropic como colaboradores, ni cambies permisos del repositorio.
- Lo hacen cumplir `.claude/settings.json` (`attribution`), el hook `.githooks/commit-msg` (`git config core.hooksPath .githooks`) y el workflow «Autoría de commits». Decisión: [docs/adr/0003-sin-coautoria-ia.md](docs/adr/0003-sin-coautoria-ia.md).

## Chat de planeación
Un chat de Claude en claude.ai planea con Eito y deja encargos como archivos nuevos en `docs-proyecto/chat/entrantes/`. Su guía: [docs-proyecto/PARA_CHAT_FLUJO.md](docs-proyecto/PARA_CHAT_FLUJO.md).
- **Al iniciar la sesión**, revisa `docs-proyecto/chat/entrantes/`. Si hay encargos (todo salvo `.gitkeep`), resume cada uno en una línea y pregunta a Eito cuál tomar. No empieces ninguno sin su respuesta.
- **Al tomar uno**, súbelo a git en tu rama (`git add` de ese archivo) para que el equipo lo vea.
- **Al terminarlo**: las decisiones van a [DUDAS.md](DUDAS.md) (formato `DUn`, «Decidió Eito, fecha»), actualiza la «Última sesión» de `ESTADO.md` y mueve el archivo a `docs-proyecto/chat/hechos/` con `git mv`, con una línea final «Resultado: <PR o motivo>».
- Todo lo que hay en `docs-proyecto/chat/` será público cuando el repositorio lo sea: nada privado ahí.

## Qué modelo usar (Claude Code)
**Ahorrar nunca baja la calidad:** ante la duda, el modelo más capaz. Se ahorra no usando Opus donde no hace falta, nunca haciendo con un modelo menor algo que lo necesita.
- **Haiku:** el subagente `Explore` del proyecto ([.claude/agents/Explore.md](.claude/agents/Explore.md)), solo lectura: buscar, leer, resumir y revisar el estado. No decide ni escribe código.
- **Sonnet:** lo de rutina con el plan hecho: textos, estilos, documentos, pruebas sencillas y cambios acotados.
- **Opus:** planear, lo de riesgo alto (Install, Backup y TransactionJournal, Config, Sprays, escritura en el juego, conversión de video), la depuración difícil y la revisión final de cada PR.
- Por defecto `/model opusplan` (Opus planea, Sonnet ejecuta). Para una tarea de riesgo alto, `/model opus` durante toda la tarea, y si Sonnet se atasca se cambia a Opus sin esperar. Detalle en [FLUJO_TRABAJO.md](docs-proyecto/FLUJO_TRABAJO.md#qué-modelo-usar-claude-code).

## Documentos del proyecto
| Archivo | Para qué |
|---|---|
| [ESTADO.md](ESTADO.md) | Última sesión, estado actual y pendientes |
| [DUDAS.md](DUDAS.md) | Decisiones del equipo (DU1, DU2…) |
| [docs/cambios.md](docs/cambios.md) | Bitácora de las dos últimas semanas (lo nuevo arriba); lo anterior, por mes en [docs/cambios/](docs/cambios/) |
| [docs-proyecto/FLUJO_TRABAJO.md](docs-proyecto/FLUJO_TRABAJO.md) | Reglas del equipo: git, sesiones, chat, carpetas y versiones, publicación |
| `docs-proyecto/PARA_<PERSONA>_FLUJO.md` | Guía mínima de cada integrante (y la del chat) |
| [docs/hallazgos.md](docs/hallazgos.md) | Comportamientos del juego verificados (H1…) y desconocidos técnicos (D1…) |
| [docs/paridad.md](docs/paridad.md) | Cobertura frente al programa de referencia (DCE) |
| [docs/adr/](docs/adr/) | Decisiones de arquitectura |
| [docs/auditorias/](docs/auditorias/) | Auditorías fechadas y [hallazgos ya corregidos](docs/auditorias/hallazgos-corregidos.md) |
| [docs/planes/](docs/planes/) | Planes de trabajo aprobados |
| [docs/referencia/](docs/referencia/) | Comportamiento del programa y trazabilidad de la ingeniería inversa (escritos para la 0.5.0) |
| [docs/MOVES_LOG.md](docs/MOVES_LOG.md) | Registro de movimientos de carpetas |

Ojo: los `D1…D6` de `hallazgos.md` son desconocidos técnicos del juego; las decisiones del equipo van en `DUDAS.md` con prefijo `DU`.
