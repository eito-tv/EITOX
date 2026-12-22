# Prueba de concepto de la Biblioteca (DU19) — medición de `main`

*2026-12-12 · Jornada 1 de 4 · Claude Code para Juan*

Base de comparación de la prueba de concepto ([auditoría de interfaz §4.6–4.7](auditoria-ui-2026-12-06.md)). La piel nueva (`poc/refugio-minimalista`) se medirá exactamente igual y se comparará con estas cifras.

## Método

- **Código:** rama `poc/medicion` (no se fusiona). Es `main` más:
  - `EITOX --perf <csv>` (`src/ModLoader.App/PerfMode.cs`);
  - el generador `scripts/pruebas/generar-biblioteca.cs`;
  - `scripts/medicion/medir-biblioteca.ps1`.
  - El método completo está en el README de `scripts/medicion/` de esa rama.
- **Datos:** bibliotecas generadas de 100, 500 y 1 000 addons, siempre con la misma semilla, así que son los mismos addons en cada medida:
  - seis tipos de contenido;
  - títulos largos;
  - miniaturas de unos 50 KB;
  - uno de cada cinco en `workshop`.
  - Nada de terceros.
- **Condiciones:** edición Beta, ventana de 1400×860, monitor de 60 Hz, mismo equipo, PC sin uso durante la medida.
- **Repeticiones:** una pasada de calentamiento (llena la caché de miniaturas) y tres medidas; se toma la mediana. Cada medida va por separado.
- **Desplazamiento:** continuo durante 10 s, a 60 px por fotograma, rebotando entre los extremos.

## Resultados (mediana de 3)

| Medida | 100 | 500 | 1 000 |
|---|---|---|---|
| Lista: fotogramas de más de 33 ms | 4,2 % | 1,7 % | 1,2 % |
| Lista: CPU media al desplazar | 14,1 % | 14,7 % | 9,6 % |
| Cuadrícula: fotogramas de más de 33 ms | 0,3 % | 0,5 % | 0,7 % |
| Cuadrícula: CPU media al desplazar | 6,1 % | 3,7 % | 4,0 % |
| Percentil 95 del fotograma (lista y cuadrícula) | 16,7 ms | 16,7 ms | 16,7 ms |
| Memoria privada al abrir la Biblioteca | 256 MB | 534 MB | 862 MB |
| Memoria privada tras desplazar | 408 MB | 981 MB | 1 280 MB |
| Búsqueda («tank») | 53 ms | 82 ms | 132 ms |
| Borrar la búsqueda | 46 ms | 39 ms | 74 ms |
| «Seleccionar todos» | 14 ms | 25 ms | 53 ms |
| Deshacer «Seleccionar todos» | 4 ms | 18 ms | 46 ms |

Arranque, con `medir-arranque.ps1` (mediana de 3, en caliente). La app abre en Inicio, así que el tamaño de la biblioteca casi no influye:

| | 100 | 500 | 1 000 |
|---|---|---|---|
| Ventana visible | 1,77 s | 1,58 s | 1,53 s |
| Biblioteca escaneada | 2,14 s | 1,99 s | 2,11 s |
| Memoria privada en reposo (en Inicio) | 191 MB | 202 MB | 202 MB |

## Cómo leer estas cifras

- **El percentil 95 no discrimina:** sale 16,7 ms en todo porque el monitor va a 60 Hz y WPF no dibuja más rápido. Para comparar las dos ramas sirven los fotogramas de más de 33 ms y la CPU media. El criterio §4.7.2 («no empeorar más de un 10 %») se aplica a esas dos medidas y a la memoria.
- **Ruido:** los fotogramas lentos son pocos y varían mucho entre repeticiones. Una de las tres medidas de 100 en lista dio 35 %, frente a 0,8 % y 4,2 % las otras dos. Por eso se usa la mediana y, si una diferencia cae dentro de ese margen, se repite antes de concluir nada.
- **CPU en porcentaje del equipo completo:** se divide entre todos los núcleos.

