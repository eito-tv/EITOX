# Atender lo que Juan propuso y sigue pendiente

## Objetivo
Que no quede ninguna propuesta o comentario de Juan sin atender: o se aplica, o se le responde por qué no.

## Contexto
- ESTADO.md: «Revisión de Juan a #49: P-3, P-4, P-6, P-7 y P-8 quedan para otro PR».
- Puede haber más comentarios de Juan sin responder en PR o issues abiertos.
- Depende de: #53 fusionado.

## Decisiones
Decidió Eito, 2026-11-26: atender todo lo que Juan propuso. Antes de cambiar código:
1. Lee la revisión de Juan en #49 (P-3, P-4, P-6, P-7 y P-8) y busca con `gh` cualquier otro comentario suyo sin responder en PR e issues abiertos.
2. Hazme una tabla: punto → qué pide → riesgo (bajo o alto, según el criterio de PARA_CHAT_FLUJO) → propuesta (aplicar / responder sin cambio / preguntar a Juan).
3. Detente y espera mi respuesta antes de aplicar.
4. Al aplicar: un PR para lo de riesgo bajo y otro para lo de riesgo alto, para que se revisen por separado. Responde a Juan en cada comentario con el PR que lo atiende.

## Área que toca
Depende de cada punto: se define en la tabla del paso 2. Comprueba contra los PR abiertos antes de empezar.

## Riesgo
Mixto: se decide punto por punto. Lo de riesgo alto espera siempre la revisión de Juan.

## Terminado cuando
- La tabla está entregada y aprobada.
- Cada punto quedó aplicado (con PR) o respondido a Juan con el motivo.
- La línea «P-3, P-4, P-6, P-7 y P-8 quedan para otro PR» desaparece de ESTADO.md.
- `dotnet test` en verde y este archivo movido a `hechos/`.

Resultado: ramas `fix/revision-juan-49-bajo` (P-3, P-4, P-8) y `fix/revision-juan-49-alto` (P-6, P-7); PR pendientes del OK de Eito. Eito pidió el 2026-12-10 hacerlo todo directamente, sin la tabla previa del paso 2.
