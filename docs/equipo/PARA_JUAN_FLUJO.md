# Guía rápida — Juan (coordinador)

## Una vez
```
git clone https://github.com/eito-tv/EITOX.git
```
Lee [AGENTS.md](../../AGENTS.md) y [FLUJO_TRABAJO.md](FLUJO_TRABAJO.md).

## Al empezar
Abre Claude Code en la carpeta del repo (lee `CLAUDE.md` solo) y pide: «empieza la sesión según el flujo». Equivale a `git status -sb`, `git fetch`, `git pull --ff-only` y leer lo nuevo de `docs/cambios.md`.

## Al cerrar
Pide: «cierra la sesión según el flujo». Debe dejar `dotnet test` en verde, una entrada arriba en `docs/cambios.md`, commits solo con sus archivos y el informe en 4 secciones.

## Push
```
git fetch
git pull --ff-only
git push
git status -sb
```
La última línea debe decir `## main...origin/main` sin `ahead` ni `behind`.

## Como coordinador
- Cierras las decisiones de [DUDAS.md](../../DUDAS.md) (quién decidió y fecha).
- Das acceso de escritura en GitHub a cada integrante y decides cuándo se publica.
