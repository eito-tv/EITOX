# Bitácora de cambios

Las entradas nuevas van **ARRIBA**, justo debajo de esta cabecera. Cada entrada lleva la fecha, un título y la línea `Agente · Rama · Commits`, y dice qué se hizo, qué se probó y qué quedó pendiente. Lo que ya cuenta el historial de git no se repite.

Formato:
```
## AAAA-MM-DD — Título
Agente · Rama · Commits
- Qué se hizo
- Validación: …
- Pendiente: …
```

Aquí quedan las dos últimas semanas. Las entradas anteriores están, sin cambios y por mes, en [docs/cambios/](cambios/): [2026-11](cambios/2026-11.md).

---

## 2026-12-27 — Inicio y nombres en español (DU26, cierra E10)
Claude Code (Opus 5.6) para Eito · fix/arreglos-inicio (sale de feat/piel-refugio) · 3 commits
- Encargo `2026-11-26-arreglos-rapidos-inicio.md`. Un solo nombre por cosa: «Mis mods» (antes ModLoader, como dice DU8), «Sprays», «Mira» y «Comentarios», también en el instalador y en los textos de la beta. En el editor de sprays, «Guardar spray» y «Actualizar spray».
- Inicio sin «Próximamente»: fuera HUD, Optimización, los tres perfiles sin hacer (#19) y «Limpiar caché». En su sitio, «Menú principal» y «Configuración», que ya existen y no se veían desde Inicio. La sección se llama «¿Qué quieres hacer?» y «Perfiles rápidos» pasa a «Tus paquetes».
- Portada: queda la pintada «EITOX» y se quita el título repetido. El pie de la barra lateral se lee entero.
- LERP: «Paquetes de margen (cl_interp_ratio)» salía cortado; ahora pasa de línea, igual que los nombres de las opciones.
- Va sobre `feat/piel-refugio` (#90) porque los dos tocan las mismas líneas de cuatro archivos: así Juan no tiene que resolver choques.
- Validación: `dotnet test` 605/605; 28 capturas a 1920x1032, 1536x826 y 1280x672 (una pantalla 1080p a 100, 125 y 150 %) antes y después, y Herramientas a 1280x672. Son tamaños de ventana equivalentes, no monitores con ese escalado. [Antes y después](auditorias/inicio-2026-12-27/antes-despues.png).
- Pendiente: visto bueno de Juan a la portada sin el título en Silkscreen.

---

## 2026-12-22 — Piel «El Refugio» en toda la app, lista para revisar (DU17, DU18)
Claude Code (Opus 5.6) para Juan · feat/piel-refugio · PR en borrador, sin fusionar hasta que Eito apruebe
- La piel de la prueba de concepto llega a todas las páginas, ventanas y diálogos: colores, esquinas y tamaños de letra salen de `Theme.xaml`. Fuera el violeta y los brillos; el arcoíris queda solo en el logo y en «Jugar» (antes lo llevaban otros botones y «Jugar» no); Silkscreen, solo en títulos de página y logo.
- Se dejan a mano los colores que son contenido: vista previa del menú y de los glows, selectores de color, cuadrícula de transparencia y redes.
- Licencias SIL OFL 1.1 de Rubik y Silkscreen en `licenses/`, `THIRD-PARTY-NOTICES.md`, `CREDITOS.md` y créditos de la app.
- Fuera el código de medición (`PerfMode`, `--perf`, `--a11y`, `medir-biblioteca.ps1`): sigue en `poc/*`.
- Textos ilegibles o cortados corregidos: «Desactivar» y «Activo» en un paquete activo, «Combinar con mi autoexec», «Elegir este», «Mis Sprays», los rótulos de Glows y «Listo para Left 4 Dead 2».
- Validación: `dotnet test` 605/605; todas las páginas a 1536×816 y 1024×600; ventanas de conflictos, resumen, paquete guardado, importar autoexec, spray con imagen y diálogo de peligro, abiertas en un sandbox sin avisos ni errores. 55 combinaciones de color cumplen (texto ≥4,5:1, controles ≥3:1). Con «Menos animaciones», 0 % de píxeles cambian tras pasar de página.
- Antes y después: [auditorias/piel-2026-12-22/antes-despues.png](auditorias/piel-2026-12-22/antes-despues.png).
- Pendiente: visto bueno de Eito; alto contraste de Windows (DU21), sin soporte ni probado: los estilos usan `StaticResource` y no cambian con el tema de Windows, así que no sale barato. A 1024 px de ancho el panel del autoexec sigue cortado, igual que en `main`. Quedan plurales «(s)» fuera de la Biblioteca y el velo detrás de los diálogos.

---

## 2026-12-22 — Kit de la sesión con jugadores al día (DU19)
Claude Code (Opus 5.6) para Juan · docs/kit-sesion · 2 commits (y `f095e1e` y `feb0f6b` en poc/refugio-minimalista)
- La piel trae 0.6.0-beta.3 (#87, #88). Kit de `..\_poc-sesion-jugadores\` con las dos versiones en edición Beta.
- Corregidos tres fallos del kit del día 16: ediciones distintas en cada versión, tareas 1 y 2 imposibles con los addons de prueba y diálogo de bienvenida en cada arranque. Detalle en [auditorias/poc-biblioteca-2026-12-12.md](auditorias/poc-biblioteca-2026-12-12.md).
- Piel: el marco de la tarjeta ya no corta el botón de abajo a 125 y 175 % (`Theme.xaml`, estilo `ModRow`).
- Validación: 605/605 en la piel, también tras ese arreglo. Con los lanzadores y por UI Automation, en las dos versiones: buscar, marcar, ver advertencias, filtrar los marcados, quitar uno, cancelar una desinstalación y crear el paquete, sin avisos ni errores en el registro.
- Pendiente: reclutar de 3 a 5 jugadores.

---

## 2026-12-21 — Publicación de 0.6.0-beta.3 para testers
Claude Code (Opus 5.6) para Juan · chore/publicar-beta3 · 1 commit
- Eito aprobó la versión, incluidas la primera Configuración (DU23) y los créditos con Juan como codesarrollador (DU24, cerrada). Lo comunicó Juan.
- CHANGELOG con fecha y versión publicada anotada en `ESTADO.md`.
- `CREDITOS.md` decía todavía beta.2 y `docs/beta/LEEME-BETA.md`, beta.1; los dos van dentro del instalador: corregidos. Por eso el instalador publicado se genera de nuevo y no es el que revisó Eito; el código de la app es el mismo.
- Instalador de la edición Beta con `build.ps1` (pruebas incluidas) desde `main` tras esta fusión; copia y SHA-256 en `..\_archive-ModLoader\2026-12-21_release-v0.6.0-beta.3\`; etiqueta `v0.6.0-beta.3` sobre ese commit.
- Pendiente: entregarlo a los testers y probar «Jugar» con Minimizar y Cerrar en Steam real.

---

## 2026-12-17 — Versión 0.6.0-beta.3 e instaladores para Eito
Claude Code (Opus 5.5) para Juan · chore/version-beta3 · 1 commit
- Fusionados #83, #84, #85 y #86 (con `gh pr checks` en verde antes de cada uno); ramas guardadas como `archivo/<rama>` y borradas.
- Versión a `0.6.0-beta.3` (`FileVersion` 0.6.0.3) en `Directory.Build.props`, `installer/EITOX.iss`, `LICENSE.txt` y `CHANGELOG.md`, para que el instalador con Configuración, redes y barra nueva no se confunda con el beta.2 de los testers. Lo decidió Juan.
- Instaladores de las dos ediciones con `build.ps1` para que Eito los revise: `EITOX-Setup-0.6.0-beta.3.exe` (Beta) y `EITOX-Setup-0.6.0-beta.3-Developer.exe` (Full), en `..\_archive-ModLoader\2026-12-17_v0.6.0-beta.3-para-eito\` con `SHA256.txt`. Comparten `AppId`: instalar uno reemplaza al otro.
- Validación: 605/605 pruebas; las dos ediciones arrancan en un sandbox con `EITOX_DATA` y su versión en el registro («0.6.0-beta.3 (Beta)» y «· Developer»), y capturan todas sus páginas, Configuración incluida.
- Pendiente: no está publicada (sin etiqueta `v0.6.0-beta.3`); se publica cuando Eito la apruebe (DU23, DU24). Sin probar la instalación en sí ni «Jugar» con Steam real.

---

## 2026-12-16 — Configuración (primera versión)
Claude Code (Opus 5.5) para Juan · feat/configuracion · 1 commit
- **Dónde y cómo.** Página nueva «Configuración» al pie de la barra lateral, encima de «Eito» (DU8, DU23). Sigue el patrón de Steam, Discord y Vortex:
  - categorías a la izquierda y ajustes a la derecha;
  - cada fila lleva su explicación y el control a la derecha, como en la Configuración de Windows;
  - cada cambio se guarda al momento en `config\settings.json`, sin botón «Guardar».
- **General:** al pulsar «Jugar», dejar EITOX abierto, minimizarlo o cerrarlo. Si hay una operación en curso, minimiza en vez de cerrar.
- **Juego:**
  - la carpeta del juego, con los mismos comandos que la página Juego;
  - los detalles del Workshop, que ya se guardaban pero no tenían interruptor.
- **Carpetas:** datos, respaldos y registros, solo para verlas y abrirlas. Moverlas arriesgaría los respaldos.
- **Accesibilidad:**
  - **Tamaño de la interfaz** (100, 110, 125, 150 %): una escala sobre el contenido de cada ventana (`UiPrefs`).
    - El modo compacto se mide en píxeles de la interfaz.
    - Los diálogos crecen con ella para que no se corten.
  - **Animaciones** («Como en Windows», «Menos», «Todas»). Se apagan las decorativas:
    - la entrada de la página, de los avisos y de los diálogos;
    - la elevación de las tarjetas;
    - el destello de un spray guardado;
    - la del logo de carga.
  - Los indicadores de progreso y la vista previa de los sprays animados se siguen moviendo. «Como en Windows» sigue *Efectos de animación* también con EITOX abierto.
- **Sin interruptor:** la vista y el orden de la Biblioteca y la barra plegada se recuerdan al cerrar.
- **Barra lateral:**
  - el botón de plegar sube a la cabecera, junto al logo (debajo con la barra plegada);
  - los elementos pasan de 9 a 7 px de relleno vertical.

  Sin eso, «Configuración» no cabía a 1080p al 125 %.
- **Modo de capturas:** saca las cuatro categorías (`settings-*.png`) y aplica la escala de la interfaz.
- **Fuera:** tema, colores y alto contraste, que esperan a K2 (DU23, actualizada).
- **Validación:**
  - `dotnet test` 605/605: 4 pruebas nuevas de ajustes, que se guardan, se leen, y un archivo viejo o editado a mano da los valores por defecto;
  - capturas a 1536×816 al 100 % y a 1700×950 al 150 %;
  - todos los controles con nombre para Narrador;
  - en vivo, elegir 125 % lo guarda en `settings.json` al momento.
- **Pendiente:**
  - que Eito lo revise;
  - probar «Jugar» con «Minimizar» y «Cerrar» con Steam real;
  - probar «Menos animaciones» a ojo.

---

## 2026-12-16 — Barra lateral: logo entero y botón de plegar visible
Claude Code (Opus 5.5) para Juan · fix/barra-lateral · 1 commit
- **Logo.** Con la barra plegada (68 px) no cabía: el logo mide 40 px más 12 de relleno, y el hueco era de 44. Se recortaba por la derecha desde que existe la barra. Ahora los márgenes laterales bajan a 8 px en ese modo, y el botón del logo ya no lleva el margen derecho de 8 px del estilo base de los botones, que se comía ese espacio. El logo queda entero y centrado (comprobado con la captura ampliada).
- **Botón de plegar.** No mostraba nada, porque el estilo con las flechas estaba como estilo implícito en `TextBlock.Resources` y el estilo explícito `Icon` lo pisaba. Ahora:
  - lleva la flecha y el texto «Plegar menú», o solo la flecha con la barra plegada;
  - se oculta cuando la ventana es tan estrecha que la barra va plegada a la fuerza (`State.IsCompact`), porque ahí no hacía nada.
- Abrir la barra al pasar el cursor por encima se descartó:
  - se abre sin querer al ir hacia el contenido;
  - no sirve con teclado;
  - tapa la página.
- Validación: capturas a 1280×800 (barra plegada) y 1700×900 (desplegada), a 120 ppp.
## 2026-12-16 — Redes con ícono y color
Claude Code (Opus 5.5) para Juan · feat/redes-iconos · 1 commit
- Los botones de redes llevan el ícono de la red en su color: la tarjeta «Redes de Eito» de Inicio, la página de Eito y los créditos de Feedback.
- En la página de Eito, cada tarjeta lleva además el borde en ese color.
- Los íconos son de Simple Icons (CC0) y van como trazos dentro de `SocialIcons` (`Infrastructure/Branding.cs`), sin archivos de imagen.
- TikTok, X y GitHub van en blanco: su color de marca es negro, y sus guías permiten el blanco sobre fondo oscuro. El resto de colores dan al menos 3:1 sobre las tarjetas.
- Los botones mantienen su nombre para Narrador.
- Juan añade su TikTok (`@juanvelasco.tsx`) en los créditos y en `CREDITOS.md`.
- `THIRD-PARTY-NOTICES.md` cita Simple Icons y aclara que las marcas son de sus dueños.
- Validación:
  - capturas de Inicio, Eito y Feedback;
  - los trazos se compararon con los SVG de Simple Icons 16.41.0;
  - `dotnet test` 601/601.
- Pendiente: que Eito lo vea, porque la página es suya (DU24).
## 2026-12-16 — Narrador comprobado de oído y piel al día
Claude Code (Opus 5.5) para Juan · docs/narrador-oido · 1 commit
- Juan encendió Narrador con una compilación de `main` en el sandbox: leyó el aviso «Paquete creado…». El pendiente de la entrada anterior queda cerrado.
- `poc/refugio-minimalista`: se fusionó `main` sin conflictos, así que la piel también anuncia los avisos.
- Validación en la piel:
  - `dotnet test` 601/601;
  - `escuchar-avisos.cs` capta 1 anuncio con el texto del aviso.
- Pendiente:
  - revisar la piel en el monitor de Juan, con los efectos apagados y con alto contraste;
  - la sesión con jugadores.

---

## 2026-12-16 — Narrador anuncia los avisos
Claude Code (Opus 5.5) para Juan · fix/narrador-avisos · 1 commit
- Los avisos de abajo a la derecha (toasts) ya se anuncian al aparecer. En WPF, marcar una región activa no basta: hay que lanzar `LiveRegionChanged` desde código. Lo hace la propiedad adjunta `LiveNotice.Announce` (`Infrastructure/LiveNotice.cs`) en el texto del aviso. Hallazgo de la prueba de concepto, criterio 3d de §4.7.
- `--screenshots` muestra ahora un aviso y lo guarda en `toast.png`.
- Validación:
  - `scripts/pruebas/escuchar-avisos.cs` escucha lo que Windows recibe para Narrador: 0 anuncios sin el arreglo y 1 con él, con el texto del aviso;
  - `dotnet test` 601/601.
- Pendiente: oírlo con Narrador encendido (lo comprueba Juan); los diálogos no lo necesitan porque toman el foco.

---

## 2026-12-16 — Prueba de concepto de la Biblioteca: Silkscreen y sesión preparada (DU19, jornada 4 de 4)
Claude Code (Opus 5.5) para Juan · poc/refugio-minimalista (sin fusionar), docs/poc-jornada-4 · 1 commit en la rama de prueba y 1 de documentos
- Alternativa B, elegida por Juan: el título en Silkscreen se ajusta al escalado para que cada píxel de la fuente ocupe píxeles enteros de pantalla. Mide 16 px a 100 %, 19,2 px a 125 % y 21,3 px a 150 %, y se recalcula al cambiar de monitor. Además, `UseLayoutRounding` en la ventana evita que el título empiece a mitad de píxel.
- A 125 % (el monitor de este PC) los trazos pasan de anchos desiguales a múltiplos exactos de 3 px. Corrección a la jornada 3: solo las capturas a 125 % son reales en este PC.
- Prueba de desenfoque: en la piel destaca «Crear paquete», aunque el botón de jugar de la barra lateral compite un poco.
- Kit de la sesión con jugadores fuera del repositorio (`..\_poc-sesion-jugadores\`): las dos versiones, 100 addons de prueba que se reinician en cada arranque y la hoja de sesión. Los dos lanzadores están probados.
- Validación: `dotnet test` 601/601; la auditoría de accesibilidad no cambia; las capturas a 1280×672 están sin cortes.
- Pendiente:
  - Juan revisa la piel en su monitor y con los efectos de Windows apagados, y recluta de 3 a 5 jugadores;
  - Narrador y los avisos, como arreglo aparte para `main`;
  - el texto de la OFL.

  Informe: [auditorias/poc-biblioteca-2026-12-12.md](auditorias/poc-biblioteca-2026-12-12.md).

---

## 2026-12-16 — Prueba de concepto de la Biblioteca: comprobación (DU19, jornada 3 de 4)
Claude Code (Opus 5.5) para Juan · poc/medicion y poc/refugio-minimalista (sin fusionar), docs/poc-jornada-3 · 4 commits en las ramas de prueba y 1 de documentos
- Herramientas en `poc/medicion`: `EITOX --a11y <csv>` (controles alcanzables con Tab, lo que lee Narrador, tamaño y foco) y `EITOX_SCREENSHOT_DPI` para capturar a 125 y 150 %.
- Piel: nombres accesibles para las cifras de la cabecera y los botones del detalle (7 sin nombre en `main`); las animaciones de la ventana usan las duraciones de §4.3 y valen cero con «Efectos de animación» apagado; la barra de progreso deja el cian.
- Capturas a 1024×600, 1280×672 y 1400×860, a 100, 125 y 150 %, de `main` y de la piel: sin textos cortados en ninguna.
- No cumple: Silkscreen a 20 px no cae en su rejilla de píxeles (grises a 100 %, trazos desiguales a 125 %), y Narrador no anuncia los avisos (tampoco en `main`). Alternativas de Silkscreen en el informe: [auditorias/poc-biblioteca-2026-12-12.md](auditorias/poc-biblioteca-2026-12-12.md).
- Validación: `dotnet test` 601/601 en la piel.
- Pendiente (jornada 4): elegir y aplicar la alternativa de Silkscreen, avisos para Narrador si cabe, prueba en el monitor de Juan a 125 % y con los efectos apagados, y preparar la sesión con jugadores.

---

## 2026-12-12 — Prueba de concepto de la Biblioteca: la piel (DU19, jornada 2 de 4)
Claude Code (Opus 5.5) para Juan · poc/refugio-minimalista y poc/medicion (sin fusionar), docs/poc-jornada-2 · 4 commits en las ramas de prueba y 1 de documentos
- `poc/refugio-minimalista`: paleta de §4.3 con un color por papel, esquinas rectas, escala de 5 tamaños, Rubik y Silkscreen incrustadas, botones de 36/32/44 px y sin animación en el paso del ratón; la Biblioteca pasa de 42 colores escritos a mano a 0 y sin plurales «(s)». Sin cambios de lógica; `dotnet test` 601/601.
- La primera comparación daba la piel más lenta, pero `main` medido otra vez también había empeorado: deriva del PC entre sesiones. `medir-biblioteca.ps1` alterna ahora las ramas en la misma sesión; medida así, la piel no empeora CPU, memoria ni búsqueda (§4.7.2).
- Rubik frente a Segoe UI en la misma piel: sin diferencia clara al medir alternando.
- Detalle en [auditorias/poc-biblioteca-2026-12-12.md](auditorias/poc-biblioteca-2026-12-12.md).
- Pendiente (jornada 3): adaptabilidad y escalado (Silkscreen a 125 %, pesos de Rubik), accesibilidad (Tab, Narrador, 24×24 px), integridad funcional y lo que falta de la piel (íconos de pixel art, colores de `Tone`, barra de progreso, texto de la OFL).

---

## 2026-12-12 — Prueba de concepto de la Biblioteca: medición de `main` (DU19, jornada 1 de 4)
Claude Code (Opus 5.5) para Juan · poc/medicion (sin fusionar) y docs/poc-medicion-main · 1 commit cada una
- DU19: tiempo máximo de 4 jornadas, decidido por Juan.
- `poc/medicion`: `EITOX --perf <csv>` (desplazamiento de 10 s a velocidad fija en lista y cuadrícula, memoria, búsqueda y seleccionar todos), `scripts/pruebas/generar-biblioteca.cs` (bibliotecas con la misma semilla, sin material de terceros) y `scripts/medicion/medir-biblioteca.ps1` (calentamiento y mediana de 3).
- Resultados e interpretación en [auditorias/poc-biblioteca-2026-12-12.md](auditorias/poc-biblioteca-2026-12-12.md). El percentil 95 queda topado a 16,7 ms por el monitor de 60 Hz; se comparan los fotogramas de más de 33 ms, la CPU y la memoria.
- Hallazgo en `main`: la cuadrícula (vista por defecto) no se virtualiza; 862 MB al abrir la Biblioteca con 1 000 addons y 1,28 GB tras desplazar. La prueba de concepto no lo corrige; opciones en el informe.
- Restaurada la entrada de la publicación de 0.6.0-beta.2 (#77), que se perdió al resolver el conflicto de #76.
- Pendiente: punto de control con Juan antes de la jornada 2.

---

## 2026-12-12 — Publicación de 0.6.0-beta.2 para testers
Claude Code (Opus 5.5) para Juan · chore/publicar-beta2 · 1 commit
- CHANGELOG con fecha, `CREDITOS.md` con la versión y versión publicada anotada en `ESTADO.md`.
- Instalador de la edición Beta con `build.ps1` (pruebas incluidas) desde `main` tras esta fusión; copia y SHA-256 en `..\_archive-ModLoader\2026-12-12_release-v0.6.0-beta.2\`; etiqueta `v0.6.0-beta.2` sobre ese commit.
- No lleva los créditos de #76.

---

## 2026-12-12 — Créditos con fichas del equipo (DU24, pendiente de Eito)
Claude Code (Opus 5.5) para Juan · feat/creditos-equipo · 1 commit
- La tarjeta «Créditos» de Feedback muestra fichas por persona (nombre, rol, aportes y enlaces): Eito primero, como creador y autor original, con sus redes de `Branding.Socials`; Juan como codesarrollador, con su GitHub e Instagram. Debajo, sin cambios, IA, componentes de terceros y el aviso de Valve. Los enlaces siguen la regla de siempre: solo los `https` tienen botón (`PublicLink`).
- `Branding.Team` (nuevo, `Contributor`) sustituye las dos primeras líneas de `Branding.Credits`; `CREDITOS.md` dice lo mismo.
- Página «Eito»: al pie, debajo de las donaciones y separada por una línea, «Codesarrollador · Juan Manuel Velasco Duque» con sus enlaces, en pequeño. El resto de la página no cambia: sigue siendo la de Eito. Los datos salen de `TeamMember.All` (los mismos de Feedback).
- Validación: `dotnet test` 601/601; capturas de Feedback y de la página Eito en la edición Beta a 1400×860 y 1280×672 en un sandbox (las fichas pasan de línea y no se cortan).
- Pendiente: que Eito apruebe el rol y el texto (DU24); el perfil de Steam de Juan, si quiere añadirlo (falta la URL).

---

## 2026-12-10 — Versión 0.6.0-beta.2
Claude Code (Opus 5.5) para Juan · chore/version-beta2 · 1 commit
- Versión a `0.6.0-beta.2` (`FileVersion` 0.6.0.2) en `Directory.Build.props`, con los valores por defecto de `installer/EITOX.iss`, `LICENSE.txt` y `CHANGELOG.md` (la entrada sin publicar pasa a beta.2, con DU20 en Correcciones). Así el instalador nuevo no se confunde con el de beta.1.
- Validación: Juan recorrió con Tab la compilación Beta de `main` tras #74 y el foco se mueve por la app; instalador regenerado con `build.ps1`.
- Pendiente: publicar (etiqueta `v0.6.0-beta.2`, anotar en `ESTADO.md`) cuando se entregue a los testers.

---

## 2026-12-10 — Accesibilidad de la beta (DU20): foco visible y textos cortados
Claude Code (Opus 5.5) para Juan · fix/accesibilidad-du20 · 1 commit
- Foco: estilo `FocusRing` en `Theme.xaml` (contorno de 2 px en cian, solo al navegar con teclado) en lugar de `FocusVisualStyle={x:Null}` en todos los estilos y vistas; antes el foco del botón principal y del desplegable no se veía (A1). Sin cambios de colores ni bordes (eso va en la 0.7).
- Textos cortados (C3): Herramientas reparte el ancho entre el centro y el autoexec (300–400 px), que ya no se sale de la ventana a 1400 px; nombres y estados de módulo, títulos de tarjeta y botones del pie pasan de línea; la fila de Binds ya no corta «Agregar bind». Biblioteca: el resumen de la barra inferior pasa a dos líneas. Sprays: «Guardar en carpeta de Sprays» pasa de línea.
- Validación: `dotnet test` 601/601; capturas de la edición Beta antes y después a 1400×860 y 1280×672 en un sandbox.
- Sin probar: el foco recorriendo la app con Tab (el permiso de control era para la EITOX instalada, no para la compilación de prueba).

---

## 2026-12-10 — Decisiones de la 0.7 anotadas (DU17 a DU21 y DU23)
Claude Code (Opus 5.5) para Eito · docs/decisiones-du17-21 (#72) · 2 commits
- #67 se fusionó sin anotar lo que Eito respondió en su comentario. `DUDAS.md`: DU17 a DU21 pasan a cerradas con esas respuestas (dirección «Minimalismo temático», botones de 36/32/44 px, prueba de concepto después de la beta y acotada, accesibilidad barata en la 0.6.0 y alto contraste según la prueba); DU23 nueva: sección «Configuración» con accesibilidad, al pie del menú y arriba de «Eito». Notas en DU6, DU8 y DU10.
- `ESTADO.md` y el aviso de `docs/planes/rediseno-refugio-0.7.md` dejan de decir «pendiente de Eito».
- Solo documentos.

---

## 2026-12-10 — CRC-32 acelerado al crear el paquete
Claude Code (Opus 5.5) para Eito · perf/crc32-acelerado (#71) · 2 commits
- Revisión técnica del 2026-12-10: `Crc32` (`ModLoader.Vpk`) calculaba byte a byte con tabla, a unos 400 MB/s, y la creación del paquete lo pasa dos veces por cada byte (al escribir y al verificar). Ahora envuelve `System.IO.Hashing.Crc32` (Microsoft, MIT, 10.0.16), vectorizado: 9 000–10 000 MB/s en este PC con valores idénticos. La interfaz pública de `Crc32` no cambia.
- Medición con `scripts/medicion/medir-paquete.cs` (nuevo; solo lee los mods del juego), 73 VPK reales, 1 507 MB, 5 medidas tras un calentamiento:
  - Verificar: 3,0 s → 0,4–0,9 s.
  - CPU de combinar: 3,7–4,5 s → 1,7–2,1 s. CPU total: unos 7 s → unos 2,6 s.
  - Tiempo real total: mediana 18,4 s → 8,4 s, pero con mucho ruido (3,7–17,2 s): combinar depende de cuándo Windows vuelca el disco. Lo seguro es la verificación y la CPU.
  - Mismo pak antes y después: SHA-256 `9BE5FA3B436A0249…`, 4 529 archivos.
- Pruebas: `MatchesTheByteTableReferenceForRandomDataAndSplits` (compara con el algoritmo anterior en 12 longitudes y trozos aleatorios) y `EmptyInputIsZero`.
- `THIRD-PARTY-NOTICES.md` y `licenses/System.IO.Hashing-THIRD-PARTY-NOTICES.txt` (el texto MIT es el de `dotnet-runtime-LICENSE.txt`).
- Validación: `dotnet build` sin avisos, `dotnet test` 593/593.
- Sin probar: crear el paquete desde la app con la barra de progreso (el mismo código, medido por fuera).
## 2026-12-10 — Prueba intermitente de P-7
Claude Code (Opus 5.5) para Juan · fix/prueba-intermitente-p7 · 1 commit
- `PackageRecordIsReadAgainWhenRewrittenWithSameLengthAndWriteTime` (#69) fallaba a veces en la CI (281 frente a 280 bytes): escribía el registro dos veces con `DateTime.UtcNow`, y el JSON quita los ceros finales de la fracción de segundo, así que las dos versiones no siempre medían lo mismo. Ahora usa la misma hora en las dos escrituras. Solo cambia la prueba.
- Validación: la clase `ProgressAndRecordCacheTests` pasa 10 de 10 veces en local; la CI del PR.

---

## 2026-12-10 — Un solo límite del paquete Versus (N-1, #11)
Claude Code (Opus 5.5) para Eito · fix/limite-paquete-unico (#70) · 2 commits
- Encargo `2026-11-26-limite-paquete-unico.md`, con la decisión de Eito del 2026-11-26: aviso desde 2 GB (posibles fallos de sonido) sin bloquear, y bloqueo solo por encima de 4 GB (límite del formato VPK).
- Antes: el bloqueo ya era el mismo en las tres entradas (`VersusPlan.MaxPackageBytes`, desde `e393452`), pero la interfaz tenía su propio umbral de 2,5 GB «recomendados» (`PackageGuide.MaxRecommendedBytes`): barra roja y aviso a partir de ahí, y «Cerca de los 2.5 GB» entre 2 y 2,5. No coincidía con el CHANGELOG de la 0.6.0.
- Ahora: `VersusPlan.WarnPackageBytes` (2 GB) y `VersusPlan.MaxPackageBytes` (4 GB) son la única definición, con `IsLarge`, `TooLarge` y `SizeWarning` al lado. `PackageGuide` (interfaz), el acceso directo (`App.xaml.cs`, deja el aviso en el registro) y `eitox-cli versus` (lo escribe y no sigue por encima de 4 GB) los usan. `MaxRecommendedBytes` desaparece.
- Interfaz: la barra de peso mide sobre 4 GB («Peso X / 4 GB»): naranja desde 2 GB y roja por encima de 4 GB. El texto de la (i) explica los dos umbrales.
- Pruebas: `PackageSizeIsWarnedFrom2GbAndBlockedOnlyAbove4Gb` cubre 1 GB y 2 GB justos (sin aviso), 2 GB + 1 byte, 2,5 GB, 3 GB y 4 GB justos (aviso, se puede crear), y 4 GB + 1 byte y 5 GB (bloqueado).
- Validación: `dotnet build` sin avisos, `dotnet test` 594/594.
- Sin probar: la barra en la app y el paquete de unos 3 GB en el juego (añadido a #35).

---

## 2026-12-10 — Revisión de Juan a #49: P-3, P-4, P-6, P-7 y P-8
Claude Code (Opus 5.5) para Eito · fix/revision-juan-49-bajo y fix/revision-juan-49-alto · 1 commit en cada rama
- Encargo `2026-11-26-revision-juan-pendiente.md`. Dos PR por riesgo (DU16): bajo en #68 (`fix/revision-juan-49-bajo`), alto (toca `ModLoader.Install`) en #69 (`fix/revision-juan-49-alto`). No había más comentarios de Juan sin responder: sus dos del #53 ya los resolvió él mismo.
- Bajo · P-3 (`App.xaml.cs`): el acceso directo separa activar de lanzar. Si Steam falla después de activar, el aviso es «Paquete activado, pero el juego no se abrió» y el código de salida es 3 (2 sigue siendo «no se activó»).
- Bajo · P-4: `CappedTextLog` nuevo en `ModLoader.Logging`; `%TEMP%\EITOX-errores.log` rota a `EITOX-errores.old.log` al llegar a 1 MB (como mucho unos 2 MB en total). Pruebas en `CappedTextLogTests`.
- Bajo · P-8 (`VpkArchive.cs`): el `<summary>` de `CopyEntryTo` vuelve encima de su método.
- Alto · P-6 (`InstallEngine.Mount`): los adaptadores de progreso creados en el hilo de trabajo pasan de `Progress<long>` a `InlineProgress<long>` (nuevo, en `ModLoader.Core`). Confirmado: con `Progress<long>` los avisos iban al grupo de hilos, desordenados y a veces después de que `Mount` terminara. El `Progress` de la interfaz (`Shell.MountProgressTo`) sigue igual y conserva el orden.
- Alto · P-7 (`OwnershipRegistry`): la caché de `versus-package.json` y `local-copies.json` compara el contenido en vez de la fecha y el tamaño; en FAT (fecha de 2 en 2 s) una reescritura del mismo tamaño pasaba por igual. Leer estos archivos de pocos KB es barato; lo que se ahorra sigue siendo el análisis del JSON.
- Validación: `dotnet build` sin avisos; `dotnet test` 593/593 en la rama de riesgo bajo y 594/594 en la de riesgo alto. Las 3 pruebas nuevas de P-6 y P-7 (`ProgressAndRecordCacheTests`) fallan con el código anterior y pasan con el nuevo.
- Sin probar: el aviso de P-3 con un fallo real de Steam (no se puede provocar en las pruebas).

---

## 2026-12-06 — Auditoría de interfaz y propuesta «El Refugio — Minimalismo temático»
Claude Code (Opus 5.5) para Juan · docs/propuesta-ui-refugio-minimalista · 1 commit
- [docs/auditorias/auditoria-ui-2026-12-06.md](auditorias/auditoria-ui-2026-12-06.md): auditoría de la interfaz actual (usabilidad, claridad, consistencia, accesibilidad y estética, con métricas), comparación de tres direcciones con prototipos de la misma pantalla, recomendación «El Refugio — Minimalismo temático» como revisión de DU6 y DU10, y prueba de concepto en WPF con criterios de aceptación medibles. Hoja comparativa en `auditorias/ui-2026-12-06/variantes.png`, con miniaturas de relleno (nada de terceros).
- `DUDAS.md`: abiertas DU17 a DU21 (de Eito); cerrada DU22, prioridades de diseño (Juan). `AGENTS.md`: una línea con DU22. Nota de revisión pendiente en el plan 0.7.
- Validación: capturas de `main` con `--screenshots` en un sandbox (38 mods copiados, sin escribir en el juego real); contraste calculado con la fórmula de WCAG 2; fuentes externas abiertas el mismo día.
- Pendiente: que Eito decida DU17 a DU21. Ni el código ni la planificación de la beta cambian.

---

## 2026-12-06 — Coherencia de marca y documentos
Claude Code (Opus 5.5) para Juan · fix/coherencia-marca-y-docs · 3 commits
- README: título EITOX; quitada la promesa de que el paquete creado en ModLoader «se guarda solo» (no es así desde `99feca5`, F-8); sección del Menú principal; límite de sprays 510 KB.
- `docs/equipo/LEEME.md`: `eitox-cli` con `versus`, proyecto `ModLoader.Backgrounds` y página del Menú principal en el mapa.
- `docs/hallazgos.md`: la tabla ya no se corta en H9 y H14 (líneas en blanco dentro); H9 dice dónde vive hoy el paquete; sin BOM.
- Textos: «gestionado por EITOX» en el bloque del spray y mensajes de `CfgDocument` y `PackArchive` con EITOX. El prefijo `// >>> ModLoader:` se queda: el constructor del autoexec protege todo bloque que no empiece por `EITOX:`. Comentario en el código y prueba `SprayBlockStaysProtectedFromTheAutoexecBuilder`. Siguen igual, a propósito, los identificadores ya guardados en disco (`// ModLoader` de gameinfo, `modloader.json`, `ModLoader - mods incluidos.txt`), como decidió la entrada del 2026-11-08.
- `scripts/medicion/medir-arranque.ps1` con BOM (PowerShell 5.1 leía mal los acentos). CHANGELOG: la entrada se llama como la versión, `v0.6.0-beta.1`.
- Bitácora: las entradas del 2026-11-13 pasan a [cambios/2026-11.md](cambios/2026-11.md).
- Validación: `dotnet build` sin avisos, `dotnet test` 591/591.
- Ramas: las 12 remotas ya fusionadas (#45, #49, #51, #52, #57, #58, #60, #61, #62; `feat/herramientas-autoexec` y `feat/sprays-capas-marcos` entraron dentro de #45, y `feat/rediseno-eitox` como `e9e63a8`) quedan como etiquetas `archivo/<rama>` y se borran; `fix/activar-mods-versus`, ya dentro de `main`, se borra sin etiqueta. En local se borran las 13 ramas cuyo remoto ya no existía.
- Pendiente: `MenuBackgroundService` escribe en el juego sin `TransactionJournal` (anotado en ESTADO).

---

## 2026-12-06 — Auditoría del 2026-11-12 en el repositorio
Claude Code (Opus 5.5) para Juan · docs/auditoria-2026-11-12 · 1 commit
- La auditoría de Juan sobre #43 y #45 (origen de E-1 a E-19) estaba fuera de git, en la raíz del clon. Pasa a `docs/auditorias/auditoria-2026-11-12.md` tal cual, con una nota de seguimiento arriba (qué PR resolvió cada E-*).
- Validación: sin rutas personales, IDs ni secretos (revisado a mano y con `grep`); enlaces relativos sin romper.
- Pendiente: nada.

---

## 2026-12-06 — Estructura final: docs/equipo y AGENTS.md
Claude Code (Opus 5.5) para Juan · docs/estructura-final · 1 commit
- `docs-proyecto/` → `docs/equipo/`, `AGENTES.md` → `AGENTS.md` (el puntero anterior desaparece; `CLAUDE.md` importa `@AGENTS.md`), `docs/banner-propuestas/` → `docs/planes/banner-propuestas/`. Detalle en `docs/MOVES_LOG.md`.
- «Qué modelo usar» ya no se repite: el detalle queda en `docs/equipo/FLUJO_TRABAJO.md` y `AGENTS.md` lleva una línea con el enlace.
- Validación: ver el PR.
- Pendiente: Eito cambia la ruta del buzón en las instrucciones del chat de planeación (`docs/equipo/chat/entrantes/`) y mueve los encargos que tenga sin commit en la carpeta vieja.

---

## 2026-12-06 — main traído a la reorganización (#53)
Claude Code (Opus 5.5) para Juan · docs/reorganizar-carpeta · 1 merge
- Merge de `main` (#52, #57–#62) en vez de rebase, para no hacer `push --force` sobre una rama publicada. Conflictos: `CONTEXTO_PARA_CLAUDE.md` sigue archivado (el cambio de #52, el banner, pasa al mapa de `docs-proyecto/LEEME.md`); `ESTADO.md` junta «Última sesión» de #53 con «Menú principal» de main, ya con #60–#62 fusionados.
- De paso, verificado: 589 pruebas (no 534) y N-3 corregido desde `99feca5` (copia al Escritorio opcional con `EitoxCopyBuild`), movido a `hallazgos-corregidos.md`. Esta entrada de la reorganización baja a su sitio por fecha.
- Validación: `dotnet build` y `dotnet test`, enlaces Markdown relativos (ver PR).
- Pendiente: revisión de Juan y fusionar; luego #54 → #55 → #56 y #59.

---

## 2026-12-06 — La CI corre las pruebas en todos los PR
Claude Code (Opus 5.5) para Juan · fix/ci-todos-los-pr · 1 commit
- `ci.yml` solo se disparaba con `pull_request` a `main`: los PR apilados (#54, #55, #56, con base en otra rama) solo tenían el check de autoría, y `gh pr checks` salía en verde sin pruebas. Se quita el filtro de rama de `pull_request`; `push` sigue limitado a `main`.
- Validación: el propio PR debe mostrar el check `test`; #54–#56 lo tendrán al fusionarse esto y entrar en su cadena.
- Pendiente: nada.

---

## 2026-11-27 — Menú principal: íconos de los modos
Claude Code (Opus 5.5) para Eito · feat/menu-principal-iconos (sobre #61) · commits de esta rama
- Encargo `2026-11-27-menu-principal-iconos.md`. Los íconos son `materials/vgui/menu_mode_*.vtf` (256x256, DXT1, 9 mips): campaign, versus, survival, scavenge, realism, mutation, singleplayer y offline_coop en `left4dead2\pak01_dir.vpk`, y realismversus, versussurvival y un mutation más nuevo en `update\pak01_dir.vpk`. Sin `menu_mode_border` (el marco).
- `MenuIconService`: lee cada original con la prioridad de `gameinfo.txt` (update primero); el reemplazo se recorta desde el centro al tamaño del original y se escribe en su formato con mips (`VtfFile`); se guarda en `storage\menu-icons\` y se empaqueta con un `addoninfo.txt` en `addons\eitox_menu_iconos.vpk`, activo en `addonlist.txt`, en una transacción del diario. «Revertir» rehace el addon sin ese ícono; sin ninguno, se quitan el addon y su entrada. `pak01_dir.vpk` no se toca.
- Elección: addon y no archivos sueltos. Los addons se montan por encima de los archivos del juego (así funcionan los mods de menú de la comunidad); archivos sueltos en `left4dead2\` no taparían los que trae la carpeta `update`. Para que los paquetes no lo apaguen, la biblioteca no lista los addons propios de EITOX (`EitoxAddons`): montar, cambiar o vaciar un paquete y `ApplyExactSet` solo tocan mods de la biblioteca. Diagnóstico no lo ve como huérfano porque el archivo existe.
- Validación: `dotnet test` en verde con pruebas nuevas (originales con update primero; mismo tamaño, formato y mips que el original; revertir uno y todos sin tocar otras entradas ni `pak01_dir.vpk`; juego abierto; montar dos paquetes y `ApplyExactSet` dejan el addon activo). En la app (UI Automation, sandbox con los íconos reales del juego en sus VPK): cambiar Campaña y Versus → addon de 88 KB y `"eitox_menu_iconos.vpk" "1"`; «Revertir todos» → sin addon ni entrada.
- Pendiente: que Eito lo vea en el juego (captura antes y después).

---

## 2026-11-27 — Menú principal: varios fondos, tramo de video y calidad medida
Claude Code (Opus 5.5) para Eito · feat/menu-principal-videos (sobre #60) · commits de esta rama
- Encargo `2026-11-27-menu-principal-videos-y-varios-fondos.md`.
- Servicio: `Apply` recibe de 1 a 5 fondos y el archivo `i` lleva el fondo `i mod n` (con 2: A B A B A), así el juego solo muestra los del jugador. El registro guarda cada fondo (hash, tamaño, copia `applied-N.bik`) y qué lleva cada archivo; un registro del formato anterior (un solo hash y `applied.bik`) se sigue entendiendo. `Reapply` y `Restore` manejan varias copias; al aplicar menos fondos se borran las copias sobrantes.
- Video: `VideoPlan` con el tramo elegido (`/Include(tA-tB)`, solo ese tramo va a RAD), siempre 30 fps (`/AdjustFrameRate30`, un video de 60 o 120 fps costaría el doble), niveles de calidad y «Fundido en el bucle» (RAD no mezcla dos tramos sin otro programa: el final funde a negro y el inicio vuelve desde negro, ¼ s cada uno, con `/Brightness0,1(…)` y `/Brightness1,0(…)`). RAD corre con prioridad baja.
- Medición (gameplay de L4D2 de Eito y el video del aniversario, 4 s con los mismos cuadros para RAD y para la referencia, SSIM/PSNR con ffmpeg): gameplay a 1920x1088 — 0,625 MB/s 0,868; 1,25 MB/s 0,906; 2,5 MB/s 0,941; 5 MB/s 0,969; 10 MB/s 0,989. Niveles: Ligero 40 MB (hasta 2,5 MB/s, tramo de hasta 30 s), Equilibrado 100 MB (hasta 5 MB/s, 75 s), Máxima 200 MB (hasta 10 MB/s, 75 s); tope absoluto 250 MB. Un primer intento midió mal (el MP4 se leía desde cuadros distintos en RAD y en ffmpeg) y a plena carga; el equipo de Eito se apagó durante esa medición.
- Interfaz: 5 casillas, línea de tiempo con 10 miniaturas y dos asas, «Reproducir el tramo» en bucle, duración y peso estimado a la vista, selector de calidad con aviso en «Máxima», «Fundido en el bucle», «Aplicar (n de 5)» con progreso por fondo y «Cancelar». Los ajustes, tramos, calidad y fundido de las 5 casillas se guardan (también lee el archivo del editor anterior).
- Validación: `dotnet test` en verde (pruebas nuevas del reparto, varios fondos con restaurar y volver a aplicar, copias sobrantes, más de 5 fondos, registro antiguo, tramo exacto, niveles bajo su tope y 250 MB, 30 fps, fundido); prueba en la app con UI Automation (ver el PR).
- Pendiente: prueba de Eito en el juego.

---

## 2026-11-27 — Menú principal: editor del fondo y sin franja verde
Claude Code (Opus 5.5) para Eito · feat/menu-principal-editor · commits de esta rama
- Encargo `2026-11-27-menu-principal-editor.md`. «Fondos» pasa a «Menú principal» (debajo de Sprays) con pestañas «Fondo» e «Íconos» (vacía hasta su encargo).
- Franja verde: los fondos del juego son 1280x720 (720 = 45 × 16) y el nuestro era 1920x1080 (1080 no es múltiplo de 16); Eito vio unos 8 px de basura verde y morada, justo lo que falta hasta 1088. `StillPlan` saca ahora lados múltiplos de 16 (1080p → 1920x1088, encuadre con esa forma; 0,7 % más alto, que el estiramiento a la pantalla no deja ver). Sin confirmar en el juego: van tres .bik de prueba (1080, 1088 y 720) en `Escritorio\EITOX_Builds\pruebas-menu-principal\`.
- Brillo: medido con ffmpeg, la conversión no aclara (medias RGB 169,4/131,7/161,3 frente a 169,7/130,5/161,7; carta de 16 grises con ±1 nivel). La diferencia sale del juego al mostrarlo; la carta de grises de la prueba sirve para medirla con una captura de Eito y corregir la conversión.
- Editor: `BackgroundEdits` (zoom 1–4 y posición del encuadre con la forma de la salida, brillo, contraste y saturación de `ImageEdits` de Sprays, oscurecer el lado izquierdo y desenfoque de caja en tres pasadas) y `BackgroundRenderer`, que dibuja la vista previa y el archivo final con el mismo código. Imagen: se dibuja a la salida, se guarda como BMP y RAD solo la comprime. Video: encuadre con `/Crop` y `/Scale`, brillo y saturación con `/Brightness` y `/Saturation`, y subir el contraste con `/Contrast` (RAD no baja el contraste ni oscurece por zonas ni desenfoca). Vista previa con un esquema genérico del menú (formas y palabras propias). Los ajustes del último fondo se guardan en `config\menu-background-editor.json`. Se puede aplicar un `.bik` ya hecho (lo valida y lo aplica tal cual).
- Validación: `dotnet test` (pruebas nuevas del encuadre, zoom, posición, brillo/contraste/saturación iguales a Sprays, oscurecer, desenfoque, filtros de video y BMP); prueba en la app con UI Automation en un sandbox: foto con zoom 1,6, brillo 25 y oscurecer 70 → `.bik` «BIKi» 1920x1088 de 2,08 MB con los ajustes visibles; restaurar con hashes idénticos.
- Pendiente: confirmación de Eito en el juego (franja y brillo) y, si la captura muestra que el juego aclara, la corrección en la conversión.

---

## 2026-11-27 — Qué modelo usar en Claude Code
Claude Code (Opus 5.5) para Eito · docs/modelos-por-tarea · commits de esta rama
- Encargo `2026-11-27-modelos-por-tarea-2.md` (sustituye al `-por-tarea.md`, que se borra de `entrantes/`): subagente `Explore` del proyecto en `.claude/agents/Explore.md` (`model: haiku`, `tools: Read, Grep, Glob`) y sección «Qué modelo usar» en `AGENTES.md` y `FLUJO_TRABAJO.md` con la regla de calidad, el reparto Haiku / Sonnet / Opus y `/model opusplan` / `/model opus`.
- Verificado en la documentación de Claude Code: un subagente de proyecto llamado `Explore` sustituye al integrado y conserva su `model`; `opusplan` usa Opus en el modo plan y Sonnet al ejecutar; el modelo real se lee en `modelUsage` de `claude -p --output-format json`.
- Sin comprobar: que corre en Haiku. El CLI de esta máquina no tiene sesión iniciada («OAuth session expired»); el comando de comprobación está en `FLUJO_TRABAJO.md`.

---

## 2026-11-26 — Fallos visibles antes de la beta 0.6.0
Claude Code (Opus 5.5) para Eito · fix/fallos-visibles-0-6-0 · commits de esta rama
- Cifras de compatibles: Inicio contaba el veredicto «Compatible» del clasificador (incluía mapas, mods locales y dañados) y ModLoader solo los compatibles sin advertencias. Una sola definición en `ModPresentation.WorksInVersus` / `CountWorksInVersus` (compatible, con o sin advertencias); las advertencias son un subconjunto. La usan Inicio, la cifra de ModLoader y su filtro. Prueba nueva en `ModPresentationTests`.
- Glows: la vista previa va encima y la lista debajo, a todo el ancho; los nombres pueden partirse en dos líneas. Antes la lista tenía unos 200 px y se cortaba («Compañero in…»).
- Herramientas: la nota de cada módulo («El juego también guarda…») va encima de los botones, a todo el ancho; antes salía una palabra por línea.
- Paquete instalado sin guardar (solo investigación): `99feca5` (2026-11-03) quitó a propósito el guardado automático de «Crear paquete»; la auditoría lo anotó como F-8. Se corrigen dos textos que lo seguían prometiendo (Paquetes vacío e Inicio). El código de guardado no cambia.
- Indicador FPS / GPU / CPU: no existe en el código de EITOX ni en las capturas; en el PC de Eito corre `NVIDIA Overlay` (NVIDIA App), cuya capa de estadísticas se activa con Alt+R. Sin cambios.
- Validación: `dotnet build` sin advertencias; `dotnet test` 535/535; capturas `--screenshots` en sandbox (datos vacíos, juego falso con `L4D2_DIR`) de Glows, Vida (como infectado), Imagen y LERP. Una de tres tandas de capturas se cortó tras Paquetes sin error en el registro; las otras dos salieron completas.
- Sin probar: las cifras con mods reales (el sandbox no tiene mods) y el 125 % (el modo de capturas no cambia el DPI).
- Pendiente: el texto cortado «Respuesta rápida» de LERP; guardar solo el paquete instalado (0.7, PR con revisión de Juan).

---

## 2026-11-26 — Decisiones del issue #15 en DUDAS.md y en la interfaz
Claude Code (Opus 5.5) para Eito · feat/decisiones-issue-15 · commits de esta rama
- Encargo del chat `2026-11-26-decisiones-issue-15.md`: DU11 (banner), DU12 (redes), DU13 (donaciones en pausa), DU14 (modo Addons oculto) y DU15 (Mira y Cámara visibles) en «Cerradas»; DU16 (revisión en dos niveles) en «Abiertas», responsable Juan. Las DU empiezan en 11 porque #54 ocupa DU5 a DU10.
- `Branding.cs`: las cinco redes de Eito con su https; `DonationUrl` sigue en null. Que la columna de donaciones no deje hueco ya lo hace #52 (`f93218a`).
- Paquetes: «Cambiar modo de carga…» se oculta en los paquetes Versus y sigue en los clásicos (addons), para que un paquete antiguo en modo clásico pueda volver a Versus. Sin tocar `ToggleMode`.
- ADR 0001: nota fechada en la decisión B (el modo principal es el paquete Versus).
- Mira (módulo de la mira) y Cámara (campo de visión y brazos, en Imagen) ya se mostraban: sin cambios de código.
- Validación: ver el PR.
- Pendiente: la comprobación de Mira y Cámara en servidor oficial (D5) en #35; respuesta de Juan a DU16.

---

## 2026-11-26 — Plan del rediseño «El Refugio» (0.7), sin implementar
Claude Code (Opus 5.5) para Eito · docs/plan-refugio-0.7 · commits de esta rama
- Encargo del chat de planeación `2026-11-26-plan-rediseno-refugio.md`: nuevo `docs/planes/rediseno-refugio-0.7.md` con los 10 puntos (cuándo, estilo, colores, paneles, íconos, propiedad intelectual, menú de 6, casuales, animaciones y reglas técnicas) y el enlace al lienzo; DU5 a DU10 en `DUDAS.md`; `ESTADO.md` lo cita en «Pendientes fuera de la v0.6.0».
- Comprobado: licencias de Silkscreen y Rubik (OFL) y Permanent Marker (Apache 2.0, no OFL) en el repositorio de Google Fonts; contraste WCAG de la paleta: todo el texto pasa 4,5:1 sobre los fondos oscuros, y en los botones de color el texto debe ir oscuro.
- Validación: solo documentación; sin código tocado.
- Pendiente: decidir en la 0.7 si la pintada del banner (#52, Press Start 2P) se rehace con las fuentes del plan.

---

## 2026-11-26 — Reorganización de la carpeta: un solo contexto, docs/ agrupado y buzón del chat
Claude Code (Opus 5.5) para Eito · docs/reorganizar-carpeta · commits de esta rama
- Contexto único: `AGENTES.md` (recibe «Commits y autoría», la regla del chat de planeación y la prohibición de `git clean`); `CLAUDE.md` (importa `@AGENTES.md`) y `AGENTS.md` quedan como entradas cortas. Se archivan fuera del repo `CONTEXTO_PARA_CLAUDE.md`, `docs/EITOX_HANDOFF.md` y `docs/EITOX_REPORT.md` (0.5.0, 298 pruebas); su mapa de la interfaz pasa a `docs-proyecto/LEEME.md`. `docs/WORKFLOW.md` se fusiona en `FLUJO_TRABAJO.md` («Carpetas y versiones», al día con `EITOX.iss` y `EITOX_DATA`).
- `docs/` por tipo: `auditorias/`, `planes/`, `referencia/` (con `git mv`). `hallazgos.md`, `paridad.md`, `herramientas-autoexec.md` y `beta/` no se mueven porque los citan `src/` y el instalador.
- Bitácora: aquí quedan las dos últimas semanas; lo anterior, sin cambios, en `docs/cambios/2026-11.md` (también `merge=union`).
- `ESTADO.md`: 62 líneas, con «Última sesión» y el estado del issue #15; los 14 hallazgos corregidos u obsoletos pasan a `docs/auditorias/hallazgos-corregidos.md`.
- Chat de planeación: `docs-proyecto/chat/entrantes/` y `hechos/`, guía `docs-proyecto/PARA_CHAT_FLUJO.md`. El hook `Stop` ya no avisa por los encargos sin tomar (probado: calla con solo un encargo nuevo y avisa con cualquier otro cambio).
- Fuera de git: `_archive/` pasa a `..\_archive-ModLoader\` (80 archivos, bytes comprobados; registro en `docs/MOVES_LOG.md`). `CLAUDE.local.md` entra en `.gitignore`.
- Validación: 0 enlaces Markdown rotos; búsqueda de rutas entre comillas a archivos que ya no existen (solo quedan en la bitácora y en auditorías antiguas, como historia); `dotnet build` sin advertencias y `dotnet test` 534/534.
- Pendiente: revisión de Juan; actualizar sobre `main` el PR que entre después (#52 o este).

---

## 2026-11-26 — Fondos del menú, PR 2: videos
Claude Code (Opus 5.5) para Eito · feat/fondos-menu-video · commits de esta rama
- RAD Video Tools lee MP4 (y MOV, M4V, WMV, AVI) por Media Foundation: no hace falta ffmpeg. `VideoPlan`: el mismo recorte 16:9 central y máximo 1920x1080 que una imagen, `/Include(s-t60)` si dura más de 60 s, `/AdjustFrameRate30`, `/NoSound` y `/DataRate` = mín(1 250 000 B/s, 90 % de 100 MB entre la duración). Si el resultado pasa de 100 MB se vuelve a comprimir con la velocidad escalada y, si aun así se pasa, se detiene sin tocar el juego.
- La página acepta videos: tamaño, duración y un cuadro de vista previa con el reproductor de Windows (`VideoProbe`), y avisa al aplicar si se recortó o se comprimió.
- Medido: con la velocidad automática un video sintético de 70 s a 1440p60 (407 MB) quedaba en 133,5 MB; con la fija queda en 71,5 MB (60 s, 1920x1080, 30 fps) en 209 s. Uno de 10 s a 1080p: 11,9 MB en 23 s.
- Validación: pruebas nuevas de `VideoPlan` y de los argumentos; conversión real de los dos videos; prueba en la app con UI Automation en un sandbox (ver el PR).
- Pendiente: prueba de Eito en el juego.

---

## 2026-11-26 — Fondos del menú, PR 1: imágenes
Claude Code (Opus 5.5) para Eito · feat/fondos-menu-imagen · commits de esta rama
- Encargo del chat `2026-11-26-fondos-menu.md`. Proyecto nuevo `ModLoader.Backgrounds`: `MenuBackgroundService` (aplicar, estado, volver a aplicar, restaurar), `BinkEncoder` + `StillPlan` (recorte 16:9 central, máximo 1920x1080 sin agrandar, 4 s a 24 fps, sin sonido, recompresión si pasa de 10 MB) y `RadVideoTools` (descarga, firma y instalación de RAD Video Tools). Página «Fondos» debajo de Sprays y aviso al iniciar si Steam devolvió los fondos.
- Hallazgos que cambian el encargo: RAD ya no publica un 7z con contraseña y SHA1, sino `RADTools.exe` (instalador NSIS firmado por Epic Games, sin hash): se verifica la firma Authenticode y se instala con `/S /D=`. El compresor hace Bink 2 por defecto y `/Bink1` escribe «BIKk»; el juego trae binkw32 1.99r y sus fondos son «BIKi», así que se usa `/Bink1Old`. Los fondos del juego son 1280x720, 24 fps, 15 s, unos 9,7 MB cada uno y sin audio.
- Respaldo: los 5 originales van una sola vez a un respaldo base de `BackupStore`, y solo si parecen los del juego (5 videos distintos): un fondo de EITOX o un mismo video con los 5 nombres (otro mod) no se guarda como original. Escritura: copia `.eitox-new` junto a cada archivo, cambio con `.eitox-prev` y vuelta atrás si algo falla; un cambio cortado se deshace antes del siguiente.
- Validación: `dotnet build` sin advertencias; pruebas nuevas (recorte 16:9, respaldo único, otro mod, juego abierto, Steam restaura y se ofrece volver a aplicar, cambio cortado, cabeceras Bink); prueba de punta a punta con RAD real y los 5 fondos reales copiados a un sandbox: aplicar y restaurar con hashes idénticos. Foto de 4000x3000: 1,85 MB en 18 s.
- Corrección tras la primera prueba de Eito: el instalador de RAD pide administrador en su manifiesto y, lanzado sin shell, fallaba con «La operación solicitada requiere elevación». Ahora se lanza con la capa `RunAsInvoker`: se instala con los permisos del usuario en la carpeta de datos, sin UAC, sin entrada en «Aplicaciones» y sin asociar `.bik`. Probado con el instalador real: instala, se encuentra y convierte.
- Pendiente: prueba de Eito en el juego; PR 2 (videos).

---

## 2026-11-23 — Banner de Inicio en pixel art propio (adiós a l4d2-banner.jpg)
Claude Code (Opus 5.5) para Eito · feat/banner-pixel-art · commits de esta rama
- `l4d2-banner.jpg` (parecía arte de Valve) se sustituye por `Assets/banner-eitox.png`: pixel art original de EITO, propuesta C («Muro EITOX») de las tres de `docs/banner-propuestas/`, generada con `scripts/arte/banner_eitox.py` sobre el kit de escenarios de la biblioteca de pixel art de EITO (importado, no copiado).
- Inicio pinta el banner a su tamaño natural (192 ppp = 232 DIP de alto), alineado a la derecha y con vecino más cercano, en lugar de `UniformToFill` con interpolación. No hace falta versión @2x.
- Inicio: la columna de «Apoyar proyecto» ya no reserva su ancho (4*) cuando no hay URL de donación: sin hueco en la tarjeta «¿Qué es EITOX?».
- Créditos: sección «Arte» en `CREDITOS.md` y Press Start 2P (OFL 1.1, verificada en google/fonts y en el propio archivo de la fuente) en `THIRD-PARTY-NOTICES.md`.
- Revisión de imágenes: las que están en git (`assets/`, `installer/assets/`, `src/ModLoader.App/Assets/`) son todas de marca EITO. Fuera de git (ignoradas): `reference/DCE/...` (icono con el logo de Left 4 Dead 2 y un fondo de anime de terceros) y `_archive/`. `l4d2-banner.jpg` sigue en el historial (issue aparte, #13).
- Validación: `dotnet build` sin advertencias; `dotnet test` 534/534; capturas de Inicio al 100 % (modo `--screenshots`) y al 125 % (app real): bloques de 2×2 exactos al 100 %, 2/3 px alternos y sin suavizado al 125 %.
- Pendiente: probar a 150 % y 200 % en una pantalla real; marcar en `ESTADO.md` la decisión del banner como resuelta cuando se fusione.

---

## 2026-11-23 — ESTADO.md al día tras #49 y #50
Claude Code (Opus 5.5) para Eito · docs/estado-2026-11-23 · este commit
- `ESTADO.md` decía que #49 estaba pendiente (fecha 13-nov). Ahora refleja `main`: 0.6.0-beta.1 con #47–#50, ramas remotas ya contenidas, una sección «Siguiente paso: cerrar la v0.6.0» (pruebas a mano de #35, decisiones de Eito del issue #15, F-6 y P-3/P-4/P-6/P-7/P-8 de la revisión de #49) y otra de pendientes fuera de la v0.6.0 (#38, E4, A16, C1, E10, E-8, E-18, #19, #21, #22).
- Hallazgos: H-10, N-4 y N-5 pasan a «Corregido» (#49: C12, C3, I6) tras comprobarlo en `InstallEngine.cs` y `Shell.cs` (`WatchGameAsync` con `try/catch`, `CanLaunch => GameFound && !GameRunning`); H-8 queda parcial (vaciar con confirmación, sin límite).
- Validación: solo documentación; sin código tocado. UTF-8 sin caracteres rotos.
- Pendiente: marcar en el issue #15 las casillas ya corregidas (H-1, H-2, H-3, H-6, H-7, #12).

---

## 2026-11-22 — Skill de principios de ingeniería y producto en el repositorio
Claude Code (Opus 5.5) · docs/skill-principios-eitox · 38c2dd9 + esta entrada
- Se añade `.claude/skills/eitox-engineering-product-principles/SKILL.md` (contenido sin cambios). Hasta ahora solo existía como `.skill` suelto en Descargas (9-nov) y ninguna sesión la cargaba. Forma parte de la consolidación del PC: nada de código ni de documentación del proyecto fuera del repositorio.
- En el mismo mantenimiento, fuera de git: se borraron las ramas locales `feat/sprays-editor-3-columnas` y `feat/sprays-motor-calidad` (fusionadas por #40 y #43; recuperables con `git fetch origin pull/40/head` y `pull/43/head`).
- Validación: `dotnet build` sin advertencias; `dotnet test` 534/534. Sin código tocado.
- Pendiente: decidir si las ramas remotas ya contenidas en `main` (`feat/eitox-beta`, `feat/mejoras-profesionales`, `feat/rediseno-eitox`, `fix/activar-mods-versus`, `feat/herramientas-autoexec`, `feat/sprays-capas-marcos`) se archivan como etiquetas `archivo/<rama>` y se borran.
