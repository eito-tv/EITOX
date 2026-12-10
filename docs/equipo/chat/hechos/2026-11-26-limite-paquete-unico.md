# Un solo límite de tamaño para el paquete Versus (N-1, #11)

## Objetivo
Que la interfaz, el acceso directo y el CLI apliquen exactamente el mismo límite de tamaño del paquete Versus, definido en un solo sitio. Hoy la interfaz usa 2,5 GB y el acceso directo y el CLI usan 4 GB (hallazgo N-1).

## Contexto
- ESTADO.md, hallazgo N-1 (`App.xaml.cs`, CLI, `InstallEngine.Mount`) e issue #11.
- CHANGELOG 0.6.0: «a partir de 2 GB te avisa de que puede haber fallos de sonido; solo se bloquea por encima de 4 GB, el máximo que admite el juego».
- No hay evidencia de que un paquete de entre 2 y 4 GB falle en el juego. Bloquear antes sin evidencia castiga paquetes que sí funcionan.
- Depende de: #53 fusionado.

## Decisiones
Decidió Eito, 2026-11-26:
- Aviso a partir de 2 GB (posibles fallos de sonido), sin bloquear. Bloqueo por encima de 4 GB (límite del formato).
- Los dos umbrales se definen una sola vez en la capa de servicios (`ModLoader.Services` o el motor que ya los use) y la interfaz, el acceso directo (`--activate-package`) y el CLI los toman de ahí. Se elimina el 2,5 GB de la interfaz.
- Se añade a #35 una prueba en el juego con un paquete de unos 3 GB (cargar un mapa en Versus y jugar unos minutos). Si falla, el bloqueo se baja al umbral donde falle, en otro PR.
- Si al revisar el código ves un motivo técnico para otro valor, detente y explícalo antes de cambiar nada.

## Área que toca
`src/ModLoader.Services` (o donde viva el umbral), `src/ModLoader.Install/InstallEngine.cs` (`Mount`), `src/ModLoader.App/App.xaml.cs` (acceso directo), `src/ModLoader.Cli/Program.cs`, el ViewModel que muestra el aviso, sus pruebas, `ESTADO.md` y el issue #35.

## Riesgo
Alto: toca `InstallEngine`. El PR espera siempre la revisión de Juan.

## Terminado cuando
- Hay una sola definición de los umbrales y las tres entradas la usan (muéstrame dónde).
- Pruebas que cubran los tres caminos: menos de 2 GB sin aviso, entre 2 y 4 GB con aviso y sin bloqueo, más de 4 GB bloqueado.
- N-1 pasa a corregido en ESTADO.md y en `docs/auditorias/hallazgos-corregidos.md`; #35 tiene la prueba de unos 3 GB.
- `dotnet test` en verde, PR con «Closes #11» y revisión pedida a Juan, y este archivo movido a `hechos/`.

Resultado: #70 (rama `fix/limite-paquete-unico`); prueba de unos 3 GB añadida a #35. Umbrales en `VersusPlan` (`src/ModLoader.Install/VersusPlanner.cs`); los usan `PackageGuide` (interfaz), `App.xaml.cs` (acceso directo) y `src/ModLoader.Cli/Program.cs`.
