# ADR 0004 — Visión de infectado y null movement permitidos

**Estado:** aceptada (decidida por Juan y Eito el 2026-11-13)

**Reemplaza:** la exclusión de «quitar la visión de infectado» de [ADR 0001](0001-stack-y-decisiones-base.md), decisión D.

## Contexto
La auditoría del 2026-11-12 (E-1 y E-7) señaló dos funciones de Herramientas que no tenían una decisión escrita a favor:
- **Visión de infectado:** renombra las tablas de color del juego para quitar el filtro naranja (infectado) y azul (fantasma). ADR 0001 la excluía.
- **Script de null movement** (módulo Controles): escribe alias en el autoexec para que mande la última tecla de movimiento pulsada.

## Decisión
Las dos funciones se permiten y se mantienen en EITOX.

Motivo: decisión del equipo; se mantienen aunque parte de la comunidad pueda considerarlas una ventaja.

## Consecuencias
- La descripción de las dos funciones en la interfaz avisa: «Algunos servidores o ligas pueden no permitirlo.»
- El resto de exclusiones de ADR 0001 (D) no cambia.

## Ampliación: la linterna propia (2027-01-01)
La sección «Linterna» permite una luz más grande y más brillante que la del juego, sin tope (DU39), y centrada con todas las armas (DU46). Medida en el juego, llega a 3,9 veces la luz original (H27). Se permite con la misma condición: la interfaz avisa de que algunos servidores o ligas pueden no permitirla (DU49). Decidió Juan; sin probar en un servidor oficial.
