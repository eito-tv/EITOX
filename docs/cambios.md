# Bitácora de cambios

Las entradas nuevas van **ARRIBA**, justo debajo de esta cabecera. Cada entrada lleva la fecha, un título y la línea `Agente · Rama · Commits`, y dice qué se hizo, qué se probó y qué quedó pendiente. Lo que ya cuenta el historial de git no se repite.

Formato:
```
## AAAA-MM-DD — Título
Agente · Rama · Commits
- Qué se hizo
- Validación: …
- Pendiente: …
```

Aquí quedan las dos últimas semanas. Las entradas anteriores están, sin cambios y por mes, en [docs/cambios/](cambios/): [2026-12](cambios/2026-12.md) y [2026-11](cambios/2026-11.md).

---

## 2027-01-01 — Versión 0.7.1: la linterna avisa, y la actualización llega a la 0.6.0
Claude Code (Opus 5.6) para Juan · chore/version-0.7.1
- «Linterna» dice siempre, junto a «Guardar y usar», que puede alumbrar más que la del juego y que algunos servidores o ligas pueden no permitirla (DU49, ADR 0004).
- Versión 0.7.1 (`FileVersion` 0.7.1.1). Se publica con `publicar.ps1`, ya firmada: así la reciben los de la 0.6.0 y los de la 0.7.0, y ya no hace falta firmar la 0.7.0 aparte.
- El Steam de Juan, junto a sus otras redes, en la aplicación, los créditos y la portada. Tiene dirección propia, así que no lleva el número de la cuenta (DU35).
- Revisión de la 0.7.0 publicada: `dotnet test` 1127/1127, `instalador.py` sin fallos en los dos idiomas, y el instalador de la release tiene la huella anotada (`1d122ccc…214c`).
- Validación: `dotnet test` 1127/1127 y capturas de «Linterna» en español a 1536×816 y en inglés a 1024×600. El instalador lo genera `publicar.ps1`.
- Publicada el 2027-01-01 (`a4ced1f`). Con el código de EITOX contra la release pública: a la 0.6.0 y a la 0.7.0 se les ofrece la 0.7.1, a la 0.7.1 nada, y el instalador descargado pasa la firma (SHA-256 `31974907…1688`). Recién publicada, GitHub tardó alrededor de un minuto en servir `appcast.xml`.
- Pendiente: ver una actualización completa desde dentro de EITOX en un equipo real. En la vista fácil de «Autoexec», «Sin filtro naranja» no lleva el aviso del ADR 0004; en «Todas las opciones» sí.

