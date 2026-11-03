# EITOX — instrucciones para agentes de IA

Responde en español.

Antes de trabajar lee, en este orden:
1. [AGENTES.md](AGENTES.md): contexto del proyecto y reglas esenciales.
2. [docs-proyecto/FLUJO_TRABAJO.md](docs-proyecto/FLUJO_TRABAJO.md): reglas completas para trabajar en equipo sin pisarse.
3. Las entradas nuevas de [docs/cambios.md](docs/cambios.md).

## Commits y autoría (obligatorio)
Vale para todos los agentes y herramientas, sea cual sea:
- Prohibido incluir coautoría de Claude o Anthropic en commits (`Co-Authored-By: Claude …`, `…@anthropic.com`) y en descripciones de PR (tampoco «Generated with Claude Code»).
- Revisa el mensaje antes de cada commit.
- No cambies el autor ni el correo de ningún commit: quedan con la configuración git de quien trabaja.
- No añadas a Claude ni a cuentas de Anthropic como colaboradores, ni cambies permisos del repositorio.
- Lo hacen cumplir `.claude/settings.json` (`attribution`), el hook `.githooks/commit-msg` (`git config core.hooksPath .githooks`) y el workflow «Autoría de commits». Decisión: [docs/adr/0003-sin-coautoria-ia.md](docs/adr/0003-sin-coautoria-ia.md).