## Hallazgo: la cuadrícula no se virtualiza

La Biblioteca se abre en cuadrícula (`IsGridView = true` por defecto) y la cuadrícula usa un `WrapPanel`, que crea **todas** las tarjetas, cada una con su miniatura decodificada a 400 px. La lista sí se virtualiza (`VirtualizingStackPanel`). Por eso la memoria crece con el tamaño de la biblioteca: unos 0,7 MB por addon solo con abrir la Biblioteca, y 1,28 GB tras desplazar con 1 000 addons.

- **Impacto hoy:** con unos 80 mods, una biblioteca habitual, son unos 250 MB y no se nota. Con 500 o más, ya pesa.
- **No es de la piel:** viene de `main` y la prueba de concepto no lo corrige, porque su diff no toca la lógica (§4.6). Si lo corrigiera, la comparación mezclaría dos cambios.
- **Opciones para corregirlo aparte:**
  1. Un panel en cuadrícula virtualizado. WPF no trae uno, así que habría que escribirlo (unas 200 líneas) o agrupar los mods en filas.
  2. Decodificar las miniaturas de las tarjetas al tamaño real de la tarjeta. Es barato, pero solo reduce el problema.
  3. Abrir en lista por defecto. Es una decisión de producto, de Eito.

---

# Jornada 2 — la piel y la comparación

*2026-12-12 · Rama `poc/refugio-minimalista` (sale de `poc/medicion`; no se fusiona)*

## Qué lleva la piel

- **Paleta de §4.3:** cuatro tonos de superficie, filete de 1 px y borde de control `#64718a`. Un color por papel:
  - cian: selección y foco;
  - claro `#e8edf5` con texto oscuro: la acción primaria;
  - verde, ámbar y rojo: estados;
  - arcoíris: solo el logo y el borde de «Jugar».
- **Geometría y tipos:** esquinas rectas; escala de 5 tamaños (12, 13, 14, 16 y 20).
- **Fuentes:** Rubik en todo el texto y Silkscreen en los títulos de página y el logo, incrustadas (SIL OFL 1.1).
- **Botones:** 36 px, 32 en listas y 44 en «Jugar» (DU18).
- **Movimiento:** el paso del ratón cambia solo el tono, sin animaciones, así que nada se mueve con los efectos de Windows apagados.
- **Biblioteca:**
  - los colores escritos a mano pasan a la paleta;
  - el botón del paquete deja de cambiar de color (verde, azul o violeta) y es siempre la acción primaria clara;
  - los 13 plurales con «(s)» se escriben bien.
- **Alcance del diff:** `Themes/Theme.xaml`, `Views/LibraryPage.xaml`, la barra lateral de `MainWindow.xaml`, las dos fuentes y los textos de `LibraryViewModel`. No toca la lógica. `dotnet test`: 601/601.

## Mejoras de §4.7 que ya se pueden contar

| Medida | `main` | Piel | Objetivo |
|---|---|---|---|
| Colores escritos a mano en `LibraryPage.xaml` | 42 | 0 | 0 ✓ |
| Radios de esquina en la Biblioteca | 8 | 1 (0 px); el interruptor, aparte | 1 ✓ |
| Tamaños de letra en la Biblioteca | 12 (de 9 a 40) | 5 (de 12 a 20) | 5, mínimo 12 ✓ |
| Variantes de botón | 5 más las de la barra del paquete | 4: secundario, primario, sin borde y peligro. «Jugar» es el primario con borde arcoíris | 4 ✓ |
| Plurales con «(s)» en `LibraryViewModel` | 13 | 0 | 0 ✓ |
| Colores con más de un papel | Cian para acción y selección | Cian solo para selección y foco, salvo la barra de progreso (pendiente) | Ninguno: casi |
| Contraste del texto (peor caso) | — | 4,97:1 (rojo sobre Superpuesto) | ≥4,5:1 ✓ |
| Contraste del borde de control (peor caso) | Por debajo de 3:1 (A2) | 3,28:1 | ≥3:1 ✓ |

