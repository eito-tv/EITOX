# Decisiones abiertas del equipo

Numeradas `DU1`, `DU2`… (los `D1…` de `docs/hallazgos.md` son otra cosa: desconocidos técnicos del juego). Cada una con responsable. Al cerrarla se anota quién decidió y la fecha, y se deja aquí.

## Abiertas
- **DU1 — Integrantes y roles.** Solo consta Juan como coordinador. Falta la lista para crear un `docs-proyecto/PARA_<PERSONA>_FLUJO.md` por persona (copiando el de Juan). Responsable: Juan.
- **DU2 — Canal del equipo** (Discord, WhatsApp…). Se cita en `FLUJO_TRABAJO.md` y `MENSAJE_EQUIPO.md`. Responsable: Juan.
- **DU3 — Lista de «nunca».** La de `FLUJO_TRABAJO.md` es provisional, deducida de los principios del README. Responsable: Juan.

## Cerradas
- **DU4 — Activar los hooks de Claude Code.** Sí: `.claude/settings.json` en el repo. Decidió Juan, 2026-11-03.
- **DU5 — Cuándo se construye el rediseño «El Refugio» (0.7).** Se diseña ya y se construye después de publicar la beta 0.6.0, para no invalidar las pruebas a mano de #35; un encargo por pantalla. Plan: [docs/planes/rediseno-refugio-0.7.md](docs/planes/rediseno-refugio-0.7.md) §1. Decidió Eito, 2026-11-26.
- **DU6 — Estilo visual de la 0.7.** Pixel art inspirado en L4D2; Silkscreen para títulos, botones y números, Rubik para texto y Permanent Marker para una pintada por pantalla como máximo; colores con significado (verde, ámbar, rojo, cian) y el arcoíris de la marca solo en el logo y en «Jugar»; paneles y botones rectos con borde de 2 px y sombra dura de 4 px. Plan §2 a §4. Decidió Eito, 2026-11-26.
- **DU7 — Íconos y propiedad intelectual en la 0.7.** Íconos de objetos del refugio, nunca personajes; sin supervivientes, infectados especiales ni uncommons, solo objetos, escenarios y siluetas de comunes genéricos. Los definitivos se redibujan en cuadrícula de 16 y 32 px. Plan §5 y §6. Decidió Eito, 2026-11-26.
- **DU8 — Menú de 6 secciones.** Inicio, Mis mods (hoy ModLoader), Paquetes, Sprays, Personalizar (hoy Herramientas) y Reparar (Diagnóstico + Juego + Actividad, en pestañas). «Eito» y «Comentarios» al pie del menú. Plan §7. Decidió Eito, 2026-11-26. Actualizada el 2026-11-26: «Fondos» se suma junto a Sprays (7 secciones); decidió Eito.
- **DU9 — Interfaz para jugadores casuales.** Lo simple primero y lo técnico en «Ver detalles», sin modo avanzado aparte; Diagnóstico agrupado; lo peligroso en rojo y con confirmación; guía de 3 pasos la primera vez; el paquete instalado siempre está guardado. Plan §8. Decidió Eito, 2026-11-26.
- **DU10 — Animaciones y reglas técnicas de la 0.7.** Arranque «La puerta del refugio» y paquete «Abasteciendo el refugio», a 12 fps y con imagen fija si Windows tiene las animaciones apagadas; vecino más cercano a escala entera por DPI, contraste de 4,5:1 y botones de 44 px; primero la piel en `Theme.xaml` y después un PR por pantalla, avisando a Juan. Plan §9 y §10. Decidió Eito, 2026-11-26.
