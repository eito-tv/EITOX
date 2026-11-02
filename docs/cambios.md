# Bitácora de cambios

Las entradas nuevas van **ARRIBA**, justo debajo de esta cabecera. Cada entrada lleva la fecha, un título y la línea `Agente · Rama · Commits`, y dice qué se hizo, qué se probó y qué quedó pendiente. Lo que ya cuenta el historial de git no se repite.

Formato:
```
## AAAA-MM-DD — Título
Agente · Rama · Commits
- Qué se hizo
- Validación: …
- Pendiente: …
```

---

## 2026-11-02 — Reorganización, documentación de comportamiento e ingeniería inversa
Claude Code (Opus 5.5) para Eito · main · «Reorganización (opción A)…», «Documentación: handoff, comportamiento, ingeniería inversa e informe», «Política de trabajo limpio y CHANGELOG»
- Reorganización sin mover código: builds antiguos, duplicados y copias paralelas a `_archive/`; material de DCE y registros de pruebas a `reference/` (ambos fuera de git). Detalle y forma de deshacerlo en `docs/MOVES_LOG.md`; copia previa en `_backup_2026-11-02_1512/` (local).
- Nuevos: `docs/EITOX_HANDOFF.md`, `EITOX_BEHAVIOR.md`, `EITOX_REVERSE_ENGINEERING.md`, `EITOX_REPORT.md`, `WORKFLOW.md`, `docs/examples/` (generados con el motor), `docs/screenshots/LEEME.md` y `CHANGELOG.md` (raíz).
- Validación: `dotnet build` sin errores y `dotnet test` 298/298 después de mover; los documentos se revisaron en busca de rutas personales y secretos (ninguno). No se tocó la instalación del juego.
- `CONTEXTO_PARA_CLAUDE.md` (raíz): contexto autocontenido para otro asistente. Su sección 5 documenta cuatro problemas aportados por el dueño con su causa probable en el código; **no se han reproducido**.
- `_backup_2026-11-02_1512` eliminado con autorización del dueño, tras comprobar que los 14 destinos están intactos (1,5 GB liberados).
- Pendiente: capturas de la app real; actualizar `docs/paridad.md` a la 0.5.0; decidir si el ejecutable y el instalador pasan a llamarse EITOX.

## 2026-11-01 — Vista en cuadrícula y barra del paquete compacta
Claude Code (Opus 5.5) para Eito · main · «EITOX 0.5.0: vista en cuadrícula y barra del paquete compacta»
- ModLoader: interruptor lista/cuadrícula (tarjetas con vista previa, casilla, favorito, distintivos, tamaño y estado; la lista sigue virtualizada) y barra del paquete en una sola línea.
- Validación: `dotnet test` 298/298; `build.ps1` completo (ejecutable autónomo e instalador 0.5.0 generados en local, **no publicados**); capturas en sandbox con `MODLOADER_DATA` revisadas. Instalación real: solo lecturas; `gameinfo.txt` igual por SHA-256.
- Aviso: `addonlist.txt` real cambió a las 16:31 tras un montaje hecho desde la app a las 16:27 (registros de EITOX); no lo causaron las pruebas.
- Pendiente: probar a mano la cuadrícula y el arrastre de prioridades con ratón; el commit anterior de esta sesión se creó con `git add -A` (solo contenía archivos propios), antes de existir estas reglas.

## 2026-11-01 — Flujo de trabajo en equipo
Claude Code (Opus 5.5) para Juan · main · ver el commit «Flujo de trabajo en equipo»
- Nuevos: `CLAUDE.md`, `AGENTS.md`, `AGENTES.md`, `ESTADO.md`, `DUDAS.md`, `docs-proyecto/` (LEEME, FLUJO_TRABAJO, PARA_JUAN_FLUJO, MENSAJE_EQUIPO) y esta bitácora.
- Validación: solo documentación; no se tocó código. `git fetch`/`push` comprobados.
- Pendiente: datos del equipo y hooks (DU1–DU4 en `DUDAS.md`).