## Rendimiento: el método tuvo que cambiar

- **El problema:** la primera comparación enfrentaba las cifras de `main` de la jornada 1 con las de la piel medidas dos horas después, y daba la piel entre un 11 y un 54 % más cara en CPU y hasta el doble de lenta al buscar.
- **Por qué no valía:** al volver a medir `main` con el mismo ejecutable y los mismos datos, también había empeorado. La CPU de la cuadrícula con 500 pasó de 3,7 % a 5,9 % y la búsqueda de 82 a 99 ms. El estado del PC cambia entre sesiones.
- **La corrección:** `medir-biblioteca.ps1` mide ahora las ramas **alternadas en la misma sesión** (main, piel, main, piel…). Las cifras de la jornada 1 sirven para describir `main`, no para compararlo.
- **La sospecha de la fuente:** se midió también la piel con la fuente de `main` (Segoe UI) para aislar Rubik, porque es una fuente variable y WPF no las maneja del todo bien. Alternando, no hay una diferencia clara entre las dos.

Medición alternada (mediana de 3; entre corchetes, la diferencia frente a `main`):

| Medida | 100 | 500 | 1 000 |
|---|---|---|---|
| CPU al desplazar la lista | 14,5 → 14,1 % [−3 %] | 12,4 → 11,2 % [−10 %] | 8,9 → 8,3 % [−8 %] |
| CPU al desplazar la cuadrícula | 11,4 → 10,3 % [−10 %] | 4,2 → 3,0 % [−29 %] | 4,7 → 4,2 % [−12 %] |
| Memoria al abrir la Biblioteca | 256 → 244 MB [−5 %] | 519 → 520 MB [0 %] | 868 → 858 MB [−1 %] |
| Memoria tras desplazar | 412 → 391 MB [−5 %] | 987 → 1 006 MB [+2 %] | 1 285 → 1 291 MB [+1 %] |
| Búsqueda | 171 → 82 ms [−52 %] | 99 → 62 ms [−38 %] | 66 → 60 ms [−9 %] |
| Borrar la búsqueda | 90 → 62 ms | 45 → 49 ms [+10 %] | 106 → 115 ms [+8 %] |
| «Seleccionar todos» | 30 → 28 ms | 23 → 21 ms | 43 → 44 ms |
| Fotogramas de más de 33 ms, lista | 31,5 → 15,4 % | 1,0 → 0,8 % | 1,0 → 1,4 % |
| Fotogramas de más de 33 ms, cuadrícula | 17,8 → 0,7 % | 0,3 → 0,2 % | 0,2 → 0,7 % |

**Lectura.**
- **Criterio §4.7.2:** la piel cumple. La CPU y la memoria no empeoran más de un 10 % en ningún tamaño, y la búsqueda no es más lenta. La CPU incluso baja, quizá porque las tarjetas ya no tienen esquinas redondeadas ni animaciones en el paso del ratón. Es una hipótesis; no está medida por separado.
- **«Borrar la búsqueda»:** sube un 8–10 % con 500 y 1 000, dentro del ruido. Los rangos de las tres medidas se solapan: con 500, `main` dio de 42 a 71 ms y la piel de 44 a 107.
- **Fotogramas lentos:** con 100 addons varían muchísimo en las dos ramas, de 0,2 a 38 %. Con 500 y 1 000 las diferencias son de 1 a 3 fotogramas de unos 600. No permiten concluir nada a esa resolución.

## Pendiente para la jornada 3

- **Adaptabilidad:** ventanas de 1024×600, 1280×672 y 1400×860, y escalados del 100, 125 y 150 %. Incluye la nitidez de Silkscreen a 125 % y cómo dibuja WPF los pesos de Rubik, que como fuente variable sale con su instancia por defecto y la negrita sintetizada.
- **Accesibilidad:** recorrido con Tab, Narrador, objetivos de al menos 24×24 px, y sin animaciones con los efectos de Windows apagados.
- **Integridad funcional:** buscar, filtrar, ordenar, favoritos, marcar, seleccionar todos, conflictos, crear paquete, detalle y menú, igual que en `main`.
- **Lo que falta de la piel:**
  - los íconos de navegación en pixel art (necesitan arte, no los dibujo yo);
  - la línea de luz de 1 px en lo elevado;
  - los colores de los estados, que vienen del conversor `Tone` en C# (el azul de «info» no está en la paleta);
  - la barra de progreso, todavía cian;
  - el texto completo de la OFL, que hay que añadir junto a las fuentes antes de distribuirlas.
