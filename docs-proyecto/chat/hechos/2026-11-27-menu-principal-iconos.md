# «Menú principal» › Íconos: cambiar los íconos de los modos por imágenes propias

## Objetivo
En la pestaña «Íconos» de «Menú principal», el jugador cambia los íconos de los modos del menú de L4D2 (Campaña, Versus, Supervivencia, Búsqueda, Mutaciones, Realismo…) por imágenes suyas. Ve cada ícono original junto a su reemplazo y puede revertir uno o todos.

## Contexto
- Petición de la comunidad de Eito (2026-11-27). Son los cuadros que se ven en el menú de selección de partida: el grande de la izquierda y la fila de miniaturas.
- Los íconos son texturas en `pak01_dir.vpk` › `materials/vgui/`, con nombres como `menu_mode_versussurvival.vtf`. Saca la lista completa del propio VPK con `VpkArchive`.
- La comunidad los cambia con un addon VPK que trae esas rutas (por ejemplo «Halo Menu Overhaul»). A diferencia del fondo, los íconos sí cargan desde un addon.
- EITOX ya lee y escribe VTF (`ModLoader.Sprays/VtfFile.cs`, `Dxt.cs`) y VPK (`ModLoader.Vpk/VpkWriter.cs`), y tiene el editor de recorte de Sprays.
- Riesgo de choque: el paquete Versus desactiva en `addonlist.txt` los mods que incluye (DU14). Un addon propio de íconos no debe verse afectado al activar o cambiar de paquete.
- Depende de: `2026-11-27-menu-principal-editor.md` (la pestaña «Íconos» ya existe).

## Decisiones
Decidió Eito, 2026-11-27:
1. **Lista de íconos:** todos los de modos del menú, con su nombre en español y la vista previa del original leída del juego (no copiada al repositorio).
2. **Por cada ícono:** original | reemplazo, botón «Cambiar…» (arrastrar o elegir imagen, con recorte al tamaño y proporción del original), «Revertir» por ícono y «Revertir todos».
3. **Formato:** la textura nueva respeta el tamaño, la proporción y el formato del VTF original, para que el juego no la deforme ni falle.
4. **Cómo se instala:** prueba dos vías y quédate con la que funcione y no choque con los paquetes:
   - un addon VPK propio de EITOX (por ejemplo `eitox_menu_iconos.vpk`) activo en `addonlist.txt`;
   - archivos sueltos en `left4dead2\materials\vgui\`.
   Explica la elección en el PR. Si es el addon, que activar o cambiar de paquete no lo desactive (con prueba).
5. **Revertir** deja el juego como estaba: quita el addon o los archivos sueltos de EITOX, sin tocar `pak01_dir.vpk`.
6. El texto de los modos («JUGAR CAMPAÑA»…) no se cambia en este encargo.

## Cómo trabajar
- Una rama y un PR, sin detenerte salvo bloqueo real.
- EITOX actualizado en el Escritorio al terminar.
- Juan aprueba de antemano (dicho por Eito): se fusiona con los checks en verde.

## Área que toca
Servicio de menú (junto al de fondos), lectura del VPK del juego, escritura de VTF y VPK, `addonlist.txt` solo para la entrada propia, la pestaña «Íconos» en `src/ModLoader.App` y sus pruebas.

## Riesgo
Alto: escribe en el juego y toca `addonlist.txt`. Se reduce tocando solo la entrada o los archivos propios de EITOX.

## Terminado cuando
- Eito cambia al menos dos íconos y los ve en el juego; «Revertir todos» los deja como los originales (captura antes y después).
- Activar o cambiar de paquete Versus no quita los íconos propios (prueba automática y comprobación de Eito).
- Las texturas nuevas tienen el mismo tamaño y formato que las originales (prueba).
- `dotnet test` en verde, PR abierto, ESTADO y CHANGELOG al día, y este archivo movido a `hechos/`.

Resultado: rama `feat/menu-principal-iconos` (PR pendiente de abrir). Falta que Eito lo vea en el juego.
