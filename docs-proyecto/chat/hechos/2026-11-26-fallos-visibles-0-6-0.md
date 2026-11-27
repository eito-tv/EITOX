# Fallos visibles en la interfaz antes de la beta 0.6.0

## Objetivo
Corregir cuatro fallos que Eito vio en sus capturas del 2026-11-26 y que no cubre ningún otro encargo, para que la beta no los lleve.

## Contexto
- Capturas de todas las páginas revisadas en el chat el 2026-11-26.
- El límite de 2,50 GB que muestra la barra de peso de ModLoader ya lo cubre `2026-11-26-limite-paquete-unico.md`. No lo toques aquí.
- Depende de: #53 fusionado.

## Decisiones
Decidió Eito, 2026-11-26:
1. **El indicador FPS / GPU / CPU tapa el botón de arriba a la derecha** en casi todas las páginas: «Analizar» (Diagnóstico), «Nuevo paquete» (Paquetes), «Importar autoexec» (Herramientas), «Abrir carpeta de registros» (Actividad) y «Más acciones» (ModLoader). Además se corta por la derecha. Que no se encime con nada en ninguna página ni a ningún tamaño de ventana. Propón dónde ponerlo (por ejemplo, en la tarjeta del juego del menú lateral) antes de moverlo.
2. **Las cifras no coinciden:** Inicio dice «103 compatibles con Versus» y la cabecera de ModLoader dice «101 funcionan en Versus · 1 con advertencia». Averigua qué cuenta cada una y deja una sola definición en la capa de servicios para todas las pantallas.
3. **Nombres cortados en Glows** (Herramientas): «Compañero in», «Compañero at», «Compañero co». Que el nombre completo se lea.
4. **Paquete instalado que no está guardado:** Paquetes dice «Aún no tienes paquetes · Activo: paquete sin guardar» aunque hay un paquete Versus instalado con 68 mods, e Inicio muestra «Aún no tienes paquetes de mods». El CHANGELOG dice que cada paquete creado en el ModLoader se guarda solo. Primero investiga sin cambiar nada: por qué este no se guardó (¿se creó en una versión anterior?, ¿otro camino?) y entrégame la causa. La meta para la 0.7 es una sola idea para el usuario: tu paquete instalado siempre está guardado. Si el arreglo es pequeño y de bajo riesgo, propónlo para este PR; si no, déjalo anotado en ESTADO.md.

## Área que toca
`src/ModLoader.App` (MainWindow o Shell para el indicador, HomePage, LibraryPage, ToolsPage), la capa de servicios para las cifras de compatibilidad y, solo para leer, `src/ModLoader.Modpacks` en la investigación del punto 4.

## Riesgo
Bajo: interfaz y una cuenta compartida. La investigación del punto 4 es solo de lectura. Si su arreglo toca Install o Modpacks al escribir, va en otro PR con revisión de Juan.

## Terminado cuando
- Capturas de las 5 páginas afectadas sin el indicador encima de ningún botón, al 100 % y al 125 %.
- Inicio y ModLoader muestran la misma cifra de compatibles, con una prueba que lo cubra.
- Los nombres de Glows se leen completos (captura).
- La causa del punto 4 está explicada en el PR y anotada en ESTADO.md.
- `dotnet test` en verde, PR abierto y este archivo movido a `hechos/`.

Resultado: rama `fix/fallos-visibles-0-6-0` (PR pendiente de abrir). El punto 1 (indicador FPS) no es de EITOX: es la capa de la NVIDIA App.