- **Sesiones con jugadores (3 a 5):** dependen de Juan.

---

# Jornada 3 — comprobación de los criterios obligatorios

*2026-12-16 · Ramas `poc/medicion` y `poc/refugio-minimalista` (sin fusionar)*

## Herramientas nuevas (en `poc/medicion` y traídas a la piel)

- **`EITOX --a11y <csv>`:** recorre los controles de la Biblioteca que se alcanzan con Tab, en lista, en cuadrícula y con el detalle abierto. De cada uno anota lo que lee Narrador (el nombre de su `AutomationPeer`), su tamaño y si dibuja el anillo de foco.
- **`EITOX_SCREENSHOT_DPI=120|144`:** dibuja las capturas al 125 % o al 150 % de densidad.
  - Es una aproximación: el texto se dibuja a esa densidad, pero el redondeo de la maqueta sigue al monitor.
  - Para el escalado real hay que mirar la app en un monitor a ese escalado. El PC de Juan está a 125 %.

## Resultado por criterio (§4.7)

| Criterio obligatorio | Resultado | Detalle |
|---|---|---|
| 1. Integridad funcional | Cumple | `dotnet test` 601/601. El diff frente a `main` solo toca `Theme.xaml`, `LibraryPage.xaml`, la barra lateral, las fuentes, los textos de `LibraryViewModel` (plurales) y las duraciones del movimiento: ninguna lógica. Las capturas recorren todos los filtros, el detalle, la cuadrícula, la selección, el aviso de vanilla y el editor de paquetes sin errores; `--perf` busca, marca y desmarca. Sin probar: crear un paquete de verdad en el juego, que usa el mismo código que `main`. |
| 2. Rendimiento | Cumple | Jornada 2, medido alternando. |
| 3a. Contraste | Cumple | Texto ≥4,97:1 y borde de control ≥3,28:1 en todos los tonos. |
| 3b. Foco visible | Cumple | Los 243 controles alcanzables con Tab dibujan el anillo, salvo el buscador, que lo marca con su borde cian. |
| 3c. Narrador nombra todos los controles | Cumple tras corregir | `main` tiene 7 botones sin nombre: las cuatro cifras de la cabecera, «Ver en Steam», «Ubicación» y «Desinstalar». La piel les pone nombre y queda en 0. |
| 3d. Narrador anuncia los avisos | No cumple (tampoco en `main`) | Los avisos y el texto de estado no son regiones activas. En WPF eso pide código (`LiveRegionChanged`), no solo XAML. |
| 3e. Objetivos de al menos 24×24 px | Cumple | `main` tiene dos por debajo: plegar el menú (16×20) e «Información del límite de peso» (21×16). Con los botones de 36 px de la piel, 0. |
| 3f. Sin animación con los efectos de Windows apagados | Cumple en el código; sin probar en marcha | La Biblioteca ya no tiene animaciones (`main` tiene 6 entre la página y el tema). Las de la ventana (cambio de página y arranque) usan las duraciones de §4.3, que valen cero si `SystemParameters.ClientAreaAnimation` es falso. Falta verlo con el ajuste apagado, que es una opción del sistema. |
| 4a. Sin textos cortados a 1024×600, 1280×672 y 1400×860 | Cumple | Igual que en `main`: a 1024×600 las cifras de la cabecera pasan a dos filas en las dos ramas. A 1024×600 el detalle tiene poco alto, el contenido se desplaza y nada se corta, aunque los botones de 36 px le quitan algo de sitio. |
| 4b. Silkscreen nítida a 100, 125 y 150 % | **No cumple** | A 20 px cada píxel de la fuente mide 2,5 px de pantalla: ya a 100 % salen columnas grises, y a 125 % los trazos tienen anchos desiguales. Según §4.6, hay que aplicar una alternativa antes de seguir. |

