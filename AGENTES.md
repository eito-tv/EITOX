# AGENTES — contexto de EITOX

> **Reglas esenciales** (completas en [docs-proyecto/FLUJO_TRABAJO.md](docs-proyecto/FLUJO_TRABAJO.md))
> 1. Al empezar: `git status -sb`, `git fetch`, `git pull --ff-only` y leer lo nuevo de `docs/cambios.md`.
> 2. Un commit por cambio lógico, solo con tus archivos (`git add <ruta>`, nunca `-A`).
> 3. Prohibido `push --force`, `reset --hard` y descartar o incluir cambios ajenos sin commit: se avisa.
> 4. Nunca se prueba sobre la instalación real del juego sin respaldo: usa `MODLOADER_DATA` y un sandbox.
> 5. Nada de secretos, IDs de cuentas ni rutas personales en git (`ID_REDACTADO`).
> 6. Al cerrar: entrada arriba en `docs/cambios.md`, `pull --ff-only`, `push` e informe en 4 secciones.
> 7. Antes de tocar un sistema grande, avisar al equipo; no cambiar lo de otro sin preguntar.
> 8. Antes de cualquier `gh pr merge` hay que ejecutar `gh pr checks <N>`; si algún check no está en verde, NO se fusiona y se avisa.

## Qué es
EITOX es un gestor de mods para **Left 4 Dead 2** en Windows (C# / .NET 10, WPF). Versión actual en `Directory.Build.props`. Resumen funcional y cómo compilar: [README.md](README.md). Mapa del proyecto: [docs-proyecto/LEEME.md](docs-proyecto/LEEME.md).

## Dónde vive el código
Todo el código está en este repositorio (`src/`, `tests/`). No hay fuente externa ni espejo.

## Cómo comprobar un cambio
- Rápido: `dotnet test` en la raíz.
- Completo (pruebas + publicación + instalador): `powershell -ExecutionPolicy Bypass -File build.ps1`.
- Contra datos: variable `MODLOADER_DATA` apuntando a una carpeta de pruebas y una copia (sandbox) de `gameinfo.txt`, `addonlist.txt` y addons. Ver el método de [docs/auditorias/auditoria-2026-11-01.md](docs/auditorias/auditoria-2026-11-01.md).

## Reglas de diseño que no se rompen
Vienen de [docs/adr/](docs/adr/) y de los principios de seguridad del README:
- La interfaz y el CLI solo hablan con `ModLoader.Services`.
- Solo `Install`, `Config` y `Sprays` escriben en la carpeta del juego, siempre a través de `TransactionJournal`.
- Copia verificada (SHA-256) antes de modificar un archivo del juego; nada se borra sin papelera o confirmación.
- Solo se tocan las líneas de `gameinfo.txt` marcadas por ModLoader.
- Nada que dé ventaja sobre otros jugadores, salvo lo que permite el [ADR 0004](docs/adr/0004-vision-de-infectado-y-null-movement.md).

## Documentos del proyecto
| Archivo | Para qué |
|---|---|
| [ESTADO.md](ESTADO.md) | Estado actual y pendientes |
| [DUDAS.md](DUDAS.md) | Decisiones abiertas del equipo (DU1, DU2…) |
| [docs/cambios.md](docs/cambios.md) | Bitácora de sesiones (lo nuevo arriba) |
| [docs/hallazgos.md](docs/hallazgos.md) | Comportamientos del juego verificados (H1…) y desconocidos técnicos (D1…) |
| [docs/paridad.md](docs/paridad.md) | Cobertura frente al programa de referencia |
| [docs/adr/](docs/adr/) | Decisiones de arquitectura |
| `docs-proyecto/PARA_<PERSONA>_FLUJO.md` | Guía mínima de cada integrante |

Ojo: los `D1…D6` de `hallazgos.md` son desconocidos técnicos del juego; las decisiones del equipo van en `DUDAS.md` con prefijo `DU`.
