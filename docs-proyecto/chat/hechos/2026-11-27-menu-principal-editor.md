# «Menú principal»: editor del fondo con vista previa del juego y sin línea verde

## Objetivo
La sección «Fondos» pasa a llamarse «Menú principal» y el fondo se puede ajustar antes de aplicarlo: encuadre, brillo, contraste y demás, viendo cómo quedará en el juego. Además se corrige la línea verde que aparece abajo en el juego.

## Contexto
- Continúa `hechos/2026-11-26-fondos-menu.md` (PR #57 imágenes y #58 videos).
- Eito probó el PR 1 en el juego el 2026-11-27: funciona, pero (a) sale una línea verde en el borde inferior y (b) la imagen se ve más brillante en el juego que en la vista previa de EITOX.
- Línea verde, causa probable (deducida, no comprobada): 1080 no es múltiplo de 16 y el relleno del bloque de video se ve verde. Es el mismo síntoma que en otros decodificadores, que lo resuelven con 1088 o 1072 de alto. Encaja con el truco de la comunidad de bajar la altura unos píxeles.
- Brillo: puede ser una diferencia real de color en la conversión (rango de color YUV limitado frente a completo, o gamma) y no solo gusto. Primero hay que descartarlo.
- El editor de Sprays ya tiene recorte y ajustes de imagen (`ModLoader.Sprays/ImageEdits.cs`, `SprayCreatorPage`). Reutilízalo en lugar de escribir otro.
- Depende de: #57 fusionado (y #58 si ya está fusionado).

## Decisiones
Decidió Eito, 2026-11-27:
1. **Nombre:** la sección del menú lateral se llama «Menú principal» y sigue justo debajo de «Sprays». Dentro tiene dos pestañas: «Fondo» (esta) e «Íconos» (encargo `2026-11-27-menu-principal-iconos.md`).
2. **Línea verde:**
   - Mide la resolución de los fondos originales del juego (ffprobe o RAD los leen) y prueba variantes: 1920x1072, 1920x1088 con relleno propio de la imagen, la resolución de los originales…
   - Elige la que no deja línea y explica en el PR por qué. Entrega a Eito 2 o 3 .bik de prueba para confirmarlo en el juego antes de cerrar.
3. **Brillo de serie:** compara los colores de la imagen original con los del .bik decodificado. Si la conversión aclara la imagen, corrígelo, para que el resultado por defecto se vea igual que la vista previa. Después van los ajustes del usuario.
4. **Editor (imagen):** zoom y posición del encuadre 16:9 arrastrando, brillo, contraste, saturación, «Oscurecer para leer el menú» (capa oscura o degradado del lado izquierdo, donde están las opciones) y desenfoque suave. Botón «Restablecer». Se guardan los ajustes del último fondo para poder retocarlo.
5. **Vista previa como en el juego:** la imagen editada con una capa encima que imita la disposición del menú (columna de opciones a la izquierda, bloque de modos arriba), dibujada con formas y textos genéricos propios: sin logos, íconos, arte ni tipografía de Valve. Se puede ocultar la capa.
6. **Videos:** al menos posición del encuadre y brillo, si RAD lo permite sin añadir ffmpeg. Si no, solo encuadre, y anótalo en el PR.

## Cómo trabajar
- Una rama y un PR. Sin detenerte salvo bloqueo real; las decisiones intermedias van anotadas en el PR.
- Al terminar, EITOX actualizado en el Escritorio aunque el PR no esté fusionado.
- Juan aprueba de antemano los PR de esta función (dicho por Eito, 2026-11-26): se fusiona con los checks en verde.

## Área que toca
Servicio de fondos (conversión y valores de RAD), la página y el ViewModel de fondos en `src/ModLoader.App`, la entrada del menú (`MainWindow.xaml`, `Shell.cs`), el uso compartido de `ImageEdits` y sus pruebas.

## Riesgo
Medio: no cambia cómo se escribe en el juego, solo el .bik que se genera.

## Terminado cuando
- Eito confirma en el juego que no hay línea verde con la resolución elegida.
- La imagen por defecto se ve en el juego igual que en la vista previa (captura del juego y de EITOX, una al lado de la otra).
- El editor funciona: encuadre, brillo, contraste, saturación, oscurecer, desenfoque y «Restablecer», con pruebas de las transformaciones.
- El menú lateral dice «Menú principal», con las pestañas «Fondo» e «Íconos» (Íconos puede quedar vacía hasta su encargo).
- `dotnet test` en verde, PR abierto, ESTADO y CHANGELOG al día, y este archivo movido a `hechos/`.

Resultado: rama `feat/menu-principal-editor` (PR pendiente de abrir). Falta la confirmacion de Eito en el juego con los .bik de prueba (franja y brillo).
