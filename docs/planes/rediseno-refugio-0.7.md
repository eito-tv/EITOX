# Rediseño «El Refugio» — EITOX 0.7 (plan, sin implementar)

*Decidido por Eito el 2026-11-26. Decisiones en [DUDAS.md](../../DUDAS.md), DU5 a DU10.*

> **Revisión aceptada (Eito, 2026-12-10):** «El Refugio — Minimalismo temático» sustituye lo que cambia en §2, §4 y el tamaño de botones de §10 (DU17 y DU18 en [DUDAS.md](../../DUDAS.md)); la prueba de concepto va después de la beta (DU19). Comparación y prototipos en la [auditoría de interfaz](../auditorias/auditoria-ui-2026-12-06.md). Se suma una sección «Configuración» con accesibilidad al pie del menú, arriba de «Eito» (DU23). Lo que este plan dice y esas decisiones no cambian sigue vigente.

Este documento fija las decisiones de diseño de la versión 0.7 para que cualquier agente o chat nuevo las encuentre. **No cambia código ni la interfaz.** La construcción empieza después de publicar la beta 0.6.0, con un encargo por pantalla.

- Bocetos y guía de estilo: lienzo de claude.ai, privado de Eito: https://claude.ai/artifact/1aF89wx9vMRt9qxW2YKsVm. Mesas: «4 · Guía de estilo», «1b · Inicio con la guía», «0 · Arranque», «2 · Crear paquete» y «3 · Cerrar con operación en curso».
- Biblioteca de sprites: `06_Sprites8bits`, fuera del repositorio. La gestiona Eito con su skill l4d-pixel-art-animation.
- Motivo: en la revisión de todas las páginas (capturas del 2026-11-26), para un jugador casual la app habla como una herramienta de desarrollador.

## 1. Cuándo
Se diseña ya y se construye **después de publicar la beta 0.6.0**, para no invalidar las pruebas a mano de #35. Mientras tanto, en la 0.6.0 solo entran arreglos pequeños de interfaz (encargo «Arreglos rápidos de interfaz para la v0.6.0»).

## 2. Estilo
- Pixel art en casi todo, inspirado en L4D2: íconos, marcos, botones, títulos, números e ilustraciones.
- Los textos largos (listas, autoexec, descripciones) van en una fuente legible, no en pixel.

| Uso | Fuente | Licencia |
|---|---|---|
| Títulos, botones y números | Silkscreen (Jason Kottke) | SIL OFL 1.1 |
| Texto | Rubik | SIL OFL 1.1 |
| Pintadas (como máximo una por pantalla) | Permanent Marker (Font Diner) | Apache 2.0 |

Licencias comprobadas el 2026-11-26 en el repositorio de Google Fonts (`ofl/silkscreen`, `ofl/rubik`, `apache/permanentmarker`). Las tres permiten uso comercial e incrustarlas en la app. Al añadirlas: el texto de cada licencia junto a la fuente y su entrada en `THIRD-PARTY-NOTICES.md` y `CREDITOS.md`.

## 3. Colores con significado
Como la barra de vida del juego: cada color dice algo.

| Papel | Color |
|---|---|
| Bien | verde `#3ddc84` |
| Aviso | ámbar `#ffb020` |
| Peligro | rojo `#ff4d5e` |
| Selección | cian `#00e5ff` |
| Fondo | `#05070d` |
| Panel | `#0c111b` |
| Metal | `#1d2638` |
| Texto | `#f4f7fd` |
| Texto secundario | `#a3b0c2` |

El arcoíris de la marca solo aparece en el logo y en «Jugar».

## 4. Paneles y botones
- Esquinas rectas, borde de 2 px y sombra dura de 4 px sin difuminar.
- Los botones se hunden 2 px al pulsarlos.
- Sin bordes redondeados, sin efecto vidrio y sin degradados en los paneles.

## 5. Íconos: objetos del refugio
Nunca personajes; siempre objetos.

| Lugar o acción | Objeto |
|---|---|
| Inicio | puerta del refugio |
| Mis mods | pila de munición |
| Paquetes | caja de munición |
| Sprays | lata |
| Personalizar | mira láser |
| Reparar | botiquín |
| Historial | desfibrilador |
| FPS | adrenalina |
| Visión de infectado | frasco de bilis |
| Papelera | molotov |
| Listo | pastillas |
| Acción irreversible | bomba casera |

