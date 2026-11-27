# Registrar el plan del rediseño «El Refugio» (0.7), sin implementarlo

## Objetivo
Dejar en el repositorio las decisiones de diseño de la versión 0.7, para que cualquier agente o chat nuevo las encuentre. Este encargo NO cambia código ni la interfaz: solo documenta. La construcción empieza después de publicar la beta 0.6.0, con un encargo por pantalla.

## Contexto
- Bocetos y guía de estilo en el lienzo de claude.ai (privado de Eito): https://claude.ai/artifact/1aF89wx9vMRt9qxW2YKsVm . Mesas: «4 · Guía de estilo», «1b · Inicio con la guía», «0 · Arranque», «2 · Crear paquete» y «3 · Cerrar con operación en curso».
- Biblioteca de sprites de Eito (fuera del repo): `06_Sprites8bits`, gestionada con su skill l4d-pixel-art-animation.
- Revisión de todas las páginas (capturas del 2026-11-26): para un jugador casual la app habla como herramienta de desarrollador.

## Decisiones
Decidió Eito, 2026-11-26. Regístralas en DUDAS.md («Cerradas», siguientes DU libres) y escribe `docs/planes/rediseno-refugio-0.7.md` con este contenido ordenado:

1. **Cuándo:** se diseña ya y se construye después de publicar la beta 0.6.0, para no invalidar las pruebas de #35.
2. **Estilo:** pixel art en casi todo, inspirado en L4D2: íconos, marcos, botones, títulos, números e ilustraciones. Los textos largos (listas, autoexec, descripciones) en Rubik para que se lean. Fuentes: Silkscreen (pixel, OFL) para títulos, botones y números; Rubik para texto; Permanent Marker para pintadas, como máximo una por pantalla.
3. **Colores con significado**, como la barra de vida: verde #3ddc84 (bien), ámbar #ffb020 (aviso), rojo #ff4d5e (peligro), cian #00e5ff (selección). Fondo #05070d, panel #0c111b, metal #1d2638, texto #f4f7fd y #a3b0c2. El arcoíris de la marca solo en el logo y en «Jugar».
4. **Paneles y botones:** esquinas rectas, borde de 2 px, sombra dura de 4 px sin difuminar; botones que se hunden 2 px al pulsar. Sin bordes redondeados, vidrio ni degradados en los paneles.
5. **Íconos: objetos del refugio**, nunca personajes. Inicio = puerta del refugio, Mis mods = pila de munición, Paquetes = caja de munición, Sprays = lata, Personalizar = mira láser, Reparar = botiquín, Historial = desfibrilador, FPS = adrenalina, Visión de infectado = frasco de bilis, Papelera = molotov, Listo = pastillas, acción irreversible = bomba casera. Los objetos de la biblioteca tienen de 1 000 a 3 000 colores y tamaños distintos: los definitivos se redibujan en cuadrícula de 16 y 32 px con la skill.
6. **Propiedad intelectual:** sin supervivientes, infectados especiales ni uncommons (payaso, antidisturbios, CEDA, mudman, trabajador, fallen). Solo objetos, escenarios y siluetas de comunes genéricos.
7. **Menú de 6 en lugar de 10:** Inicio, Mis mods (hoy ModLoader), Paquetes, Sprays, Personalizar (hoy Herramientas) y Reparar (Diagnóstico + Juego + Actividad, en pestañas Revisión, Copias y papelera, Historial). Eito y Comentarios van al pie del menú.
8. **Para casuales:** lo simple primero y lo técnico en «Ver detalles» (sin modo avanzado aparte). Diagnóstico agrupado («7 grupos de mods chocan» + Resolver). Lo peligroso separado, en rojo y con confirmación. Una guía de 3 pasos la primera vez. Una sola idea de paquete: el instalado siempre está guardado.
9. **Animaciones:** arranque «La puerta del refugio» (cada paso real de carga suma una marca de conteo; sin esperas inventadas; si la carga dura menos de 1 s, no se muestra) y paquete «Abasteciendo el refugio» (cajas al estante, marca verde al verificarse el SHA-256). 12 fps, tiras PNG, imagen fija si «Efectos de animación» está apagado en Windows.
10. **Reglas técnicas:** vecino más cercano y escala entera según el DPI (100, 125 y 150 %). Contraste de texto 4,5:1 y botones de al menos 44 px. Orden de construcción: primero la «piel» en `Theme.xaml` (colores, fuentes, paneles, botones) y después un PR por pantalla. Durante el rediseño, `Views/` y `Themes/` cambian mucho: avisar a Juan para no abrir PR grandes de interfaz en paralelo.

## Área que toca
Solo documentos: `docs/planes/rediseno-refugio-0.7.md` (nuevo), `DUDAS.md` y la «Última sesión» de `ESTADO.md`. Nada de código.

## Riesgo
Bajo: solo documentación.

## Terminado cuando
- Existe `docs/planes/rediseno-refugio-0.7.md` con los 10 puntos y el enlace al lienzo.
- DUDAS.md tiene las decisiones del rediseño y ESTADO.md menciona el plan en «Pendientes fuera de la v0.6.0».
- PR abierto y este archivo movido a `hechos/`.

Resultado: rama `docs/plan-refugio-0.7` (PR pendiente de abrir).
