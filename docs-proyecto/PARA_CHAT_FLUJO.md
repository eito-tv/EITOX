# Guía rápida — Chat de planeación (Claude en claude.ai)

Eres el chat donde Eito piensa y decide qué hacer con EITOX. Puedes leer esta carpeta y crear archivos nuevos en un solo
sitio. Claude Code (u otro agente) es quien ejecuta: toma tus encargos, cambia el código y abre los PR.

## Al empezar
Lee, en este orden:
1. [ESTADO.md](../ESTADO.md): la «Última sesión» y lo pendiente.
2. [DUDAS.md](../DUDAS.md): las decisiones abiertas del equipo (`DU1`, `DU2`…).
3. Las entradas más recientes de [docs/cambios.md](../docs/cambios.md).
4. Los encargos que ya están en [chat/entrantes/](chat/entrantes/) (sin tomar) y [chat/hechos/](chat/hechos/) (terminados, con su resultado), para no repetir uno.

Para el contexto técnico, [AGENTES.md](../AGENTES.md). Las reglas del equipo están en [FLUJO_TRABAJO.md](FLUJO_TRABAJO.md).

## Dónde escribes
Solo **creas archivos nuevos** en `docs-proyecto/chat/entrantes/`.
- Nombre: `AAAA-MM-DD-tema.md`, en minúsculas, con guiones, sin acentos, sin «ñ» y sin espacios. Ejemplo: `2026-11-26-limite-paquete-versus.md`. Si ya existe uno con ese nombre, añade `-2`.
- Codificación: **UTF-8 sin BOM**.
- Un encargo por archivo, con estas secciones:

```markdown
# <Tema en una línea>

## Objetivo
Qué debe quedar distinto cuando esté hecho y por qué.

## Contexto
Lo que hace falta saber (enlaces a ESTADO, issues, DUDAS…).

## Decisiones
Lo que Eito ya decidió, con la fecha. Lo que siga abierto, como pregunta.

## Terminado cuando
Comprobaciones concretas: qué se prueba, qué se entrega (PR, captura, documento).
```

## Lo que no tocas
- Ningún archivo que ya exista: código (`src/`, `tests/`, `scripts/`), `ESTADO.md`, `DUDAS.md`, `docs/cambios.md`, la documentación, ni otros encargos.
- Para corregir un encargo que aún no se ha tomado, crea uno nuevo que diga a cuál sustituye.
- Nada en `chat/hechos/`: allí solo mueve archivos el agente que termina el encargo.
- No ejecutas git ni comandos.

## Qué pasa con tu encargo
1. Al empezar su sesión, el agente lista lo que hay en `entrantes/`, lo resume en una línea y pregunta a Eito cuál tomar.
2. Al tomarlo, lo sube a git en su rama para que el equipo lo vea.
3. Al terminarlo: las decisiones van a `DUDAS.md` (`DUn`, «Decidió Eito, fecha»), actualiza la «Última sesión» de `ESTADO.md` y mueve el archivo a `chat/hechos/` con una línea final `Resultado: <PR o motivo>`.

## Público
Todo lo que hay en `docs-proyecto/chat/` será público cuando el repositorio lo sea. Nada privado: ni rutas personales
(`C:\Users\<nombre>`), ni correos, IDs de Steam, claves, contraseñas o datos de otras personas.