Los objetos de la biblioteca de sprites tienen de 1 000 a 3 000 colores y tamaños distintos. Los definitivos se redibujan en cuadrícula de 16 y 32 px con la skill.

## 6. Propiedad intelectual
Sin supervivientes, sin infectados especiales y sin uncommons (payaso, antidisturbios, CEDA, mudman, trabajador, fallen). Solo objetos, escenarios y siluetas de infectados comunes genéricos. Tampoco logos ni tipografías de Valve (misma regla que el banner de #52).

## 7. Menú de 7 en lugar de 11

| Nuevo | Hoy |
|---|---|
| Inicio | Inicio |
| Mis mods | ModLoader |
| Paquetes | Paquetes |
| Sprays | Sprays |
| Fondos | Fondos (nuevo en la 0.6.0: imagen o video de fondo del menú del juego) |
| Personalizar | Herramientas |
| Reparar | Diagnóstico + Juego + Actividad, en pestañas: Revisión, Copias y papelera, Historial |

«Eito» y «Comentarios» pasan al pie del menú.

> **Nota (2026-11-26):** Eito añadió «Fondos» junto a Sprays (encargo `2026-11-26-fondos-menu.md`), así que el menú queda en 7. Su ícono de objeto del refugio está por elegir.

## 8. Para jugadores casuales
- Lo simple primero y lo técnico dentro de «Ver detalles». No hay un modo avanzado aparte.
- Diagnóstico agrupado: por ejemplo, «7 grupos de mods chocan» con un botón «Resolver».
- Lo peligroso va separado, en rojo y con confirmación.
- Una guía de 3 pasos la primera vez que se abre la app.
- Una sola idea de paquete: **el paquete instalado siempre está guardado** (relacionado con el punto 4 del encargo «Fallos visibles en la interfaz antes de la beta 0.6.0» y con #21).

## 9. Animaciones
- **Arranque «La puerta del refugio»:** cada paso real de carga suma una marca de conteo. Sin esperas inventadas; si la carga dura menos de 1 s, no se muestra.
- **Paquete «Abasteciendo el refugio»:** las cajas van al estante y aparece una marca verde cuando se verifica el SHA-256.
- 12 fps, en tiras PNG. Si «Efectos de animación» está apagado en Windows, se muestra una imagen fija.

## 10. Reglas técnicas
- Escalado por vecino más cercano y a escala entera según el DPI (100, 125 y 150 %).
- Contraste de texto de al menos 4,5:1 y botones de al menos 44 px.
- Orden de construcción: primero la «piel» en `Themes/Theme.xaml` (colores, fuentes, paneles y botones) y después un PR por pantalla.
- Durante el rediseño, `Views/` y `Themes/` cambian mucho: avisar a Juan para no abrir PR grandes de interfaz en paralelo.

### Contraste de la paleta (calculado el 2026-11-26, fórmula WCAG 2)

| Texto | sobre fondo | sobre panel | sobre metal |
|---|---|---|---|
| Texto `#f4f7fd` | 18,8 | 17,6 | 14,1 |
| Texto secundario `#a3b0c2` | 9,2 | 8,6 | 6,9 |
| Verde | 11,3 | 10,6 | 8,5 |
| Ámbar | 11,0 | 10,3 | 8,3 |
| Rojo | 6,2 | 5,8 | 4,7 |
| Cian | 13,1 | 12,3 | 9,8 |

Todas las combinaciones de texto sobre los fondos oscuros pasan 4,5:1; la más justa es rojo sobre metal (4,7). **En los botones de color el texto va oscuro** (`#05070d`: de 6,2 sobre rojo a 13,1 sobre cian): el texto claro no llega a 4,5:1 sobre ninguno de los cuatro colores (unos 3:1 sobre rojo y menos sobre los demás).

## Pendiente de decidir
- **Fuente de la pintada del banner:** el banner de #52 usa Press Start 2P (OFL) en la pintada «EITOX», y este plan pone Permanent Marker para las pintadas y Silkscreen para los títulos. Decidir en la 0.7 si el banner se rehace con las fuentes del plan o se mantiene como excepción.
