# «Menú principal» › Fondo: máxima calidad de video, recorte por tiempo y hasta 5 fondos

## Objetivo
Que el video de fondo conserve la mejor calidad posible sin crashear el juego. El jugador elige qué parte exacta de su video usar con una barra de inicio y fin, y puede poner hasta 5 fondos distintos (imagen o video) que el juego alterna al abrirse.

## Contexto
- Continúa `2026-11-27-menu-principal-editor.md` (hazlo después de ese).
- Eito probó el video el 2026-11-27: funciona bien, pero (a) de un video de 1 minuto EITOX tomó 30 s que él no eligió, y (b) la línea verde de abajo también sale con video. En su grabación del juego se ve una franja de unos 8 px de basura verde y morada en el borde inferior (la cubre el encargo del editor).
- El juego tiene 5 fondos, `l4d2_background01.bik` a `05.bik`, y elige uno al arrancar (la comunidad dice que al azar; puede repetir).
- **Formato:** EITOX genera Bink 1 (`/Bink1Old`), el formato de los fondos del juego. Bink 1 es un códec antiguo: necesita más MB que un MP4 moderno para la misma calidad.
- **Memoria:** L4D2 es de 32 bits. La comunidad sitúa su tope en unos 3,7 GB, y hay reportes de que un .bik de unos 350 MB crashea al salir de una partida. Deducido, sin comprobar: el riesgo viene de la memoria y no del disco, así que importa el peso de cada fondo, no la suma de los 5.
- **Opciones de RAD que sirven** (ayuda del compresor de Bink en radgametools.com):
  - control por calidad (`/DataRateByQuality`, de 0.001 a 1.0) en lugar de una velocidad de datos fija;
  - «Data rate override» en bytes por segundo;
  - «Peak data rate limit» para los picos;
  - «Include frames» con rangos de tiempo (por ejemplo `t30-t40`) para recortar;
  - «Convert to output frame rate»;
  - Crop y Scale (el orden importa);
  - «Smooth» de 1 a 3 %, que según RAD reduce mucho el peso con la misma calidad;
  - fotogramas clave.
- **La palanca principal es la duración.** El peso es la velocidad de datos por la duración: con el mismo tope, un fondo de 15 s puede llevar unas 4 veces más calidad que uno de 60 s.
- EITOX ya tiene un selector de fotogramas en Sprays (`ModLoader.Sprays/FrameSelector.cs`, `SprayFrames.cs`). Reutiliza la idea de la barra.

## Decisiones
Decidió Eito, 2026-11-27 (los números son el punto de partida; ajústalos con medición):
1. **Recorte por tiempo:** barra de línea de tiempo con miniaturas, asas de inicio y fin, botón para reproducir en bucle solo lo elegido, y la duración y el peso estimado a la vista mientras se mueven las asas. Por defecto se eligen los primeros segundos que caben en el nivel de calidad, nunca un tramo al azar. Se le pasa a RAD solo ese tramo.
2. **Niveles de calidad** (selector con texto simple, lo técnico en «Ver detalles»):
   - «Ligero»: hasta unos 40 MB por fondo.
   - «Equilibrado», el valor por defecto: hasta unos 100 MB.
   - «Máxima»: hasta unos 200 MB, con aviso de posible crasheo en PCs con muchos mods.
   - Nunca más de 250 MB. La duración máxima de cada nivel se calcula para que la calidad no caiga por debajo de un mínimo. Mídelo y explícalo en el PR.
3. **Calidad de la conversión:**
   - Control por calidad con tope de peso, no una velocidad de datos fija.
   - Siempre a 30 fps (un video de 60 o 120 fps se convierte; a 60 fps cuesta el doble).
   - Nunca agrandar: como máximo la resolución del video, hasta 1080p y con la altura que fije el encargo del editor para quitar la línea verde.
   - Smooth ligero solo si no se nota.
   - Sin audio.
   - Una sola escala, sin pasos intermedios con pérdida.
4. **Bucle limpio:** opción «Fundido en el bucle» (activada por defecto) que mezcla el final con el inicio en ~0,5 s para que el salto no se note.
5. **Medición objetiva:** en las pruebas de desarrollo, decodifica el .bik con ffmpeg (lee Bink 1) y compara con el original (SSIM o PSNR) para fijar los valores de cada nivel. Anota en el PR los valores y pesos medidos con 2 o 3 videos de prueba (uno de gameplay como el de Eito). ffmpeg solo se usa en las pruebas; no va en EITOX.
6. **Hasta 5 fondos:** 5 casillas, cada una con su imagen o video y sus propios ajustes (encuadre, brillo, recorte por tiempo). Si el jugador llena menos de 5, EITOX reparte los elegidos entre los 5 archivos para que el juego solo muestre los suyos. Cada casilla se puede vaciar, y «Volver al fondo original» devuelve los 5 originales.
7. Se aplica todo junto con un solo botón; la conversión muestra el progreso por fondo y se puede cancelar.

## Cómo trabajar
- Una rama y un PR, sin detenerte salvo bloqueo real; las decisiones intermedias van anotadas en el PR.
- EITOX actualizado en el Escritorio al terminar.
- Juan aprueba de antemano (dicho por Eito): se fusiona con los checks en verde.

## Área que toca
Servicio de fondos (conversión, niveles, casillas y aplicar/restaurar los 5 archivos), la pestaña «Fondo» de «Menú principal» en `src/ModLoader.App`, y sus pruebas.

## Riesgo
Alto: escribe en el juego (los mismos 5 archivos de siempre, con el respaldo que ya existe).

## Terminado cuando
- Con un video de 1 minuto, Eito elige un tramo exacto (por ejemplo, del segundo 20 al 35) y en el juego se ve ese tramo, en bucle y sin salto brusco.
- La tabla de mediciones (nivel, duración, peso, SSIM o PSNR) está en el PR, y ningún fondo pasa de 250 MB.
- Con 2 o 3 fondos elegidos, el juego muestra solo esos al abrirlo varias veces, y «Volver al fondo original» devuelve los 5 originales (mismo hash).
- `dotnet test` en verde, PR abierto, ESTADO y CHANGELOG al día, y este archivo movido a `hechos/`.

Resultado: rama `feat/menu-principal-videos` (PR pendiente de abrir). Falta la prueba de Eito en el juego.
