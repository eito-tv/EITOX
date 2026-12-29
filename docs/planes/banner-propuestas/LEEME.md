# Banner de Inicio: propuestas

Sustituye a `l4d2-banner.jpg`, que parecía arte de Valve. Todo es pixel art original de EITO, generado con
[`scripts/arte/banner_eitox.py`](../../../scripts/arte/banner_eitox.py) a partir del kit de escenarios procedurales de la
biblioteca de pixel art de EITO (`06_Sprites8bits/_herramientas/kit_3D`, se importa y no se copia).

| Archivo | Qué es |
|---|---|
| `propuesta-A-refugio.png` | A · Refugio: calle a ras de suelo, la puerta del refugio con su luz roja como foco |
| `propuesta-B-niebla-roja.png` | B · Niebla roja: plano abierto, la horda a contraluz de bengalas entre coches abandonados |
| `propuesta-C-muro-eitox.png` | C · Muro EITOX: «EITOX» pintado en la pared del callejón del refugio. **Elegida (2026-11-23)** |
| `propuesta-*-en-inicio.png` | Simulación aproximada del bloque de Inicio a 1100 y 1630 DIP (no es la app) |
| `captura-inicio-100.png`, `captura-inicio-125.png` | La app real con la propuesta C, al 100 % y al 125 % de escala de Windows |

## Reglas que cumple
- Lienzo de arte 928 × 116 ampliado ×4 por vecino más cercano (3712 × 464). Se comprueba al generar: cada bloque de 4×4 es de un solo color.
- Sin desenfoque ni texto suavizado (el script los desactiva en el kit), sin reducción automática de paleta.
- Solo infectados comunes genéricos, en silueta. Nada de supervivientes, especiales, poco comunes, logos, tipografías, capturas ni texturas del juego.
- La pintada usa Press Start 2P (SIL OFL 1.1): ver `THIRD-PARTY-NOTICES.md` y `CREDITOS.md`.

## Cómo se muestra en la app
`banner-eitox.png` lleva 192 ppp, así que WPF lo mide como 1856 × 232 DIP: la altura exacta del bloque de Inicio.
`HomePage.xaml` lo pinta a su tamaño natural, alineado a la derecha y con vecino más cercano. Cada píxel del arte ocupa
2 px a 100 %, 3 px a 150 % y 4 px a 200 %. A 125 % no hay escala entera posible: los bloques alternan 2 y 3 px
(sin suavizado). Si la ventana es más ancha que 1856 DIP, la izquierda queda en el color de fondo de la marca, bajo el
degradado de la app.

## Regenerar
```powershell
$env:L4D_KIT = "<biblioteca>\06_Sprites8bits\_herramientas\kit_3D"
python scripts/arte/banner_eitox.py --out docs/planes/banner-propuestas   # las tres propuestas
python scripts/arte/banner_eitox.py --final                        # el recurso de la app (propuesta C)
```
Desde el 2026-12-28 la puerta es la del juego, redibujada: `banner-eitox.png` ya la lleva y las imágenes de esta carpeta
conservan la de entonces. El resultado es idéntico en cada ejecución (semillas fijas). Requiere Pillow y NumPy.
