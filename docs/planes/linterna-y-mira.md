# Linterna y Mira: plan y casos

Idea de Eito, 2026-12-30. Orden: prueba en el juego (hecha), Linterna y Mira (hechas; Eito las probó) y «L4D2 en Steam» (hecha, falta que Eito la pruebe). Cada paso se prueba antes de seguir. Iba a entrar después de la 0.7.0; Eito pidió subirlo antes de que se publicara (2026-12-31).

## Comprobado en el juego (2026-12-30, partida local, con respaldo)
| Qué | Resultado |
|---|---|
| Linterna hecha con `VtfFile` (DXT1, 512, con mipmaps) | El juego la acepta, suelta y dentro del paquete |
| Orientación | Depende del arma. **Giran la imagen 90° a la derecha:** SMG, SMG con silenciador, M16, AK-47, SCAR (`rifle_desert`), escopetas de bombeo, cromada, automática y SPAS, M60, lanzagranadas, Scout, francotirador militar y Magnum. **La dejan derecha:** pistola, MP5, SG552, rifle de caza, AWP, katana, motosierra, botiquín y bomba |
| Brillo | Un círculo blanco (255) añade 6.3 veces la luz de la original; el cálculo con gamma 2.2 da 6.4 |
| Mod suelto y paquete con linterna | Gana el suelto (en campaña) |
| Mod suelto y paquete con mira | Salen **las dos** miras |
| Mira como `ImagePanel` en `resource/ui/hud/itempickup.res` | Nítida; fija al disparar; sigue en el suelo y en tercera persona |
| Mira normal encendida (`crosshair 1`) | Se ven las dos: hay que apagarla |
| Cambiarla con el juego abierto | No se ve hasta reabrirlo |

**Corregido el 2026-12-31 (H32):** la orientación depende del modelo de cada arma, y EITOX la arregla en todas. La de la tabla se midió con los modelos del paquete de Eito; con los del juego se confirmó solo en el M16. `cfg/addonconfig.cfg` del juego bloquea los mods sueltos en Versus, Scavenge y Survival versus (leído, no probado).

**Sin comprobar:** la mira con el zoom del francotirador, y las dos en un servidor oficial.

## Reglas
1. La linterna y la mira van **en el paquete**: es lo único que carga en todos los modos (DU14).
2. Solo una linterna y una mira activas. Las demás se quedan guardadas, nunca se borran.
3. La imagen sale derecha con todas las armas: EITOX prepara las del jugador al poner la linterna (DU46).
4. La luz puede ser más grande y más brillante que la original del juego (DU39).
5. Al armar el paquete, la mira entra en el `itempickup.res` que ya gane (el de otro mod o el del juego), y los demás archivos del HUD pierden solo la mira que traigan (H29). Así convive con otros mods de interfaz, también al cambiar de paquete.
6. Un solo aviso, antes de guardar, con lo que va a pasar. Se pregunta solo si hay que elegir.

## Casos
| El jugador tiene… | EITOX hace |
|---|---|
| Nada: ni paquete ni linterna o mira | Crea un paquete con lo suyo y lo activa |
| Paquete sin linterna o mira | La añade a ese paquete |
| Paquete que ya trae una (o varias) | Dice cuál es y ofrece «Sí, cambiarla» o «Dejar la que tengo» |
| Una suelta y encendida, sin paquete | La apaga al poner la suya |
| Paquete con una y otra suelta | Lo dice en un solo aviso y deja solo la suya |
| Varios paquetes guardados | Solo cambia el activo. Al activar otro, la suya lo acompaña sin modificar ese paquete |
| Un mod de interfaz que toca el mismo archivo | Conserva ese mod y añade la mira (regla 5) |
| Una hecha en EITOX y quiere otra | La cambia; la anterior sigue en su lista |
| Quiere volver a la original | «Volver a la original» deja la del juego y enciende la mira normal. La de otro mod sigue en la lista, con «Usar esta» |
| Su mira salió con el paquete y la normal está apagada | Inicio lo dice, con un botón para ponerla otra vez. Al activar otro paquete vuelve sola |

## Errores previstos
| Problema | Respuesta |
|---|---|
| El juego está abierto | Deja guardar el diseño; para ponerlo pide cerrar el juego |
| Falla a medias o se cierra EITOX | Todo vuelve a como estaba (`TransactionJournal`) |
| Falta espacio o el paquete pasa de 4 GB | Lo dice antes de escribir |
| Imagen dañada, enorme o de un formato raro | Lo dice y no cambia nada |
| Imagen pequeña | Avisa que puede verse borrosa |
| Imagen negra o casi vacía | Avisa que la linterna no va a alumbrar |
| GIF o video | Usa un cuadro y lo dice: la linterna y la mira son fijas |
| Mira muy grande o muy tenue | Tamaño con límite y vista previa de noche y de día |
| Alguien borró el archivo del mod | Lo vuelve a crear desde el diseño guardado |
| El `itempickup.res` de otro mod no se entiende | Pone la mira igual, con el archivo del juego |
| El autoexec enciende la mira normal | Cambia solo esa línea |
| No encuentra el juego | El mismo aviso de las demás secciones |

## Editores
La Linterna tiene su editor por capas (`FlashlightEditor`) y la Mira el suyo por piezas (`CrosshairEditor`); comparten el guardado (`DesignStore`), el historial (`History`), la entrada al paquete (`CompanionService`) y la base de la página (`OwnPartPage`). Sprays conserva el suyo: solo comparten la carga de imágenes (`PictureFiles`), el modelo de «Quitar fondo» (`SubjectModel`) y las operaciones de imagen (`ImageOps`).
- **Linterna:** capas y su orden, texto, brillo, contraste, nitidez, recortar, girar, voltear, quitar fondo y deshacer; además color de la luz, orilla suave, aro y diseños para empezar.
- **Mira:** formas hechas; editor de piezas (cruz, cuadrito, flecha, punto, círculo, línea) con tamaño, grosor, separación, giro, color y borde; o una imagen. «La del juego» queda como botón para volver, y sus ajustes siguen en «Autoexec».

## Pruebas al terminar cada una
Los casos de la tabla en el sandbox (`scripts/pruebas/`) y una pasada en el juego real con respaldo: con un paquete que ya trae la suya, y sin paquete.
