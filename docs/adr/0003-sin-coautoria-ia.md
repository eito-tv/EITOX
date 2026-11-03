# ADR 0003 — Sin coautoría de IA en commits ni PR

**Estado:** aceptada (decidida por Juan el 2026-11-03)

## Contexto
Claude Code añade por defecto `Co-Authored-By: Claude … <noreply@anthropic.com>` a los commits y «Generated with Claude Code» a los PR. Los 23 commits que había hasta esta fecha lo llevan.

## Decisión
- Los commits y PR quedan atribuidos solo a la configuración git de cada desarrollador. No se cambian autor ni correo.
- Tres capas:
  1. `.claude/settings.json`: `"attribution": { "commit": "", "pr": "", "sessionUrl": false }` (`includeCoAuthoredBy` está obsoleto). Se usa la forma de objeto y no `false` porque `false` solo lo aceptan las versiones v2.1.281 o posteriores.
  2. `.githooks/commit-msg`: rechaza el commit en local. Cada clon lo activa con `git config core.hooksPath .githooks`.
  3. Workflow `.github/workflows/autoria-commits.yml`: revisa todos los commits de cada PR, aparte del resto del CI.
- El historial anterior no se reescribe sin autorización expresa.

## Consecuencias
- Un PR desde una rama que ya contiene commits con el trailer falla el workflow hasta que se reescriban sus mensajes.
- Agentes que no son Claude Code no leen `attribution`: los frenan el hook y el workflow.
