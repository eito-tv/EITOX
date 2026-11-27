# Decisiones del issue #15: registrarlas y aplicarlas en la interfaz

## Objetivo
Cerrar las 5 decisiones pendientes de Eito del issue #15 (banner, redes y donación, modo Addons, Mira y Cámara, límite del paquete): anotarlas en DUDAS.md y aplicar en la app las que son de interfaz. El límite del paquete se implementa aparte (encargo `2026-11-26-limite-paquete-unico.md`).

## Contexto
- ESTADO.md, sección «Issue #15» y «Decisiones de Eito».
- Hallazgo H22 (docs/hallazgos.md): `cl_crosshair_*`, `fov_desired` y `cl_viewmodelfovsurvivor` existen en los binarios y no son CHEAT. Falta solo confirmarlo en partida en servidor oficial (D5).
- ADR 0001 (decisión B) dice que el modo oficial de addons es el predeterminado. Desde la v0.6.0 el modo principal es el paquete Versus estricto.
- Depende de: #53 fusionado. El banner depende de #52.

## Decisiones
Todas las decidió Eito. Fechas: banner 2026-11-23; el resto 2026-11-26. Regístralas en DUDAS.md con los siguientes números libres (hoy DU5 en adelante), formato «DUn — título. Decisión. Decidió Eito, fecha.», en «Cerradas».

1. **Banner:** banner propio en pixel art (#52, propuesta C «Muro EITOX»), sin personajes, logos ni tipografías de Valve. El JPG antiguo se elimina del historial en #13.
2. **Redes sociales** (`Branding.cs`):
   - YouTube: https://www.youtube.com/@eito_ttv
   - Twitch: https://www.twitch.tv/eito_ttv
   - TikTok: https://www.tiktok.com/@eito_mvp
   - X: https://x.com/Lixy_TTV
   - Discord: https://discord.gg/ReUtMYvgrx (invitación permanente, comprobada)
3. **Donaciones:** en pausa hasta que Eito pueda recibir pagos. La URL se queda vacía y el botón no se muestra, sin dejar un hueco en la interfaz.
4. **Modo Addons** (Paquetes › «Cambiar modo de carga…», #16 fila 13): se oculta en la v0.6.0 sin borrar el código. El paquete Versus (`<L4D2>\mods\pak01_dir.vpk` + `Game mods`) carga en todos los modos y EITOX desactiva en `addonlist.txt` los mods incluidos en el paquete. Los mods de «solo campaña» y los locales siguen usando addons por dentro: eso no cambia. Añade una nota fechada al ADR 0001 (decisión B) que diga que el modo principal pasó a ser el paquete Versus y enlace esta DU. El código del modo se revisa en la 0.7.
5. **Mira y Cámara** (Herramientas, #16 filas 15 y 16): se muestran en la v0.6.0. Añade a #35 una comprobación en partida en servidor oficial (D5): ejecutar el autoexec y revisar en consola que no aparezca «Unknown command» ni un rechazo por ser CHEAT.
6. **Abierta, responsable Juan:** revisión en dos niveles. Riesgo bajo (documentos, textos, estilos): el autor fusiona con los checks en verde. Riesgo alto (Install, Config, Sprays, TransactionJournal): siempre con revisión del otro. Anótala en «Abiertas» hasta que Juan responda.

## Área que toca
`DUDAS.md`, `docs/adr/0001-stack-y-decisiones-base.md`, `src/ModLoader.App/Infrastructure/Branding.cs`, la vista y el ViewModel de Paquetes (opción «Cambiar modo de carga»), la parte de Herramientas que oculte Mira y Cámara (si hoy están ocultas), `ESTADO.md` y el issue #35 (añadir comprobaciones).

## Riesgo
Bajo: interfaz y documentos. No toca nada que escriba en el juego.

## Terminado cuando
- DUDAS.md tiene las 5 decisiones cerradas y la abierta de Juan.
- La app muestra los 5 botones de redes con sus enlaces y no muestra el de donar (captura de Inicio o de la página donde estén).
- «Cambiar modo de carga…» ya no aparece en Paquetes (captura) y el ADR 0001 tiene su nota.
- Mira y Cámara se ven en Herramientas (captura).
- #35 tiene las comprobaciones nuevas: Mira y Cámara en servidor oficial.
- `dotnet test` en verde, PR abierto que cierre lo que corresponda del #15, y este archivo movido a `hechos/`.

Resultado: rama `feat/decisiones-issue-15` (PR pendiente de abrir).
