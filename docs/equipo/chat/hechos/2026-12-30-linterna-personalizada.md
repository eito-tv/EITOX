# Linterna a tu gusto: que cada jugador diseñe la suya

## Objetivo
Que en EITOX el jugador arme su propia linterna (color, forma del aro, dibujo en el centro) viendo cómo queda, y que EITOX haga el mod por él. Hoy, para cambiarla, hay que saber editar texturas.

## Contexto
- La idea salió de una tanda de bocetos de mods de Eito: una linterna con un aro arcoíris en la orilla del haz. Es solo un concepto; no hay mod hecho.
- La linterna del juego es una sola textura: `materials/effects/flashlight001.vtf`. Se cambia sin scripts ni modelos.
- Cómo se generaría (propuesta, sin probar): EITOX pinta la imagen con lo que eligió el jugador, la guarda como VTF y la mete en un addon propio, igual que `eitox_menu.vpk` (DU29). Al volver a la original, el addon desaparece.
- Choques: otros mods de linterna reemplazan esa misma textura, y solo puede ganar uno. EITOX tendría que avisar y dejar elegir.
- En un Versus oficial depende de lo mismo que cualquier otra textura del paquete Versus (DU14).

## Decisiones
Decidió Eito, 2026-12-30:
1. No se hace como mod suelto: se guarda el concepto y pasa a EITOX, para que cada quien personalice la suya.

Preguntas abiertas:
- ¿Va en «Personalizar», junto a la mira? Propuesta: sí.
- ¿Qué se puede elegir en la primera versión? Propuesta: color del haz, aro sí o no con su color o arcoíris, y suavidad de la orilla. La imagen propia en el centro, después.
- Límite para no dar ventaja (regla de diseño de `AGENTS.md`): que la linterna no alumbre más ni más ancho que la original. Propuesta: tope de brillo igual al de la original.

## Área que toca
Por definir al tomarlo: la página «Personalizar» y el servicio que arma el addon.

## Riesgo
Medio: escribe un addon en la carpeta del juego. No se publica nada hasta que Eito lo pruebe.

## Terminado cuando
- El jugador elige, ve una vista previa y con un botón queda su linterna en el juego; con otro vuelve a la original.
- Si otro mod ya cambia la linterna, EITOX lo dice y deja elegir.
- Comprobado en el juego: el brillo y el ancho no superan a los de la original.

Resultado: PR 109. La linterna tiene su propia sección, debajo de Sprays, y va en el paquete en vez de en un addon suelto. Sin tope de brillo ni de tamaño (DU39).
