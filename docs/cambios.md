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

## 2026-11-01 — Flujo de trabajo en equipo
Claude Code (Opus 5.5) para Juan · main · ver el commit «Flujo de trabajo en equipo»
- Nuevos: `CLAUDE.md`, `AGENTS.md`, `AGENTES.md`, `ESTADO.md`, `DUDAS.md`, `docs-proyecto/` (LEEME, FLUJO_TRABAJO, PARA_JUAN_FLUJO, MENSAJE_EQUIPO) y esta bitácora.
- Validación: solo documentación; no se tocó código. `git fetch`/`push` comprobados.
- Pendiente: datos del equipo y hooks (DU1–DU4 en `DUDAS.md`).