## Silkscreen: alternativas

Silkscreen dibuja en una rejilla de 8 píxeles por em: solo es nítida si cada uno de sus píxeles ocupa un número entero de píxeles de pantalla.

| Opción | Coste | Pros | Contras |
|---|---|---|---|
| A. Títulos en Rubik; Silkscreen solo en el logotipo | Una línea | Nítido siempre y sin riesgo | Se pierde parte de la identidad en los títulos |
| B. Tamaño de Silkscreen ajustado al escalado (por ejemplo 16 px a 100 %, 19,2 px a 125 % y 16 px a 150 %), para que cada píxel de la fuente caiga en píxeles enteros | Unas 25 líneas (un conversor con el DPI de la ventana) | Conserva la identidad | Solo se puede comprobar de verdad en un monitor a cada escalado; el tamaño del título cambia un poco según el escalado |
| C. Rótulos como imagen de pixel art a escala entera | Arte por página | El más fiel al plan | Necesita arte de Eito y no escala con los textos |

Con 16 px (que ya está en la escala) sale nítida a 100 % y a 150 %, pero no a 125 %.

## Lo que falta de la piel

- **Íconos de navegación en pixel art:** necesitan arte.
- **Línea de luz de 1 px:** no se hizo.
- **Texto completo de la OFL:** hay que añadirlo junto a las fuentes antes de distribuirlas.
- **Estado vacío:** su ícono usa el color del filete (`Border`) y casi no se ve. Pasa igual en `main`, y la ilustración temática está prevista.
- **Hecho:** la barra de progreso ya no es cian. Los colores de `Tone` (azul para «info», naranja para «solo campaña») se quedan: cada uno tiene un único papel.

## Siguiente: jornada 4 (la última)

Aplicar la alternativa de Silkscreen que se elija, hacer que Narrador anuncie los avisos si cabe en el tiempo, comprobar la piel en el monitor de Juan a 125 % y con los efectos de Windows apagados, y dejar preparada la sesión con jugadores. Alto contraste (DU21): sin probar; cambiar el tema de Windows es un ajuste del sistema.

# Jornada 4 — Silkscreen al escalado y sesión preparada

Juan eligió la alternativa B el 2026-12-16. Commit `e41e385` en `poc/refugio-minimalista`.

## Qué cambia

- **Tamaño del título según el escalado.** `App.FitPixelTitles` elige cuántos píxeles de pantalla ocupa cada píxel de la fuente: el número entero más cercano al tamaño de diseño de 20 px, y ante empate, el menor. Resultado: 16 px a 100 %, 19,2 px a 125 %, 21,3 px a 150 % y 20 px a 200 %. Se recalcula al arrancar y al mover la ventana a otro monitor (`DpiChanged`). Son 15 líneas.
- **Posiciones en píxeles enteros.** Con el tamaño correcto, el título aún salía con una columna gris en cada trazo porque empezaba a mitad de píxel. `UseLayoutRounding` en el estilo de la ventana redondea todas las posiciones a píxeles de pantalla. Afecta a toda la ventana; en las capturas no se ve ningún desplazamiento.

## Resultado

Corrección a la jornada 3: el PC de Juan, donde se hicieron las capturas, está a 125 %. La maqueta se redondea al escalado del monitor, así que solo las capturas a 125 % reflejan lo que se ve en pantalla. Las de 100 % y 150 % son aproximaciones y no sirven para juzgar si un píxel cae entero.

Título a 125 % (captura real), en la zona del título de la Biblioteca:

| | Píxeles grises | Anchos de trazo (px) |
|---|---|---|
| Antes (20 px fijo) | 381 | 2, 3, 6, 8, 9, 12: desiguales |
| Después | 115 | 3, 6, 9, 12: todos múltiplos de 3 |