## 2027-01-01 — Publicada la 0.7.0, sin firma todavía
Claude Code (Opus 5.6) para Eito · docs/publicada-0.7.0
- A petición de Eito, la [0.7.0](https://github.com/eito-tv/EITOX/releases/tag/v0.7.0) es ya la última versión, compilada en su PC desde `main` (`e7c2659`) con `build.ps1`. No se usó `publicar.ps1`, porque la clave de la firma está solo en el PC de Juan.
- Sin `appcast.xml`, la 0.6.0 no ofrece actualizar: lo apunta en su registro y no enseña nada. Instalar la 0.7.0 encima a mano funciona.
- El anuncio de Discord pide a quien tiene la 0.6.0 que la descargue e instale encima.
- Validación: el instalador descargado sin cuenta es el mismo que se subió (SHA-256 `1d122ccc…214c`) y la página de EITOX ya lo ofrece. `dotnet test` 1127/1127 y el instalador se probaron el 2026-12-31 sobre el mismo commit. Los pasos de la firma, ensayados con una clave de prueba.
- Pendiente, de Juan, desde su copia del repositorio y sin volver a compilar (otro instalador tendría otra huella):
  ```powershell
  gh release download v0.7.0 --repo eito-tv/EITOX --pattern EITOX-Setup-0.7.0.exe --dir build\firma-0.7.0
  dotnet tool restore
  dotnet tool run netsparkle-generate-appcast --single-file build\firma-0.7.0\EITOX-Setup-0.7.0.exe --file-version 0.7.0 --appcast-output-directory build\firma-0.7.0 --base-url "https://github.com/eito-tv/EITOX/releases/download/v0.7.0/" --product-name EITOX --key-path "$env:USERPROFILE\.eitox\firma"
  gh release upload v0.7.0 build\firma-0.7.0\appcast.xml build\firma-0.7.0\appcast.xml.signature --repo eito-tv/EITOX
  ```
  Después, abrir una 0.6.0 instalada y comprobar que ofrece la 0.7.0 y se actualiza.
- Sin probar: esta versión en el juego real y en un servidor oficial.

## 2026-12-31 — Prueba final como si fuera el PC de cualquiera
Claude Code (Opus 5.6) para Eito · fix/cierre-0.7.0
- **Mods borrados a mano estando puestos (#38):** Inicio decía «Sin mods puestos» y el juego seguía cargando el paquete. Ahora `MountState.ModsGone` mira si queda en el disco algún archivo de los que lleva; Inicio avisa y Reparar los quita, preguntando antes. Si queda uno, no avisa.
- **«Quitar fondo» en un Windows recién instalado:** `onnxruntime.dll` necesita Visual C++ (`MSVCP140.dll` y compañía) y no lo trae. Se bajaban 176 MB y luego salía «Algo ha fallado», porque el error llega como `TypeInitializationException`. Ahora se comprueba antes de descargar y se lleva a la página de Microsoft; mientras, se quita por colores.
- **Carpeta del juego sin permiso (antivirus, otro usuario):** el cambio empezaba, fallaba y tampoco se podía deshacer, con un mensaje en inglés. `TransactionJournal.Begin` prueba a escribir antes de empezar y lo dice claro.
- Licencia, guías e instalador nombran los botones de Reparar como se llaman ahora; en el historial, «Empezar de cero» sale como «Volver al juego original». El README dice que también está en inglés.
- Validación: `build.ps1` completo (Beta, `dotnet test` 1127/1127) y `scripts/pruebas/instalador.py`, 42 comprobaciones sin fallos en los dos idiomas. Con un juego de mentira: sin Steam ni juego, ruta con acentos y japonés, archivos de solo lectura, carpeta sin permiso, sin internet, mods borrados, y datos hechos con la 0.6.0 abiertos con la 0.7.0; en todos, `gameinfo.txt` acaba igual que al principio. Las pruebas pasan también con Windows en turco, alemán y árabe.
- Velocidad: la ventana sale en 1.6 s y EITOX usa unos 140 MB (0.6.0: de 1.0 a 1.5 s y 115 MB). No se tocó nada: no compensa el riesgo.
- Pendiente: el aviso de Visual C++ no se ha visto en un Windows que no lo tenga (el fallo se reprodujo quitando la pieza); instalar «para todos los usuarios», el juego real y un servidor oficial.

## 2026-12-31 — Dibujos que salían recortados
Claude Code (Opus 5.6) para Eito · fix/dibujos-reparar
- **Reparar:** el botiquín y el disco estaban en un hueco de 88 de ancho y miden 124 y 146; los cuatro de «O dime qué te pasa», en uno de 72 de alto y miden de 112 a 156. Los primeros ocupan ya lo suyo y los segundos van a un píxel por punto.
- **Inicio:** las cajas perdían la parte de arriba al saltar, y la tele, la punta de la antena. El hueco crece hacia arriba, sin mover nada de abajo.
- **Menú plegado:** con la barra de desplazamiento a la vista, a los íconos les faltaba el lado derecho.
- Prueba nueva, `PixelArtFitsTests`: un dibujo con tamaño conocido dentro de un hueco fijo más pequeño hace fallar las pruebas. No ve los que llegan por `{Binding}`.
- Validación: `dotnet test` 1123/1123. Todos los dibujos de las 56 capturas medidos en tres tamaños (1920x1000, 1100x700 y 1600x900 al 150 %): solo queda la pistola de Mira y Autoexec, que asoma desde el borde a propósito.
- Captura de Reparar nueva en el README.

## 2026-12-31 — Anuncio de la 0.7.0 al día y prueba final
Claude Code (Opus 5.6) para Eito · docs/anuncio-0.7.0
- El anuncio de Discord cuenta lo que entró después del día 29: linterna, mira, «L4D2 en Steam», el editor del menú, Reparar y el inglés. Cabe en un mensaje de 2,000 caracteres.
- Validación, sobre `d825bb8`: `build.ps1` completo (edición Beta, `dotnet test` 1122/1122, instalador de 83.8 MB); `scripts/pruebas/instalador.py` sin fallos; recorrido de la aplicación en español e inglés con un juego de mentira: secciones, poner mods y «Volver al juego original», que deja `gameinfo.txt` igual y los mods apagados.
- #38 sigue pasando: con los mods puestos y sus VPK borrados a mano, EITOX dice «Sin mods puestos» y el juego los sigue cargando. «Volver al juego original» lo resuelve.
- Pendiente: publicar la 0.7.0 (Juan) y, con el borrador, probar el paso de la 0.6.0 a la 0.7.0; Left 4 Dead 2 real con el editor nuevo del menú, y la linterna en un servidor oficial.

## 2026-12-31 — EITOX en inglés
Claude Code (Opus 5.6) para Eito · feat/idioma-ingles
- **Una lista** español → inglés (`src/ModLoader.Core/Idioma/ingles.json`, unas 3,000 entradas) y tres formas de usarla: `Lang.T` para textos fijos, `Lang.F` para frases con datos y `Lang.Show` para las que el motor guarda o lanza en español. En XAML, `{inf:T '…'}`. Sin traducción, sale el español (DU47).
- **Ajustes › General › Idioma**, el primero de la lista, con cada idioma escrito en el suyo. Al cambiarlo, EITOX ofrece reiniciarse.
- **Instalador:** pregunta el idioma, y sus pantallas, la licencia y la guía salen en él. Al actualizar o reparar respeta el que había; EITOX le pasa el suyo cuando se actualiza solo.
- **Dibujos:** los carteles «SALIDA» y la pintada de la pared del refugio tienen su versión en inglés, en la aplicación y en el instalador.
- **Fechas y números** en inglés: solo cambian las palabras; el orden y la coma o el punto son los de Windows.
- **Tres pruebas vigilan la lista:** que todo texto visible tenga inglés, que las frases con datos lleven los mismos huecos y que ninguna página tenga textos fuera de la lista. Para leer el código usan `Microsoft.CodeAnalysis.CSharp` (Microsoft, MIT), solo en el proyecto de pruebas.
- Validación: `dotnet test` 1122/1122 (27 nuevas). `scripts/pruebas/instalador.py` recorre los dos idiomas y la pregunta. Todas las secciones con capturas en los dos idiomas, y las españolas comparadas punto por punto con `main`: iguales salvo la tarjeta de Idioma y lo que depende de la hora o la carpeta. Cambio de idioma hecho con la aplicación abierta: pregunta, se cierra y vuelve en inglés.
- Pendiente: no se ha abierto Left 4 Dead 2 con esto, ni se ha probado una actualización real desde GitHub, la instalación «para todos los usuarios» ni `build.ps1` completo. La línea de comandos sigue solo en español.
- Visto y sin tocar: la guía, la licencia y el desinstalador en español nombran botones que ya no existen («Empezar de cero…», «Revisar ahora», «Juego › Restaurar originales»), y la puerta abierta del instalador lleva el fondo de The Parish anterior.

## 2026-12-31 — El editor por capas en «Menú del juego» y linternas que se tapan
Claude Code (Opus 5.6) para Eito · feat/editor-menu-del-juego
- **Fondo, Al abrir e Íconos** se hacen con el mismo editor que «L4D2 en Steam»: mover, achicar, recortar, quitar el fondo, textos, varias imágenes y los lugares de EITOX (DU48). El lienzo es una pieza común (`PictureBench`, `LayerPainter`); lo del menú está en `MenuArtViewModel` y `Services/MenuArt`. Cada sitio guarda su último diseño y se puede seguir otro día («Solo guardar» no toca el juego).
- **Lo de antes se conserva:** un fondo ajustado con las barras antiguas se abre igual en el editor, con su encuadre, su luz y su oscurecido. Los videos siguen con su recorte y sus barras.
- **Tapar mis linternas**, como los sprays: en Linterna, Inicio y Ajustes. Solo cambia lo que se ve en EITOX, y se dice en cada sitio; en el juego la linterna sigue igual. Tampoco sale su foto en Mis mods ni en Paquetes.
- Validación: `dotnet test` 1095/1095. Recorrido con un juego de mentira: los tres sitios hechos con el editor y puestos en el juego, un fondo de antes convertido y vuelto a poner, y la imagen movida y achicada con el ratón de verdad.
- Pendiente: no se ha abierto Left 4 Dead 2 con esto; lo que llega al juego lo hacen los mismos servicios de antes.

## 2026-12-31 — Linterna derecha con todas las armas y barras que se arrastran
Claude Code (Opus 5.6) para Eito · feat/linterna-derecha-y-barras
- **La linterna sale derecha con todas las armas** (H32, DU46), sin VScripts. Lo que la giraba era cada arma, no la imagen: al poner la linterna, EITOX prepara las armas del juego del jugador y las de sus mods (`WeaponLight`) y las mete en el paquete. Se quita la pregunta «¿Con qué armas la quieres derecha?». Si Steam cambia las armas, Inicio avisa.
- **Barras** de Sprays, Linterna, Mira y Menú del juego: se pulsa en cualquier punto y se arrastra, van de dos en dos, se detienen en los números redondos y al lado se puede escribir el número (`DragBar`, `NumberBox`, `BarScale`). Las de Autoexec y el volumen también se arrastran así, sin cuadro para escribir.
- **Encabezado de Linterna:** la que llevas puesta se pasea por todo el banner (`LightSweep`). Con las animaciones apagadas se queda quieta.
- Validación: `dotnet test` 1088/1088. En una copia del juego real, paquete hecho por EITOX con cuatro mods de armas: 19 armas derechas en un Versus local. Con el ratón de verdad: arrastrar, salirse de la barra, soltar y escribir en Linterna, Mira y «Colores» de Sprays.
- Pendiente: probarla en un servidor oficial; ahí alguna arma, como la Uzi, puede seguir girada. Un mod de arma suelto, fuera del paquete, también puede girarla en campaña. Quien ya tenía una linterna puesta tiene que ponerla otra vez.

## 2026-12-31 — Foto del mod completa y «Autoexec»
Claude Code (Opus 5.6) para Eito · feat/linterna-y-mira
- **Mis mods**: la foto de la ficha se ve entera, sin recortes y más grande (`MosaicImage.KeepsShape`); la ficha es más ancha. Una foto cuadrada deja sitio al nombre y a si funciona.
- **«Personalizar» se llama ahora «Autoexec»** y va entre «L4D2 en Steam» y «Reparar». Cambia también en los avisos, el README y la guía. El README tiene capturas nuevas de todas las secciones, con mods inventados.
- Validación: `dotnet test` 1048/1048 y capturas a 1536×928 y 1040×680 con fotos cuadradas y horizontales.

## 2026-12-31 — Lo que Eito encontró al probar la repasada
Claude Code (Opus 5.6) para Eito · feat/linterna-y-mira
- **«Al abrir» no cambiaba nada en el juego.** Se ponía como mod suelto, y el juego enseña esa imagen antes de cargarlos (H31). Ahora va dentro del paquete (`OpeningService`), sin quitar los mods que ya tiene. Quien la hubiera puesto antes tiene que elegirla otra vez.
- **La página volvía arriba al bajar rápido.** Eran dos fallos: cada giro de la rueda empezaba una animación nueva y, al juntarse, dejaban la página al principio; y Windows devuelve la barra a su sitio cuando el ratón se aleja de ella hacia un lado. `SmoothWheel` lleva ahora un solo movimiento por página y la barra solo atiende a lo que sube o baja.
- **Menú del juego** enseña el fondo que el jugador tiene puesto («Fondo 1 · puesto») aunque su archivo original ya no esté, y añadir otro no quita el que había.
- **Cambio entre secciones** más suave: la página nueva aparece poco a poco y espera a estar dibujada para empezar, también en las pestañas de Menú del juego, Reparar, Personalizar y Ajustes. Antes entraba en tres saltos y se perdía el principio.
- **«Que lo revise Steam»** lleva el azul y el logo de Steam en pixel art.
- Corregido por el camino: los botones claros y el de PayPal se quedaban oscuros con letra oscura al pasar el ratón; y abrir EITOX cuando ya estaba abierto enseñaba «Algo ha fallado» en vez de decirlo.
- Validación: `dotnet test` 1048/1048. En una copia del juego real, con los 57 mods de Eito en el paquete, la imagen elegida se ve al abrir y su fondo en el menú. Dentro del programa, rueda y barra a toda velocidad en las 12 zonas que se desplazan: llegan al final y no retroceden. Recorridos por la interfaz: fondos, «Al abrir» y vuelta, cuatro cambios de paquete, imágenes de Steam, linterna, mira, Ajustes, intro, romper el juego y arreglarlo, y volver al original.
- Pendiente: que Eito lo vea en su juego. La canción y los sonidos del menú no se han oído de oído, solo medido.

## 2026-12-30 — Repasada final antes de enseñarla al público
Claude Code (Opus 5.6) para Eito · feat/linterna-y-mira
- Lo pidió Eito, pensando en quien nunca ha tocado nada técnico: menos texto, sin tecnicismos y con color, sin perder funciones ni el pixel art. Cada sección tiene ahora su lugar y su color (DU40).
- **Inicio** enseña lo que el jugador lleva puesto: la foto y el nombre del paquete, su spray, su mira en la diana, su linterna y, en la tele, su fondo del menú o los cinco del juego, que van cambiando. Las redes llevan el borde de su color.
- **Mis mods**: la ficha dice en una frase si funciona y qué cambia; lo demás queda en «Ver detalles». **Paquetes**: el que está en el juego, en grande, y los otros con su foto y «Usar este».
- **Sprays, Linterna y L4D2 en Steam**: mismas herramientas con dibujos y colores, por pasos. **Mira**: cuatro pestañas y «Poner mi imagen» a la vista. **Menú del juego**: un color por parte en un solo panel.
- **Logo de EITO** en la esquina de los fondos del menú y de las imágenes de Steam. Se quita con la ✕ que lleva encima, con su interruptor o en Ajustes, y ya no vuelve (DU42).
- **Reparar**: señal roja y dos botones grandes. «Revisar y arreglar» busca y arregla lo que puede sin preguntar. «Volver al juego original» (`FreshStart`) quita el paquete, el menú, la visión y el autoexec, y apaga todos los mods sin borrar ninguno; si una parte falla, sigue con las demás y dice cuál (DU43).
- **Saltar la intro** se enciende y se apaga también si estaba puesto en las opciones de Steam (H30); solo en ese caso EITOX pide cerrar Steam.
- **PayPal** en «Sigue a Eito» y en «Califica nuestra app» (DU41). **Ajustes**: intro, tapar sprays, logo, carpetas de mods y de sprays, y volver a los ajustes de fábrica.
- **EITOX se abre siempre llenando la pantalla**, con la barra de tareas a la vista; en Ajustes › Pantalla se puede elegir ventana (DU44).
- Corregido por el camino: volver al original no soltaba el paquete en uso; la línea de tiempo de los videos del menú tapaba sus miniaturas; «Revisar y arreglar» no decía nada cuando no había nada que arreglar; la tele de Inicio salía sin imagen si el fondo se puso y luego se vació el editor (ahora el fondo guarda su imagen al lado).
- Validación: `dotnet test` 1042/1042, con pruebas nuevas de doce cambios seguidos entre seis paquetes, volver al original y el logo. Recorridos por la interfaz con un juego y un Steam de mentira: cambiar de paquete, romper el juego y arreglarlo, volver al original y poner otro paquete, menú con logo y sin él, linterna, mira, ajustes, intro y ventana. Capturas a 1040×680, 1264×761 y 1536×960, con mods y sin ninguno.
- Pendiente: que Eito la pruebe. Sin probar: «Volver al juego original» en un juego real, cerrar y abrir el Steam real para la intro, y si el logo queda bien en la esquina del menú real. En los videos del menú el logo no sale: RAD Video Tools los convierte sin poder añadir nada.

## 2026-12-30 — «L4D2 en Steam»: portada, fondo, logo y portada amplia
Claude Code (Opus 5.6) para Eito · feat/linterna-y-mira
- Idea de Eito. Sección nueva debajo de Personalizar: cambia cómo se ve Left 4 Dead 2 en la biblioteca de Steam. Cuatro tarjetas enseñan, sobre un dibujo de Steam con sus nombres, qué parte cambia cada imagen y su medida.
- El editor es el de la Linterna, a la medida de cada imagen: elegir, arrastrar o pegar una foto, moverla, estirarla, «Rellenar», «Entera», «Estirar», texto, capas, quitar fondo y color de atrás. También se puede empezar con uno de los diez lugares de EITOX. Al lado se ve «Ahora» y «Así quedará».
- Si el jugador ya tenía una imagen suya en Steam, se pregunta antes y se guarda: puede volver a ella o a la original. Las originales se leen del Steam de cada jugador; no se incluye ninguna.
- Steam solo enseña el cambio al reiniciarse (H30). EITOX lo avisa y lo reinicia si el jugador pulsa el botón; con el juego abierto no deja.
- El editor por capas es ahora común (`LayerEditor`, `LayerTools`, `LayerBoard`, `LayerToolbar`, `LayerList`): lo usan la Linterna y esta sección. En ventanas bajas el menú lateral se junta un poco para que quepan las once secciones.
- Validación: `dotnet test` 1021/1021. Recorrido por la interfaz con un Steam de mentira: imagen propia anterior, cambiar, volver a ella y a la original, reiniciar, juego abierto, cambios sin guardar, archivo dañado y sin cuenta. Recorrido de la Linterna repetido tras separar el editor. Con el Steam real de Eito, solo lectura.
- Pendiente: ver las imágenes en el Steam real después de reiniciarlo, y que Eito la apruebe.

## 2026-12-30 — «Mira»: cada jugador hace la suya
Claude Code (Opus 5.6) para Eito · feat/linterna-y-mira
- Idea de Eito. Sección nueva debajo de Linterna: 15 formas hechas, un editor de piezas (cruz, línea, punto, círculo, cuadro, flecha, corazón, estrella) que se mueven y agrandan con el ratón, o una imagen. Color, tamaño, grosor, separación, giro, borde negro y transparencia, con vista previa a su tamaño real, de noche y de día. También las de los mods: se usan tal cual o se copian.
- «Guardar y usar» la pone en el paquete, o crea uno, y apaga la mira normal en el autoexec. Si ya hay otra, un solo aviso lo dice. «Volver a la original» lo deshace. Al cambiar de paquete acompaña al jugador (`eitox_mira.vpk`).
- Los mods de interfaz se conservan: al armar el paquete se les quita solo su mira (H29). `VpkMerger` puede ahora juntar dos archivos (`VpkBlend`).
- Inicio enseña la mira que se ve y avisa si el jugador se quedó sin ninguna. En Personalizar, el tema «Mira» pasa a llamarse «Mira del juego» y dice cuándo se está viendo otra.
- La Linterna ya no tiene tope (DU39) y comparte el código con la Mira.
- Validación: `dotnet test` 995/995. Recorrido por la interfaz en juegos de prueba: sin paquete, con la mira de un mod, dejar la que había, volver a la original, copia de la de un mod, cambios sin guardar, juego abierto, imagen, GIF, archivo dañado, piezas con el ratón y borrar. En el juego real de Eito, con su paquete de 50 mods y respaldo verificado (devuelto igual al terminar): la mira se ve centrada en campaña y en un Versus local, y la del juego vuelve con «Volver a la original»; la linterna grande da 3,9 veces la luz de la original.
- Corregido gracias al juego real: el HUD de Eito traía otra mira en un archivo distinto, sin su última llave, y se veían las dos.
- Pendiente: que Eito la apruebe. Sin probar: el zoom del francotirador y un servidor oficial. Sigue «L4D2 en Steam».

## 2026-12-30 — «Linterna»: cada jugador hace la suya
Claude Code (Opus 5.6) para Eito · feat/linterna-y-mira
- Idea de Eito. Sección nueva debajo de Sprays: una imagen, un texto o una forma (corazón, estrella, rayo, luna) en la luz de la linterna, con capas, mover, estirar, recortar, girar, voltear, quitar fondo, ajustes, color de la luz, orilla, aro y deshacer. También la del juego y las de los mods: se usan tal cual o se hace una copia para cambiarla («Más brillante», «Más oscura», «Más suave», «Cálida», «Fría»).
- «Guardar y usar» la pone en el paquete, o crea uno si no hay. Si ya hay otra linterna, un solo aviso dice cuál es y deja elegir; ninguna se borra. Al cambiar de paquete, la linterna acompaña al jugador sin tocar el paquete guardado (`eitox_linterna.vpk`). Con el juego abierto se guarda y se pide cerrarlo para ponerla.
- Los datos medidos están en H27 y H28; plan y casos en [docs/planes/linterna-y-mira.md](planes/linterna-y-mira.md).
- Sprays no cambia: solo comparte la carga de imágenes y el modelo de «Quitar fondo». El menú lateral va un poco más junto para que quepa la sección, y ya no corta los nombres.
- Validación: `dotnet test` 926/926. Recorrido por la interfaz en un juego de pruebas: sin paquete, con otra linterna, volver a la del juego, copia de la original, la de un mod apagado, GIF, archivo dañado, borrar, juego abierto y ratón. En el juego real de Eito, con su paquete de 50 mods y respaldo verificado (devuelto igual al terminar): se ve en campaña y en un Versus local. Se probó con tope de luz; ese mismo día Eito pidió quitarlo (ver la entrada de «Mira»).
- Corregido por el camino: guardar mientras se leía la lista podía fallar con «acceso denegado», y un arrastre cortado por otra ventana se juntaba con el siguiente al deshacer.
- Pendiente: que Eito la vea; servidor oficial de Versus sin probar.

## 2026-12-29 — El instalador, a la vista en la portada
Claude Code (Opus 5.6) para Eito · docs/portada-instalador
- Lo pidió Eito. Botón «Descargar» animado debajo de la puerta y sección «Instalar» con los tres pasos: descargar, pasar el aviso azul (dibujo con dónde pulsar) y el instalador abriendo la puerta. Botones a la [página de EITOX](https://eito-tv.github.io/eitox/), que Eito publicó hoy en su sitio, y a Discord.
- Separadores con las cabeceras de la aplicación y pie con las figuras de «Contornos». Los hace `scripts/arte/adornos.py` con los dibujos que ya había: nada de internet ni de Valve. Son 2,3 MB más de imágenes.
- Validación: portada vista con el formato de GitHub en oscuro, claro y a lo ancho de un celular; todas las imágenes y enlaces a archivos existen. Sin cambios en el código de la aplicación.
- Pendiente: el instalador que se ve es el de la 0.7.0 y el botón baja la última publicada, que sigue siendo la 0.6.0 hasta que Juan publique.

## 2026-12-29 — Versión 0.7.0, lista para firmar y publicar
Claude Code (Opus 5.6) para Eito · chore/version-0.7.0
- Versión 0.7.0 (`FileVersion` 0.7.0.1) y sus novedades en `CHANGELOG.md`, que reúnen lo que la gente aún no tiene (#102 a #106). Sin cambios en el código de la aplicación.
- Anuncio de Discord y guía rápida de la 0.7.0; capturas de la portada con el número nuevo, y la 0.6.0 pasa a «Versiones anteriores».
- Validación:
  - `build.ps1`: 855/855 pruebas e instalador de 82,6 MB.
  - De la 0.6.0 a la 0.7.0, con el guion del instalador publicado debajo y otra identidad: se actualiza en silencio, los datos siguen y queda una sola entrada para quitar. Los 15 casos de `scripts/pruebas/instalador.py`, bien.
  - Con 43 mods puestos por la 0.6.0 en una copia del juego, la 0.7.0 los reconoce, conserva los ajustes y no cambia ningún archivo del juego al abrirse.
- Pendiente, en el PC de Juan: `publicar.ps1`, probar el borrador y «Publish release». Sin probar: la descarga y la firma de la actualización desde GitHub (la clave solo está allí) y la instalación «para todos los usuarios».

## 2026-12-29 — Repaso general, con ojos de quien nunca ha puesto un mod
Claude Code (Opus 5.6) para Eito · feat/repaso-novatos
- **Mis mods:** botón «Añadir mods» (Workshop de Steam, o uno o varios .vpk y .zip; también arrastrándolos). Sin mods, una pantalla con los tres pasos. Al volver a EITOX aparecen solos los que Steam haya descargado, y se avisa de los que faltan por bajar. Búsqueda vacía con salida.
- **Inicio:** botón «EITOX en GitHub», bienvenida mientras queden primeros pasos y avisos nuevos, cada uno con su arreglo: el juego dejó de usar tus mods (Steam lo actualizó), un archivo del juego está dañado y EITOX perdió sus notas.
- **Sprays:** textos más claros, nombres completos en la lista y nada que estorbe antes de poner la imagen.
- Errores corregidos, todos encontrados usando el programa:
  - «Volver aquí» dejaba el paquete a medias: las copias no lo guardan. Ahora anotan qué mods había (`BackupSet.Package`) y se combinan otra vez; con una copia antigua, el juego queda entero y sin mods, y se dice.
  - Al usar otro paquete, «Mis mods» seguía con las marcas del anterior y, al guardar, lo volvía a meter (`PackageGuide.Ticks`). Un mod propio metido desde «Paquetes» salía sin marcar y se perdía igual.
  - Con el juego en otro disco, o EITOX reinstalado sin sus datos, decía «Sin mods puestos» con el paquete dentro. Basta la marca del paquete (`MountState` ya no mira `FolderOwned`).
  - Tras una actualización de Steam había que quitar y poner los mods; ahora es un clic (`RepairMountMarks`).
  - Con `L4D2_DIR` mal puesto, una prueba podía acabar en el juego real (`GameLocator`).
  - Los sprays que trae el juego contaban como tuyos en Inicio. Los botones con icono no tenían nombre para los lectores de pantalla.
- Validación: `build.ps1` con 855/855 pruebas e instalador creado. Recorrido clic por clic en un entorno de pruebas (primer uso, añadir, poner, paquetes, sprays, quitar todo, volver atrás, cerrar y abrir) y con datos dañados, una operación cortada, `gameinfo.txt` vacío o restaurado por Steam y el juego abierto. En una copia del juego real: 67 mods con sus choques resueltos por EITOX (1,2 GB); Left 4 Dead 2 lee el paquete, el spray y la mira, y carga una partida con los mods a la vista. La instalación real, comparada antes y después, sin cambios.
- Pendiente: ver el spray pintado en una pared y la página del Workshop abierta desde el botón (Steam recibe la orden; no se fotografió).

## 2026-12-29 — Los diez fondos de Inicio, rehechos y con zombis
Claude Code (Opus 5.6) para Eito · feat/fondos-vivos
- Orden nuevo, que empieza en No Mercy, y opción «Cada 30 segundos», que es la de fábrica (DU36). El ajuste pasa de minutos a segundos (`SceneSeconds`); el de la 0.6.0 se convierte al leerlo.
- El cambio de fondo ya no espera a que acabe la canción ni la corta: la siguiente es la del lugar que haya en pantalla.
- Siluetas de infectados comunes en los diez fondos (`scripts/arte/comunes.py` y `Scenes/Commons.cs`): caminan, se paran, golpean y corren, en seis tamaños. El paso va atado a la distancia para que los pies no resbalen, y entran y salen por donde no se ve.
- Los diez dibujos, rehechos con más detalle y con nubes que pasan. Errores corregidos: el cable suelto de No Mercy, la casa del faro que volaba, el tren del metro que desaparecía (ahora se va entero), el avión de Dead Air que flotaba, el que cae allí (su estela se borraba de golpe y la explosión no se veía) y la guirnalda de la feria atada a nada.
- El coche del centro comercial es un fastback azul claro con el 22, como el de Jimmy Gibbs Jr.; dibujo propio, sin archivos del juego.
- Validación: `build.ps1` con 829/829 pruebas e instalador creado. Con el programa abierto en el entorno de pruebas, el fondo cambia solo cada 30 segundos y en el orden nuevo. Los diez, revisados cuadro a cuadro en varios momentos y en Inicio a 1280x800; No Mercy, además, a 1024x600 y 1600x900. Dibujar un cuadro cuesta entre 0,4 y 2,1 ms. Sin probar: escuchar el relevo de canciones con la música del juego.

## 2026-12-28 — Las redes en su propio botón y «Pray for Death» dos veces
Claude Code (Opus 5.6) para Eito · feat/redes-y-musica
- Botón «Sigue a Eito», largo y con arcoíris, encima de «Listo para jugar». Sale del pie del menú (DU35).
- Redes de Eito: a las cinco que había se suman Instagram, GitHub, Spotify, Xbox y su página. «Inicio» conserva las cinco primeras, que son las que caben.
- «Califica nuestra app»: tarjeta «Sigue a Juan», debajo de la de Eito, con GitHub, Instagram y TikTok.
- «Pray for Death» suena dos veces al abrir y después siguen las del menú, como antes. «Repetir» sigue igual.
- El adorno del menú (faroles, radar…) necesita ahora unos 45 px más de ventana para salir. Las capturas de la portada pasan a 1280x800.
- Validación: `build.ps1` con 824/824 pruebas e instalador creado. El orden de la música, con el reproductor real y canciones mudas de prueba: dos vueltas y luego las del menú; con «Repetir», siempre la del refugio. Capturas revisadas a 1280x800, 1600x900 y 1024x600. Sin probar: escucharlo con las canciones del juego y pulsar cada enlace desde la app (los nuevos y los de Juan responden desde fuera).

## 2026-12-28 — La puerta del refugio, como la del juego
Claude Code (Opus 5.6) para Eito · fix/barra-instalador
- Puerta redibujada desde cero para que se reconozca la de Left 4 Dead 2: planchas remachadas con la pintura roja gastada, franja de peligro, ventana con barrotes y un listón doblado, refuerzos torcidos, tranca y letrero EXIT. No lleva texturas de Valve ni de mods.
- «LEFT 4 DEAD 2», en la pared, ahora es spray que escurre, con letras gruesas y carcomidas. Son letras propias: la tipografía a la que recuerdan (Future Rot) no tiene una licencia clara.
- Cambia en todos los sitios donde sale: la entrada, el ícono de «Inicio», el instalador y el desinstalador, `banner-eitox.png` y las capturas y animaciones de la portada. Las propuestas viejas del banner se quedan como estaban.
- Se dibuja en `scripts/arte/escenarios.py` (`puerta_refugio` y `pintada`), `refugio.py` (ícono) y `banner_eitox.py` (`safe_door`).
- Validación: `build.ps1` con 818/818 pruebas; los 15 casos de `scripts/pruebas/instalador.py`; vistas una por una las capturas de la aplicación (ventana normal y pequeña), del instalador y de la portada. El banner solo cambia en el rectángulo de la puerta.

## 2026-12-28 — La barra del instalador avanza
Claude Code (Opus 5.6) para Eito · fix/barra-instalador
- La barra se quedaba en 0 % durante toda la copia y saltaba a 100 al final: en Inno Setup, un entero dividido entre otro da un entero.
- `scripts/pruebas/instalador.py` comprueba ahora que avance por el camino; copia algo de más peso para poder verlo. Si un caso falla, ya no deja ventanas abiertas.
- Actualización silenciosa: si otro programa tenía abierto un archivo de EITOX en ese momento, el instalador deshacía todo y dejaba la versión anterior. Ahora espera hasta 15 segundos a que quede libre.
- Validación: las dos comprobaciones nuevas fallaban antes de cada arreglo; después, 15 casos bien. La barra, vista con el EITOX.exe completo.

## 2026-12-28 — El instalador, dentro del refugio
Claude Code (Opus 5.6) para Eito · feat/instalador-refugio
- Ventana propia sobre Inno Setup, con el panel, las letras y el botón arcoíris de EITOX y la puerta del refugio a 24 cuadros por segundo: roja y con lluvia mientras se instala, verde y abierta al terminar. Al desinstalar, la puerta se cierra. Motivos en DU34.
- Sabe lo que hay antes de preguntar. La misma versión completa: «Ya tienes EITOX», sin forma de instalarla otra vez. Una anterior: «Actualizar». Archivos dañados o que faltan: «Reparar». Una más nueva: no deja ir hacia atrás. EITOX abierto: pide cerrarlo y sigue solo. Un segundo instalador a la vez trae al frente el primero.
- Menos pasos: una sola pantalla con la carpeta, el acceso del Escritorio y la licencia. Al actualizar no se repone un acceso que el jugador borró. Al desinstalar, «Conservar mis datos» es la primera opción y la que marca Intro.
- La animación respeta lo elegido en EITOX o, si no hay nada, en Windows, y se puede parar.
- `scripts/arte/puerta-instalador.cs` graba la puerta desde el código de la aplicación y `scripts/arte/instalador.py` la prepara: el instalador no tiene otra versión del dibujo. Fuera las cuatro imágenes de la marca anterior.
- Validación: `scripts/pruebas/instalador.py` (nuevo) recorre 13 casos con otra identidad, en un escritorio de Windows que no se ve, y no deja nada instalado. También con el instalador publicado de antes debajo, en inglés y a escala del 100 %. Medido con el EITOX.exe completo: la ventana sale en 1,3 s, 24 cuadros por segundo, sin parpadeos, 1,7 % de un núcleo y ninguna pausa de más de 0,1 s mientras copia. `dotnet test` 818/818.
- Pendiente: la instalación «para todos los usuarios» (pide administrador) y verlo a escala del 150 % o más. Llega a los jugadores con la próxima versión, que publica Juan.

## 2026-12-28 — Portada con la 0.6.0 ya publicada
Claude Code (Opus 5.6) para Eito · docs/portada-0.6.0
- Capturas y animaciones hechas de nuevo con la 0.6.0, en la misma edición que se descarga.
- La portada lleva a la descarga y explica el aviso de Windows. `ESTADO.md` ya no dice que falte publicar.
- Pendiente: el recorrido de actualizarse desde GitHub entre dos versiones publicadas y la instalación «para todos los usuarios».

## 2026-12-28 — Actualizaciones desde la aplicación
Claude Code (Opus 5.6) para Juan · feat/actualizaciones
- Al abrirse, EITOX mira la última release de GitHub y ofrece «Actualizar ahora», «Ver novedades» o «Más tarde». Descarga, comprueba la firma, instala y se vuelve a abrir. NetSparkle 3.1.0 sobre el instalador actual; motivos y opciones descartadas en [docs/planes/actualizaciones.md](planes/actualizaciones.md).
- `publicar.ps1`: prueba, compila, firma y deja la release en borrador. Nadie la recibe hasta pulsar «Publish release».
- Instalador: desinstalar en silencio ya no borra los datos del jugador.
- Anuncio de Discord y guía rápida de la 0.6.0.
- Validación: `dotnet test` 818/818. Con dos versiones de ensayo instaladas (otra identidad, clave de prueba y servidor local): actualizar, cancelar, «Más tarde» y un instalador alterado, que se rechaza.
- La clave de firma está creada: la pública, en `src/ModLoader.Services/clave-publica.txt`; la privada, solo en el PC de Juan. Publica quien la tenga.
- Pendiente: probar la descarga desde GitHub y la instalación «para todos los usuarios».

## 2026-12-28 — Versión 0.6.0, la primera oficial
Claude Code (Opus 5.6) para Juan · chore/version-0.6.0 (sobre feat/refugio-animado)
- Versión 0.6.0 (`FileVersion` 0.6.0.4) y novedades en `CHANGELOG.md`, con el formato que espera el script de publicación. Fuera «beta» de lo que ve el jugador: bienvenida, «Opinar», instalador, licencia, guía rápida, créditos y portada.
- La edición que se compila se sigue llamando Beta por dentro (`EitoxEdition`): no cambia nada para el jugador y las actualizaciones automáticas dependen de ese nombre.
- Sin etiqueta a propósito: el script de publicación la crea y se detiene si ya existe.
- Validación: `build.ps1` completo: `dotnet test` 804/804 e instalador `EITOX-Setup-0.6.0.exe` generado (81 MB); la app y sus propiedades dicen 0.6.0. El instalador no se ha instalado.
- Pendiente: fusionar #94 y esto en `main`, y publicar. Eito probó la versión (lo comunicó Juan).

## 2026-12-28 — Arreglos de la revisión del PR 94
Claude Code (Opus 5.6) para Juan · fix/revision-94 (sobre feat/refugio-animado)
- «Frases»: la tecla quitada deja de soltarse en cada arranque en cuanto el juego la olvida. Se limpia al abrir EITOX, al pulsar «Jugar» y al cerrarse el juego con EITOX abierto.
- Contornos: ningún color dura menos de 56 imágenes, así el parpadeo no pasa de 3 por segundo ni a 300 FPS, diga lo que diga el jugador. Con pocos FPS va más lento, y la vista previa lo enseña igual.
- «Menú del juego»: si un cambio falla, el juego y la copia de EITOX quedan iguales; antes podía volver sola la canción anterior.
- «Apagar el mod» ya no quita los títulos del Workshop de la lista. Instalador y guía de la beta: «Volver atrás» en lugar de «Copias y papelera». Créditos de `Escenas` y `Contornos`. A 1024×600 caben el menú entero y «No disponible».
- Validación: `dotnet test` 804/804 y capturas a 1536×816 y 1024×600, con datos y juego de prueba.
- Pendiente: verlo en el juego real. Si se juega siempre desde Steam sin abrir EITOX, la tecla se sigue soltando hasta la próxima vez que se abra. DU7 y DU32 siguen por decidir.

## 2026-12-28 — The Parish de entrada, fondo a elegir y «Pray for Death» en bucle
Claude Code (Opus 5.6) para Eito · feat/refugio-animado (PR 94, en borrador) · varios commits
- Inicio abre siempre con The Parish y sigue en orden fijo (DU33). En «Ajustes › Pantalla» se elige con qué fondo abre, cada cuánto cambia o si se queda uno; «Como viene» lo deja como al principio.
- «Ajustes › Sonido»: interruptor para repetir «Pray for Death». Apagado, suena una vez y siguen las del menú.
- Las secciones de Ajustes llevan ícono. «Califica nuestra app» muestra las redes de Eito.
- Validación: `dotnet test` 800/800. En la app abierta, con datos y juego de prueba: la canción se repite, al apagarlo termina y sigue la del menú; elegir fondo se ve y se guarda al momento.
- Incluye `main` hasta el PR 95 (no perder el borrador de Sprays al guardar).
- Pendiente: escuchar si se nota la unión al repetirse la canción.

## 2026-12-28 — «Menú del juego», «Califica nuestra app» y saltar la intro
Claude Code (Opus 5.6) para Eito · feat/refugio-animado (PR 94, en borrador) · varios commits
- «Fondos» pasa a ser «Menú del juego» (DU29): fondo, imagen al abrir, íconos, canción y sonidos. Los huecos vacíos enseñan el original y los pasos. Avisa si un mod suelto cambia lo mismo.
- Música (DU31): al abrir suena una vez «Pray for Death», la del refugio al empezar un capítulo; después, las canciones del menú. Entrada más baja y un botón para elegir cuándo cambia el escenario.
- «Califica nuestra app» (DU32), debajo de «Reparar»: pasos para dar la estrella en GitHub y cuántas lleva.
- Página de Eito nueva: el escenario de Inicio detrás, un cuadro de diálogo («¿Tienes dudas o quisieras participar agregando algo? ¡Contáctame! :)») que lleva a su Discord, y sus redes en fichas iguales.
- Personalizar: «Ver autoexec» pasa abajo a la izquierda, con vuelta en el mismo sitio.
- «Jugar» cierra EITOX de serie y puede saltar la intro (DU30).
- Sprays: tres pasos numerados, explicación de cada tipo y herramientas solo cuando ya hay imagen.
- Dependencia nueva: NAudio 2.2.1 (MIT), para convertir audio con los códecs de Windows.
- Validación: `dotnet test` 793/793. La música, en la app abierta: «Pray for Death» al entrar y, a los 32 s, la del menú. En un juego de prueba, puestos desde la pantalla una imagen PNG, una canción M4A y un sonido MP3: el addon sale con el formato del original y, al volver atrás, desaparece. La música sigue sonando minimizado (sesión de audio activa, con señal). CPU: 0,2 % con la ventana detrás de otras y 0,1 % minimizado; memoria, 121 MB.
- Pendiente: el repositorio es privado; mientras lo sea, los jugadores no pueden abrirlo ni darle estrella, y la página lo dice. Verlo en el juego real (canción, sonidos, imagen al abrir, `-novid`, contornos animados) y medir CPU con la ventana delante.

## 2026-12-28 — Segunda vuelta de «El Refugio»: mapas, Personalizar y Reparar
Claude Code (Opus 5.6) para Eito · feat/refugio-animado (PR 94, en borrador) · varios commits
- Diez escenarios de mapas en Inicio, cada uno con su canción; menú lateral decorado según el mapa; entrada nueva con «LEFT 4 DEAD 2» pintado; redes como botones; el spray se puede ocultar.
- Ajustes: la música puede seguir con EITOX minimizado (apagado de serie).
- «Personalizar» con tres vistas: Fácil, Todas las opciones y Ver autoexec (editar, copiar, reemplazar, borrar con copia, abrir su carpeta). Contornos con parpadeo y arcoíris, sobre personajes pixel propios.
- «Reparar»: lista de lo revisado, «O dime qué te pasa» y vuelta a un momento anterior.
- Corregido: con el juego a medio instalar, EITOX decía que el juego no conocía comandos buenos.
- Para Juan: Eito pidió personajes, infectados y letreros de los mapas en pixel art (cambia DU7). Todo es dibujo propio, sin archivos de Valve; anotado en DUDAS.md.
- Validación: `dotnet test` 760/760 y capturas a 1024x600 y 1280x752, con datos y juego de prueba.
- Pendiente: probar con el juego real (contornos animados incluidos), y lo que sigue en la entrada de arriba.

## 2026-12-27 — «El Refugio» en toda la app, con sonido y música del juego (DU28)
Claude Code (Opus 5.6) para Eito · feat/refugio-animado (PR en borrador) · 8 commits
- Parte de `fix/arreglos-inicio` (#92, que trae #90) y une #93 y #91. Resuelve el conflicto de #90 con `main`.
- Pixel art en toda la app: puerta animada al abrir, «Tu equipo» en Inicio con cinco objetos, una escena por sección e íconos propios. Todo es original y sale de generadores incluidos en el repositorio. Va a 12 cuadros por segundo y se para con el juego abierto o la ventana minimizada.
- Sonidos y música del menú (`ModLoader.Services/Sounds`): se leen del juego instalado de cada jugador; no se incluye nada de Valve. Suena la música original; la de un mod, solo si se elige en Ajustes. Se callan al jugar, al cambiar de ventana o al minimizar.
- Textos cortos y sin tecnicismos. «Reparar» junta revisión, copias, papelera e historial. Las copias antiguas se ven con los nombres nuevos sin tocar sus archivos.
- Si Windows tiene las animaciones apagadas, pregunta una sola vez.
- Corregido: la lista de mods se ponía blanca mientras una página trabajaba; los botones de copias y papelera se podían pulsar sin elegir nada; Inicio decía «Paquete sin nombre» con un paquete puesto.
- Corregido en ventanas pequeñas: Sprays conserva el lienzo a la vista (`WorkColumn`), la mira pasa sus ajustes debajo de la vista previa (`SideBySide`) y los nombres de Inicio no se cortan.
- Validación: `dotnet test` 681/681. Cada commit compila. Capturas a 1024x600, 1280x672, 1400x860 y 1536x864. CPU por sección: 1,4–2,5 % de un núcleo. Todo con juegos y datos de prueba.
- Pendiente: probarlo con Left 4 Dead 2 abierto y con la biblioteca real de Eito; los sonidos están medidos, no escuchados. A 1024x600 las herramientas de Sprays se desplazan («Quitar imagen» queda más abajo) y los botones de zoom tapan una esquina del lienzo. Los avisos cubren unos segundos la esquina inferior derecha.
- Sigue en borrador: Eito quiere mejorarlo más. No se fusiona hasta que él lo apruebe, con la sesión de jugadores (DU19) y #35.
## 2026-12-28 — Repositorio público: cómo contribuir y avisar de fallos
Claude Code (Opus 5.6) para Juan · docs/repo-publico
- `CONTRIBUTING.md`, `SECURITY.md` y plantilla para reportar fallos. Los textos que decían que el código es privado, al día; en la licencia solo se quita esa frase.
- Revisión del historial (#13), incluidas las ramas de los PR: gitleaks no encuentra claves, y no hay ID de Steam ni carpetas de usuario. Siguen a la vista los correos de los commits y `l4d2-banner.jpg`, el banner antiguo (DU11).
- Validación: enlaces internos y formato de la plantilla.
- Pendiente (Eito): activar los avisos privados de seguridad y la protección de `main`. Por decidir entre los dos: la licencia y si se reescribe el historial.

---
## 2026-12-28 — Portada del repositorio, ya público
Claude Code (Opus 5.6) para Eito · docs/portada
- Eito hizo público el repositorio. La portada enseña el programa pantalla por pantalla, con el pixel art de EITOX; lo técnico queda plegado al final. Las capturas son de la próxima versión (PR 94) y lo dice.
- Las fotos viejas pasan a `docs/versiones-anteriores.md`.
- Revisión de lo publicado: 393 commits, 76 PR, los textos de issues y PR, 352 registros de Actions y las imágenes de `docs`. Sin claves, contraseñas, Steam ID ni rutas con nombre de usuario. Sí se ven los correos de autor de los commits, y en el historial sigue `l4d2-banner.jpg` (#13).

## 2026-12-27 — Sprays: de la imagen al juego en dos clics (#17)
Claude Code (Opus 5.6) para Eito · feat/spray-rapido · 3 commits
- Botón «Guardar y equipar»: guarda el spray y lo deja puesto (`cl_logofile` en el autoexec). Es el botón principal; «Guardar en carpeta de Sprays» queda debajo. Sin nombre pone uno libre, `mi_spray`, `mi_spray_2`… (`SprayInstaller.FreeName`, DU27).
- Si el spray se guarda pero el autoexec no se puede escribir, lo dice y el spray queda en la lista para equiparlo después.
- `SpraySelection` (Services): qué spray usa el juego, sacado de `SprayCreatorViewModel` para poder probarlo. Mismo comportamiento.
- Nombres: «Corazón» se guarda como `corazon` (antes `corazn`), y los nombres reservados de Windows (`nul`, `con`, `com1`…) llevan un guion bajo.
- Corregido: un spray de otro programa con espacios o mayúsculas en el nombre («Bocchi Rock») iba a la papelera sin preguntar al guardar cambios; ahora pide confirmación, como los demás ajenos.
- Corregido: lo que se cambia en el lienzo mientras se guarda ya no se da por guardado, y un lienzo nuevo no se queda con el nombre del anterior.
- DU25: las ramas de GitHub se borran solo con el OK de Juan (estaba mal anotado).
- Validación: `dotnet test` 622/622 (16 nuevas). Con el editor real y juegos de prueba, 52 comprobaciones: estático, GIF, lenticular, modo lectura, nombre ocupado propio y ajeno, juego abierto, sin juego, autoexec bloqueado y carpeta que no se puede escribir. En `EITOX.exe`, por UI Automation: elegir imagen y «Guardar y equipar» dejan los cuatro archivos y la línea del autoexec. Capturas a 1280x672 y 1536x826.
- Pendiente: verlo en una partida (Eito) y la revisión de Juan, porque toca Sprays.

---

## 2026-12-27 — Cabos sueltos: consola, git y notas del equipo de Eito
Claude Code (Opus 5.6) para Eito · fix/cabos-sueltos · 5 commits
- CLI: un archivo abierto por otro programa (el paquete Versus con el juego abierto), sin permiso o sin conexión termina con un mensaje y código 2; antes, con una excepción sin controlar. Prueba nueva en `tests/ModLoader.Tests/Cli/`.
- `SteamLocator`: si Windows no deja leer la clave de Steam o la ruta guardada no es válida, equivale a no encontrar Steam y se puede elegir la carpeta a mano.
- README y `ModLoader.App.csproj`: `build.ps1` no deja copia en el Escritorio; solo ocurre con `-p:EitoxCopyBuild=true` a mano.
- Encargo `2026-11-26-git-sin-cabos-sueltos.md`: cada rama ya fusionada tiene su etiqueta `archivo/<rama>` y se quitaron las locales. Regla nueva en [FLUJO_TRABAJO.md](equipo/FLUJO_TRABAJO.md): no se cierra una sesión con commits sin subir ni ramas sin PR (DU25).
- Equipo de Eito: una sola copia de EITOX, `EITOX.exe` en el Escritorio, que se renueva desde `main`. Detalle en [MOVES_LOG.md](MOVES_LOG.md).
- Validación: `dotnet test` 606/606. En un juego de prueba, con el paquete bloqueado: `versus --deactivate` sale con código 2 y el paquete queda igual (mismo SHA-256); al soltarlo, se quita bien. Menú principal con RAD: tramo de 10 s de un video de 1 minuto, 1920x1088, sin franja abajo en el video convertido; con dos fondos, los cinco archivos del menú solo contienen esos dos, y «Volver al fondo original» devuelve los cinco con el mismo SHA-256.
- Sin probar: nada de esto dentro del juego real. La lectura del registro de Steam sin permiso no se ha simulado.
- Pendiente: ver en el juego los fondos y los íconos (Eito) y #35.

---

## 2026-12-27 — Inicio y nombres en español (DU26, cierra E10)
Claude Code (Opus 5.6) para Eito · fix/arreglos-inicio (sale de feat/piel-refugio) · 3 commits
- Encargo `2026-11-26-arreglos-rapidos-inicio.md`. Un solo nombre por cosa: «Mis mods» (antes ModLoader, como dice DU8), «Sprays», «Mira» y «Comentarios», también en el instalador y en los textos de la beta. En el editor de sprays, «Guardar spray» y «Actualizar spray».
- Inicio sin «Próximamente»: fuera HUD, Optimización, los tres perfiles sin hacer (#19) y «Limpiar caché». En su sitio, «Menú principal» y «Configuración», que ya existen y no se veían desde Inicio. La sección se llama «¿Qué quieres hacer?» y «Perfiles rápidos» pasa a «Tus paquetes».
- Portada: queda la pintada «EITOX» y se quita el título repetido. El pie de la barra lateral se lee entero.
- LERP: «Paquetes de margen (cl_interp_ratio)» salía cortado; ahora pasa de línea, igual que los nombres de las opciones.
- Va sobre `feat/piel-refugio` (#90) porque los dos tocan las mismas líneas de cuatro archivos: así Juan no tiene que resolver choques.
- Validación: `dotnet test` 605/605; 28 capturas a 1920x1032, 1536x826 y 1280x672 (una pantalla 1080p a 100, 125 y 150 %) antes y después, y Herramientas a 1280x672. Son tamaños de ventana equivalentes, no monitores con ese escalado. [Antes y después](auditorias/inicio-2026-12-27/antes-despues.png).
- Pendiente: visto bueno de Juan a la portada sin el título en Silkscreen.

---

## 2026-12-22 — Piel «El Refugio» en toda la app, lista para revisar (DU17, DU18)
Claude Code (Opus 5.6) para Juan · feat/piel-refugio · PR en borrador, sin fusionar hasta que Eito apruebe
- La piel de la prueba de concepto llega a todas las páginas, ventanas y diálogos: colores, esquinas y tamaños de letra salen de `Theme.xaml`. Fuera el violeta y los brillos; el arcoíris queda solo en el logo y en «Jugar» (antes lo llevaban otros botones y «Jugar» no); Silkscreen, solo en títulos de página y logo.
- Se dejan a mano los colores que son contenido: vista previa del menú y de los glows, selectores de color, cuadrícula de transparencia y redes.
- Licencias SIL OFL 1.1 de Rubik y Silkscreen en `licenses/`, `THIRD-PARTY-NOTICES.md`, `CREDITOS.md` y créditos de la app.
- Fuera el código de medición (`PerfMode`, `--perf`, `--a11y`, `medir-biblioteca.ps1`): sigue en `poc/*`.
- Textos ilegibles o cortados corregidos: «Desactivar» y «Activo» en un paquete activo, «Combinar con mi autoexec», «Elegir este», «Mis Sprays», los rótulos de Glows y «Listo para Left 4 Dead 2».
- Validación: `dotnet test` 605/605; todas las páginas a 1536×816 y 1024×600; ventanas de conflictos, resumen, paquete guardado, importar autoexec, spray con imagen y diálogo de peligro, abiertas en un sandbox sin avisos ni errores. 55 combinaciones de color cumplen (texto ≥4,5:1, controles ≥3:1). Con «Menos animaciones», 0 % de píxeles cambian tras pasar de página.
- Antes y después: [auditorias/piel-2026-12-22/antes-despues.png](auditorias/piel-2026-12-22/antes-despues.png).
- Pendiente: visto bueno de Eito; alto contraste de Windows (DU21), sin soporte ni probado: los estilos usan `StaticResource` y no cambian con el tema de Windows, así que no sale barato. A 1024 px de ancho el panel del autoexec sigue cortado, igual que en `main`. Quedan plurales «(s)» fuera de la Biblioteca y el velo detrás de los diálogos.

---

## 2026-12-22 — Kit de la sesión con jugadores al día (DU19)
Claude Code (Opus 5.6) para Juan · docs/kit-sesion · 2 commits (y `f095e1e` y `feb0f6b` en poc/refugio-minimalista)
- La piel trae 0.6.0-beta.3 (#87, #88). Kit de `..\_poc-sesion-jugadores\` con las dos versiones en edición Beta.
- Corregidos tres fallos del kit del día 16: ediciones distintas en cada versión, tareas 1 y 2 imposibles con los addons de prueba y diálogo de bienvenida en cada arranque. Detalle en [auditorias/poc-biblioteca-2026-12-12.md](auditorias/poc-biblioteca-2026-12-12.md).
- Piel: el marco de la tarjeta ya no corta el botón de abajo a 125 y 175 % (`Theme.xaml`, estilo `ModRow`).
- Validación: 605/605 en la piel, también tras ese arreglo. Con los lanzadores y por UI Automation, en las dos versiones: buscar, marcar, ver advertencias, filtrar los marcados, quitar uno, cancelar una desinstalación y crear el paquete, sin avisos ni errores en el registro.
- Pendiente: reclutar de 3 a 5 jugadores.

---

## 2026-12-21 — Publicación de 0.6.0-beta.3 para testers
Claude Code (Opus 5.6) para Juan · chore/publicar-beta3 · 1 commit
- Eito aprobó la versión, incluidas la primera Configuración (DU23) y los créditos con Juan como codesarrollador (DU24, cerrada). Lo comunicó Juan.
- CHANGELOG con fecha y versión publicada anotada en `ESTADO.md`.
- `CREDITOS.md` decía todavía beta.2 y `docs/beta/LEEME-BETA.md`, beta.1; los dos van dentro del instalador: corregidos. Por eso el instalador publicado se genera de nuevo y no es el que revisó Eito; el código de la app es el mismo.
- Instalador de la edición Beta con `build.ps1` (pruebas incluidas) desde `main` tras esta fusión; copia y SHA-256 en `..\_archive-ModLoader\2026-12-21_release-v0.6.0-beta.3\`; etiqueta `v0.6.0-beta.3` sobre ese commit.
- Pendiente: entregarlo a los testers y probar «Jugar» con Minimizar y Cerrar en Steam real.

---

## 2026-12-17 — Versión 0.6.0-beta.3 e instaladores para Eito
Claude Code (Opus 5.5) para Juan · chore/version-beta3 · 1 commit
- Fusionados #83, #84, #85 y #86 (con `gh pr checks` en verde antes de cada uno); ramas guardadas como `archivo/<rama>` y borradas.
- Versión a `0.6.0-beta.3` (`FileVersion` 0.6.0.3) en `Directory.Build.props`, `installer/EITOX.iss`, `LICENSE.txt` y `CHANGELOG.md`, para que el instalador con Configuración, redes y barra nueva no se confunda con el beta.2 de los testers. Lo decidió Juan.
- Instaladores de las dos ediciones con `build.ps1` para que Eito los revise: `EITOX-Setup-0.6.0-beta.3.exe` (Beta) y `EITOX-Setup-0.6.0-beta.3-Developer.exe` (Full), en `..\_archive-ModLoader\2026-12-17_v0.6.0-beta.3-para-eito\` con `SHA256.txt`. Comparten `AppId`: instalar uno reemplaza al otro.
- Validación: 605/605 pruebas; las dos ediciones arrancan en un sandbox con `EITOX_DATA` y su versión en el registro («0.6.0-beta.3 (Beta)» y «· Developer»), y capturan todas sus páginas, Configuración incluida.
- Pendiente: no está publicada (sin etiqueta `v0.6.0-beta.3`); se publica cuando Eito la apruebe (DU23, DU24). Sin probar la instalación en sí ni «Jugar» con Steam real.

---

## 2026-12-16 — Configuración (primera versión)
Claude Code (Opus 5.5) para Juan · feat/configuracion · 1 commit
- **Dónde y cómo.** Página nueva «Configuración» al pie de la barra lateral, encima de «Eito» (DU8, DU23). Sigue el patrón de Steam, Discord y Vortex:
  - categorías a la izquierda y ajustes a la derecha;
  - cada fila lleva su explicación y el control a la derecha, como en la Configuración de Windows;
  - cada cambio se guarda al momento en `config\settings.json`, sin botón «Guardar».
- **General:** al pulsar «Jugar», dejar EITOX abierto, minimizarlo o cerrarlo. Si hay una operación en curso, minimiza en vez de cerrar.
- **Juego:**
  - la carpeta del juego, con los mismos comandos que la página Juego;
  - los detalles del Workshop, que ya se guardaban pero no tenían interruptor.
- **Carpetas:** datos, respaldos y registros, solo para verlas y abrirlas. Moverlas arriesgaría los respaldos.
- **Accesibilidad:**
  - **Tamaño de la interfaz** (100, 110, 125, 150 %): una escala sobre el contenido de cada ventana (`UiPrefs`).
    - El modo compacto se mide en píxeles de la interfaz.
    - Los diálogos crecen con ella para que no se corten.
  - **Animaciones** («Como en Windows», «Menos», «Todas»). Se apagan las decorativas:
    - la entrada de la página, de los avisos y de los diálogos;
    - la elevación de las tarjetas;
    - el destello de un spray guardado;
    - la del logo de carga.
  - Los indicadores de progreso y la vista previa de los sprays animados se siguen moviendo. «Como en Windows» sigue *Efectos de animación* también con EITOX abierto.
- **Sin interruptor:** la vista y el orden de la Biblioteca y la barra plegada se recuerdan al cerrar.
- **Barra lateral:**
  - el botón de plegar sube a la cabecera, junto al logo (debajo con la barra plegada);
  - los elementos pasan de 9 a 7 px de relleno vertical.

  Sin eso, «Configuración» no cabía a 1080p al 125 %.
- **Modo de capturas:** saca las cuatro categorías (`settings-*.png`) y aplica la escala de la interfaz.
- **Fuera:** tema, colores y alto contraste, que esperan a K2 (DU23, actualizada).
- **Validación:**
  - `dotnet test` 605/605: 4 pruebas nuevas de ajustes, que se guardan, se leen, y un archivo viejo o editado a mano da los valores por defecto;
  - capturas a 1536×816 al 100 % y a 1700×950 al 150 %;
  - todos los controles con nombre para Narrador;
  - en vivo, elegir 125 % lo guarda en `settings.json` al momento.
- **Pendiente:**
  - que Eito lo revise;
  - probar «Jugar» con «Minimizar» y «Cerrar» con Steam real;
  - probar «Menos animaciones» a ojo.

---

## 2026-12-16 — Barra lateral: logo entero y botón de plegar visible
Claude Code (Opus 5.5) para Juan · fix/barra-lateral · 1 commit
- **Logo.** Con la barra plegada (68 px) no cabía: el logo mide 40 px más 12 de relleno, y el hueco era de 44. Se recortaba por la derecha desde que existe la barra. Ahora los márgenes laterales bajan a 8 px en ese modo, y el botón del logo ya no lleva el margen derecho de 8 px del estilo base de los botones, que se comía ese espacio. El logo queda entero y centrado (comprobado con la captura ampliada).
- **Botón de plegar.** No mostraba nada, porque el estilo con las flechas estaba como estilo implícito en `TextBlock.Resources` y el estilo explícito `Icon` lo pisaba. Ahora:
  - lleva la flecha y el texto «Plegar menú», o solo la flecha con la barra plegada;
  - se oculta cuando la ventana es tan estrecha que la barra va plegada a la fuerza (`State.IsCompact`), porque ahí no hacía nada.
- Abrir la barra al pasar el cursor por encima se descartó:
  - se abre sin querer al ir hacia el contenido;
  - no sirve con teclado;
  - tapa la página.
- Validación: capturas a 1280×800 (barra plegada) y 1700×900 (desplegada), a 120 ppp.

---

## 2026-12-16 — Redes con ícono y color
Claude Code (Opus 5.5) para Juan · feat/redes-iconos · 1 commit
- Los botones de redes llevan el ícono de la red en su color: la tarjeta «Redes de Eito» de Inicio, la página de Eito y los créditos de Feedback.
- En la página de Eito, cada tarjeta lleva además el borde en ese color.
- Los íconos son de Simple Icons (CC0) y van como trazos dentro de `SocialIcons` (`Infrastructure/Branding.cs`), sin archivos de imagen.
- TikTok, X y GitHub van en blanco: su color de marca es negro, y sus guías permiten el blanco sobre fondo oscuro. El resto de colores dan al menos 3:1 sobre las tarjetas.
- Los botones mantienen su nombre para Narrador.
- Juan añade su TikTok (`@juanvelasco.tsx`) en los créditos y en `CREDITOS.md`.
- `THIRD-PARTY-NOTICES.md` cita Simple Icons y aclara que las marcas son de sus dueños.
- Validación:
  - capturas de Inicio, Eito y Feedback;
  - los trazos se compararon con los SVG de Simple Icons 16.41.0;
  - `dotnet test` 601/601.
- Pendiente: que Eito lo vea, porque la página es suya (DU24).

---

## 2026-12-16 — Narrador comprobado de oído y piel al día
Claude Code (Opus 5.5) para Juan · docs/narrador-oido · 1 commit
- Juan encendió Narrador con una compilación de `main` en el sandbox: leyó el aviso «Paquete creado…». El pendiente de la entrada anterior queda cerrado.
- `poc/refugio-minimalista`: se fusionó `main` sin conflictos, así que la piel también anuncia los avisos.
- Validación en la piel:
  - `dotnet test` 601/601;
  - `escuchar-avisos.cs` capta 1 anuncio con el texto del aviso.
- Pendiente:
  - revisar la piel en el monitor de Juan, con los efectos apagados y con alto contraste;
  - la sesión con jugadores.

---

## 2026-12-16 — Narrador anuncia los avisos
Claude Code (Opus 5.5) para Juan · fix/narrador-avisos · 1 commit
- Los avisos de abajo a la derecha (toasts) ya se anuncian al aparecer. En WPF, marcar una región activa no basta: hay que lanzar `LiveRegionChanged` desde código. Lo hace la propiedad adjunta `LiveNotice.Announce` (`Infrastructure/LiveNotice.cs`) en el texto del aviso. Hallazgo de la prueba de concepto, criterio 3d de §4.7.
- `--screenshots` muestra ahora un aviso y lo guarda en `toast.png`.
- Validación:
  - `scripts/pruebas/escuchar-avisos.cs` escucha lo que Windows recibe para Narrador: 0 anuncios sin el arreglo y 1 con él, con el texto del aviso;
  - `dotnet test` 601/601.
- Pendiente: oírlo con Narrador encendido (lo comprueba Juan); los diálogos no lo necesitan porque toman el foco.

---

## 2026-12-16 — Prueba de concepto de la Biblioteca: Silkscreen y sesión preparada (DU19, jornada 4 de 4)
Claude Code (Opus 5.5) para Juan · poc/refugio-minimalista (sin fusionar), docs/poc-jornada-4 · 1 commit en la rama de prueba y 1 de documentos
- Alternativa B, elegida por Juan: el título en Silkscreen se ajusta al escalado para que cada píxel de la fuente ocupe píxeles enteros de pantalla. Mide 16 px a 100 %, 19,2 px a 125 % y 21,3 px a 150 %, y se recalcula al cambiar de monitor. Además, `UseLayoutRounding` en la ventana evita que el título empiece a mitad de píxel.
- A 125 % (el monitor de este PC) los trazos pasan de anchos desiguales a múltiplos exactos de 3 px. Corrección a la jornada 3: solo las capturas a 125 % son reales en este PC.
- Prueba de desenfoque: en la piel destaca «Crear paquete», aunque el botón de jugar de la barra lateral compite un poco.
- Kit de la sesión con jugadores fuera del repositorio (`..\_poc-sesion-jugadores\`): las dos versiones, 100 addons de prueba que se reinician en cada arranque y la hoja de sesión. Los dos lanzadores están probados.
- Validación: `dotnet test` 601/601; la auditoría de accesibilidad no cambia; las capturas a 1280×672 están sin cortes.
- Pendiente:
  - Juan revisa la piel en su monitor y con los efectos de Windows apagados, y recluta de 3 a 5 jugadores;
  - Narrador y los avisos, como arreglo aparte para `main`;
  - el texto de la OFL.

  Informe: [auditorias/poc-biblioteca-2026-12-12.md](auditorias/poc-biblioteca-2026-12-12.md).

---

## 2026-12-16 — Prueba de concepto de la Biblioteca: comprobación (DU19, jornada 3 de 4)
Claude Code (Opus 5.5) para Juan · poc/medicion y poc/refugio-minimalista (sin fusionar), docs/poc-jornada-3 · 4 commits en las ramas de prueba y 1 de documentos
- Herramientas en `poc/medicion`: `EITOX --a11y <csv>` (controles alcanzables con Tab, lo que lee Narrador, tamaño y foco) y `EITOX_SCREENSHOT_DPI` para capturar a 125 y 150 %.
- Piel: nombres accesibles para las cifras de la cabecera y los botones del detalle (7 sin nombre en `main`); las animaciones de la ventana usan las duraciones de §4.3 y valen cero con «Efectos de animación» apagado; la barra de progreso deja el cian.
- Capturas a 1024×600, 1280×672 y 1400×860, a 100, 125 y 150 %, de `main` y de la piel: sin textos cortados en ninguna.
- No cumple: Silkscreen a 20 px no cae en su rejilla de píxeles (grises a 100 %, trazos desiguales a 125 %), y Narrador no anuncia los avisos (tampoco en `main`). Alternativas de Silkscreen en el informe: [auditorias/poc-biblioteca-2026-12-12.md](auditorias/poc-biblioteca-2026-12-12.md).
- Validación: `dotnet test` 601/601 en la piel.
- Pendiente (jornada 4): elegir y aplicar la alternativa de Silkscreen, avisos para Narrador si cabe, prueba en el monitor de Juan a 125 % y con los efectos apagados, y preparar la sesión con jugadores.

---

## 2026-12-15 — Carpeta de trabajo de Eito centralizada
Claude Code (Opus 5.5) para Eito · main (sin rama) · sin commits
- En el equipo de Eito, el repositorio pasa a `C:\Proyectos\EITOX\repo` (con el worktree `repo-alto` y `_archive-ModLoader` al lado) y las compilaciones, instaladores y pruebas manuales del Escritorio a `C:\Proyectos\EITOX\Builds`, `Instaladores` y `Pruebas`. Detalle, verificación y cómo deshacerlo en [MOVES_LOG.md](MOVES_LOG.md). Sin cambios de código.
- Validación: `dotnet test` 599/599 antes y después; `build.ps1` completo sin errores; 22 capturas con `--screenshots` en un entorno aislado; git igual salvo las rutas de los worktrees.
- Pendiente: `build.ps1` no pasa `-p:EitoxCopyBuild=true`, aunque lo dicen el README y el comentario de `ModLoader.App.csproj`; hoy la copia a `EITOX_Builds` solo ocurre con ese parámetro a mano (corregido en los textos el 2026-12-27).
