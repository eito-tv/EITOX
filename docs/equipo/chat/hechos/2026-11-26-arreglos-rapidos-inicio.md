# Arreglos rápidos de interfaz para la v0.6.0

## Objetivo
Quitar lo que hoy confunde en la interfaz antes de publicar la beta, sin rediseñar nada. El rediseño completo («El Refugio») va en la 0.7 con maquetas aprobadas; aquí solo van arreglos pequeños y de bajo riesgo.

## Contexto
- Captura de Inicio revisada en el chat el 2026-11-23.
- ESTADO.md: E10 («Próximamente» de Inicio) y E4 (escalado al 150 %), de la auditoría del 2026-11-13 §6.3.
- Depende de: #52 (banner) y #53 fusionados.

## Decisiones
Decidió Eito, 2026-11-26:
1. **Un solo nombre por cosa, en español:** «Sprays» en el menú y en la tarjeta (hoy la tarjeta dice «Sprites»); «Mira» en lugar de «Crosshair»; «Comentarios» en lugar de «Feedback». El usuario no debe ver «ModLoader» como nombre de sección: propón el nombre («Mods» o «Biblioteca») con una captura antes de cambiarlo.
2. **Sin tarjetas de «Próximamente»** en Inicio (HUD y Optimización). Cierra E10.
3. **Banner nítido:** el pixel art se escala con vecino más cercano (`RenderOptions.BitmapScalingMode="NearestNeighbor"`) y a escala entera, también al 125 % y al 150 %.
4. **«EITOX» aparece dos veces** en el banner (la pintada y el título grande). Quita uno. Propuesta: dejar la pintada y quitar el título. Muéstrame las dos capturas antes de decidir.
5. **Texto cortado** en el pie del menú lateral («EITOX 0.6.0-beta.1 · Develo…»): que se lea completo o se acorte con sentido.
6. Inicio no debe repetir la sección «Herramientas» dentro de una tarjeta llamada «Herramientas». Propón un nombre para la sección.

## Área que toca
`src/ModLoader.App/Views/HomePage.xaml`, `MainWindow.xaml`, `Themes/Theme.xaml` (solo si hace falta), `ViewModels/HomeViewModel.cs` y `Shell.cs` para textos. No toca servicios ni nada que escriba en el juego.

## Riesgo
Bajo: textos y estilos de interfaz.

## Terminado cuando
- Capturas de Inicio al 100 %, 125 % y 150 % con `EITOX.exe --screenshots` en el sandbox, antes y después.
- Ningún texto de la interfaz dice «Sprites», «Crosshair», «Feedback» ni «Próximamente» (búsqueda en `src/ModLoader.App`).
- E10 pasa a corregido en ESTADO.md.
- `dotnet test` en verde, PR abierto, y este archivo movido a `hechos/`.

Resultado: #92 (rama `fix/arreglos-inicio`, sobre #90). El banner nítido ya estaba en `main` a 100, 150 y 200 %; a 125 % no hay escala entera.