Los grises que quedan están en el hueco interior de la D y la B, por cómo está dibujada la fuente.

- **Criterio 4b:** cumple a 125 %. A 100 % y 150 % el cálculo da píxeles enteros (2 y 4), pero falta verlo en un monitor a ese escalado.
- **Sin regresiones:** las 601 pruebas pasan. La auditoría de accesibilidad da los mismos resultados (246 controles; sube porque el redondeo deja visible «Actividad» en la barra lateral a 672 px de alto). Las capturas a 1280×672 no muestran nada cortado.

## Prueba de desenfoque (§4.6)

Se compararon `main` y la piel con mods marcados, desenfocadas unos 8 px.

- **En `main`** destaca el botón verde «Crear paquete», pero compite con el violeta de la barra lateral y del botón de vista.
- **En la piel** destaca «Crear paquete» en blanco. El único elemento que compite es el botón de jugar de la barra lateral, que es la otra superficie blanca. Si en la sesión alguien lo confunde con la acción principal, ese botón pasa a contorno.
- **Aviso:** las miniaturas de prueba son ruido de colores y pesan más que las reales.

## Sesión con jugadores: preparada

El kit está fuera del repositorio, en `C:\modloader-eitox\_poc-sesion-jugadores\`:
- `main` y `piel`;
- una plantilla con 100 addons y un juego de prueba;
- `abrir-main.cmd` y `abrir-piel.cmd`, que empiezan de cero en cada arranque y no tocan el juego real;
- `HOJA-DE-SESION.md`, con el protocolo de §4.6 y una ficha por participante sin datos personales.

Los dos lanzadores se probaron. Falta que Juan reclute de 3 a 5 jugadores.

**Puesto al día el 2026-12-22.** El kit del día 16 no servía para la sesión:
- `main` era edición Beta y `piel`, Full: se comparaban interfaces distintas.
- Las tareas 1 y 2 no se podían hacer: todos los «Tank» eran locales (bloqueados) y ningún mod tenía advertencias.
- `main` mostraba en cada arranque el diálogo de bienvenida de la beta.

Ahora las dos son edición Beta de 0.6.0-beta.3 (`main` es el ejecutable publicado; `piel` sale de `feb0f6b`). Dos de los 100 addons se cambiaron por «Tank dorado» y «Rifle con cargador doble» (con advertencia), también generados. La hoja ajusta las tareas 1, 2, 4 y 6 a los textos y reglas de la app.

Defecto de la piel visto al comprobarlo y arreglado el mismo día (`feb0f6b`): a 125 y 175 %, el botón de las tarjetas con etiqueta perdía el borde de abajo. El relleno del marco (9 + 9) daba medio píxel, que se perdía al redondear. Medida la tarjeta real a 100, 125, 150, 175 y 200 %, marcada y sin marcar: ya no se recorta.

## Queda sin hacer al cerrar las 4 jornadas

- **Narrador no anuncia los avisos (3d): resuelto.**
  - Fallaba también en `main`, así que se arregló ahí (#82, el mismo día): ahora cada aviso se anuncia al aparecer.
  - Juan lo oyó con Narrador encendido el 2026-12-16: leyó el aviso del paquete creado.
  - La piel lo recibió fusionando `main` en `poc/refugio-minimalista` sin conflictos. Allí `dotnet test` da 601/601 y `escuchar-avisos.cs` capta 1 anuncio con el texto del aviso.
- **Pendiente de revisar con Juan:**
  - la piel en su monitor a 125 %;
  - la piel con los efectos de Windows apagados;
  - el alto contraste.

  Son ajustes del sistema que no se tocan sin él.
- **Fuera de la piel:** el diálogo y la página de Eito usan Silkscreen con negrita sintética y tamaños sin ajustar.
- **De jornadas anteriores:** el texto completo de la OFL y los íconos en pixel art.
- **Decisión:** la sesión con jugadores decide, con DU19, si la piel sigue adelante.