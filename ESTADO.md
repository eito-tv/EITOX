# Estado de EITOX

*Actualizado: 2026-12-27*

## Última sesión
- **2026-12-28 — The Parish de entrada, fondo a elegir y «Pray for Death» en bucle** (rama `feat/refugio-animado`, PR 94 en borrador; DU33). `dotnet test` 800/800. Incluye `main` hasta el PR 95. Siguiente paso: que Eito lo pruebe en el juego real. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-28 — «Menú del juego», «Califica nuestra app» y saltar la intro** (rama `feat/refugio-animado`, PR 94 en borrador; DU29 a DU32): canción, sonidos e imagen al abrir propios; Sprays en tres pasos; «Jugar» cierra EITOX. `dotnet test` 793/793. Siguiente paso: que Eito lo pruebe en el juego real. Detalle en [docs/cambios.md](docs/cambios.md). Falta decidir si el repositorio se abre: siendo privado, nadie de fuera puede dar estrellas (DU32).
- **2026-12-28 · Segunda vuelta de «El Refugio»** (rama `feat/refugio-animado`, PR 94 en borrador): mapas en Inicio, Personalizar con tres vistas y editor del autoexec, Reparar sencillo. `dotnet test` 760/760. Siguiente paso: que Eito la pruebe y dé el OK para subirla; pendientes en [docs/cambios.md](docs/cambios.md).
- **2026-12-27 · El Refugio en pixel art, con sonidos y música del juego** (DU28, rama `feat/refugio-animado`, **PR en borrador**). Lleva dentro #90, #92 y #93. Puerta animada, «Tu equipo» en Inicio, escena propia en cada sección, textos cortos y «Reparar» en lugar de «Mantenimiento». Los sonidos y la música se leen del juego de cada jugador: no se incluye nada de Valve. A Eito le gusta y quiere seguir mejorándolo: **no se fusiona** hasta que lo apruebe, con la sesión de jugadores (DU19) y #35. `dotnet test` 681/681. **Sin probar:** el juego real abierto y la biblioteca real de Eito; los sonidos están medidos, no escuchados. Detalle en [docs/cambios.md](docs/cambios.md).
  - Siguiente paso: las mejoras que pida Eito, en esta misma rama, y la revisión de Juan, porque toca archivos suyos.
  - `EITOX.exe` del Escritorio de Eito es esta versión y `actualizar-escritorio.ps1` la respeta (cuarta línea de `escritorio-version.txt`). Para volver a `main`: `actualizar-escritorio.ps1 -Forzar`.
- **2026-12-27 · Inicio y nombres en español** (DU26, rama `fix/arreglos-inicio`, sobre #90): «Mis mods», «Sprays», «Mira» y «Comentarios»; Inicio sin «Próximamente» (cierra E10), con «Menú principal» y «Configuración»; sin el título repetido en la portada. `dotnet test` 605/605. Se fusiona después de #90. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-22 · Piel «El Refugio» en toda la app** (DU17, DU18, rama `feat/piel-refugio`, PR en borrador): todas las páginas y ventanas con la misma piel, licencias de las fuentes incluidas y sin código de medición. No se fusiona hasta que Eito apruebe; la sesión con jugadores (DU19) sigue pendiente. Falta el alto contraste (DU21). Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-27 · Sprays en dos clics** (#17, rama `feat/spray-rapido`): «Guardar y equipar» guarda el spray y lo deja puesto; sin nombre pone uno libre (DU27). Corregidos los nombres con acentos o reservados y un spray ajeno que iba a la papelera sin preguntar. `dotnet test` 622/622. Falta la revisión de Juan y verlo en una partida. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-27 · Cabos sueltos** (rama `fix/cabos-sueltos`): la CLI ya no se cae con un archivo abierto por otro programa, `SteamLocator` tolera un registro que no se puede leer, README corregido y ramas fusionadas archivadas (DU25). `dotnet test` 606/606. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-27 · Una sola copia de EITOX en el equipo de Eito** (fuera de git): `EITOX.exe` en el Escritorio, edición completa de `main` (0.6.0-beta.3, `8b45fd5`), que se renueva con `C:\Proyectos\EITOX\actualizar-escritorio.ps1`. Retiradas a la Papelera las compilaciones e instaladores anteriores y la beta.2 instalada; sin tocar los datos. `dotnet test` 605/605. Detalle en [docs/MOVES_LOG.md](docs/MOVES_LOG.md).
- **2026-12-22 · Kit de la sesión con jugadores al día** (DU19, rama `docs/kit-sesion`): `main` (la beta.3 publicada) y la piel sobre beta.3, las dos en edición Beta, con las 7 tareas ya posibles; el kit del día 16 tenía fallos y no debe usarse. En la piel, el botón de las tarjetas ya no sale cortado a 125 %. Falta reclutar de 3 a 5 jugadores. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-21 · Beta 0.6.0-beta.3 publicada para testers** (rama `chore/publicar-beta3`): Eito aprobó la versión, con Configuración (DU23) y los créditos (DU24, cerrada); lo comunicó Juan. Etiqueta `v0.6.0-beta.3` e instalador de la edición Beta en `..\_archive-ModLoader\2026-12-21_release-v0.6.0-beta.3\`. Falta entregarlo a los testers y probar «Jugar» con Steam real. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-17 · Versión 0.6.0-beta.3 para Eito** (rama `chore/version-beta3`): fusionados #83–#86; versión a beta.3 e instaladores Beta y Developer en `..\_archive-ModLoader\2026-12-17_v0.6.0-beta.3-para-eito\` para que Eito los revise. Sin publicar ni etiquetar hasta que la apruebe (DU23, DU24). Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-16 · Configuración, primera versión** (rama `feat/configuracion`, sobre `fix/barra-lateral`): página nueva al pie de la barra lateral con General (al pulsar «Jugar»), Juego (carpeta y detalles del Workshop), Carpetas (datos, respaldos, registros) y Accesibilidad (tamaño de la interfaz y animaciones). La Biblioteca y la barra plegada se recuerdan. Tema, colores y alto contraste esperan a K2. Falta que Eito lo revise (DU23 actualizada). Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-16 · Barra lateral: logo y botón de plegar** (rama `fix/barra-lateral`): con la barra plegada el logo se recortaba desde siempre; ahora cabe centrado. El botón de plegar estaba vacío: ahora muestra la flecha y «Plegar menú», y se oculta cuando la ventana es tan estrecha que la barra no se puede abrir. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-16 · Redes con ícono y color** (rama `feat/redes-iconos`): los enlaces a redes (Inicio, Eito, Feedback) muestran el ícono y el color de cada red. En la página de Eito el borde de cada tarjeta lleva ese color. Se añade el TikTok de Juan. Lo pidió Juan; falta que Eito lo vea, porque la página es suya (DU24). Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-16 · Narrador comprobado y piel al día** (rama `docs/narrador-oido`): Juan oyó con Narrador el aviso del paquete, así que el arreglo de los avisos queda comprobado. La rama `poc/refugio-minimalista` trae ya ese arreglo de `main`. Sigue pendiente revisar la piel en su monitor, con los efectos apagados y con alto contraste, y la sesión con jugadores. Detalle en [docs/auditorias/poc-biblioteca-2026-12-12.md](docs/auditorias/poc-biblioteca-2026-12-12.md).
- **2026-12-16 · Narrador anuncia los avisos** (rama `fix/narrador-avisos`): los avisos de abajo a la derecha se anuncian al aparecer; antes no los leía. Lo confirma `scripts/pruebas/escuchar-avisos.cs`, pero falta oírlo con Narrador encendido. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-16 · Prueba de concepto de la Biblioteca, jornada 4 de 4** (DU19, rama `poc/refugio-minimalista`, sin fusionar): Silkscreen ajustada al escalado (alternativa B), nítida a 125 %; a 100 % y 150 % está calculada, pero falta verla en un monitor real. La sesión con jugadores tiene el kit preparado en `..\_poc-sesion-jugadores\`; falta reclutar de 3 a 5 jugadores. Con ella y DU19 se decide si la piel sigue. Narrador sigue sin anunciar los avisos, también en `main`. Detalle en [docs/auditorias/poc-biblioteca-2026-12-12.md](docs/auditorias/poc-biblioteca-2026-12-12.md).
- **2026-12-16 · Prueba de concepto de la Biblioteca, jornada 3 de 4** (DU19, ramas `poc/*`, sin fusionar): comprobación de los criterios obligatorios de §4.7. Cumplen integridad, rendimiento, contraste, foco visible, nombres para Narrador (la piel corrige 7 botones sin nombre de `main`), 24×24 px y textos sin cortar. Falta: Silkscreen no sale nítida a 20 px ni a 125 % (hay que elegir alternativa, §4.6) y Narrador no anuncia los avisos (tampoco en `main`). Detalle en [docs/auditorias/poc-biblioteca-2026-12-12.md](docs/auditorias/poc-biblioteca-2026-12-12.md).
- **2026-12-15 · Carpeta de trabajo de Eito centralizada** (fuera de git; `Builds` e `Instaladores` se retiraron el 2026-12-27): repo en `C:\Proyectos\EITOX\repo`; compilaciones, instaladores y pruebas manuales en `C:\Proyectos\EITOX\Builds`, `Instaladores` y `Pruebas`. `dotnet test` 599/599 antes y después y `build.ps1` completo en verde. Detalle en [docs/MOVES_LOG.md](docs/MOVES_LOG.md).
- **2026-12-12 · Prueba de concepto de la Biblioteca, jornada 2 de 4** (DU19, rama `poc/refugio-minimalista`, sin fusionar): piel «El Refugio — Minimalismo temático» en la Biblioteca y la barra lateral. Medida alternando con `main` en la misma sesión, no empeora CPU, memoria ni búsqueda (criterio §4.7.2 cumplido). Las mejoras contables de §4.7 se cumplen salvo la barra de progreso, aún cian. Método corregido: comparar sesiones distintas no vale (deriva del PC). Detalle y pendientes de la jornada 3 en [docs/auditorias/poc-biblioteca-2026-12-12.md](docs/auditorias/poc-biblioteca-2026-12-12.md).
- **2026-12-12 · Prueba de concepto de la Biblioteca, jornada 1 de 4** (DU19, rama `poc/medicion`, sin fusionar): medición reproducible de `main` con 100, 500 y 1 000 addons generados. Hallazgo: la cuadrícula no se virtualiza y la memoria crece con la biblioteca (862 MB al abrir la Biblioteca con 1 000 addons). Resultados en [docs/auditorias/poc-biblioteca-2026-12-12.md](docs/auditorias/poc-biblioteca-2026-12-12.md).
- **2026-12-12 · Créditos con fichas del equipo** (#76, fusionado por Juan): Eito como creador y autor original y Juan como codesarrollador, en la tarjeta «Créditos» de Feedback y al pie de la página «Eito». DU24 sigue abierta hasta que conste la aprobación de Eito. No están en el instalador de 0.6.0-beta.2. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-12 · Beta 0.6.0-beta.2 publicada para testers** (#77): instalador de la edición Beta desde `main` (con DU20), etiqueta `v0.6.0-beta.2` y copia en `..\_archive-ModLoader\`. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-10 · Versión 0.6.0-beta.2** (rama `chore/version-beta2`): sube la versión para distinguir el instalador nuevo (con DU20) del de beta.1. Sin cambios de código. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-10 · Accesibilidad de la beta (DU20)** (#74): foco visible con teclado en toda la app y textos cortados de Herramientas, Biblioteca y Sprays. Juan recorrió la app con Tab en la compilación nueva. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-10 · Decisiones de la 0.7 anotadas** (#72, solo documentos): DU17 a DU21 cerradas en [DUDAS.md](DUDAS.md) con lo que Eito respondió en #67, y DU23 nueva (sección «Configuración» con accesibilidad, arriba de «Eito»).
- **2026-12-10 · PR revisados por Juan** (#69, #70 y #71, y la prueba intermitente de P-7): #69, #70 y #71 fusionados; la prueba de #69 que fallaba a veces en la CI queda estable (misma hora en las dos escrituras). Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-10 · Un solo límite del paquete Versus** (#70, N-1 y #11): los dos umbrales viven solo en `VersusPlan` (aviso desde 2 GB, bloqueo por encima de 4 GB); la interfaz, el acceso directo y el CLI los leen de ahí y desaparece el 2,5 GB. Revisada por Juan y fusionada. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-10 · CRC-32 acelerado** (#71): `System.IO.Hashing` en `Crc32`; al crear el paquete, la CPU baja de unos 7 s a unos 2,6 s con 1,5 GB y el pak sale idéntico. Medición repetible en `scripts/medicion/medir-paquete.cs`. Revisada por Juan el 2026-12-10. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-10 · Revisión de Juan a #49** (#68 y #69): P-3, P-4 y P-8 en #68, de riesgo bajo; P-6 (confirmado) y P-7 en #69, de riesgo alto, revisados por Juan y fusionados. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-06 · Auditoría de interfaz y propuesta para la 0.7** (rama `docs/propuesta-ui-refugio-minimalista`, solo documentos): [docs/auditorias/auditoria-ui-2026-12-06.md](docs/auditorias/auditoria-ui-2026-12-06.md). Recomienda «El Refugio — Minimalismo temático» (revisión de DU6 y DU10) y define una prueba de concepto en WPF con criterios de aceptación. Esperan a Eito: DU17 a DU21. Nueva regla en `AGENTS.md`: prioridades de diseño (DU22). La beta 0.6.0 no cambia.
- **2026-12-06 · Coherencia de marca y documentos** (rama `fix/coherencia-marca-y-docs`): README, `docs/equipo/LEEME.md` y `docs/hallazgos.md` al día con el código; textos visibles con EITOX donde no son identificadores guardados en disco; el prefijo `ModLoader:` del bloque del spray se queda a propósito (prueba nueva); bitácora con solo las dos últimas semanas. Detalle en [docs/cambios.md](docs/cambios.md).
- **2026-12-06 · Auditoría del 2026-11-12 en el repositorio** (#65): pasa a [docs/auditorias/auditoria-2026-11-12.md](docs/auditorias/auditoria-2026-11-12.md).
- **2026-12-06 · Estructura final de documentos** (#64): `docs-proyecto/` pasa a [docs/equipo/](docs/equipo/), `AGENTES.md` pasa a [AGENTS.md](AGENTS.md) (único contexto) y `docs/banner-propuestas/` a `docs/planes/`. Registro en [docs/MOVES_LOG.md](docs/MOVES_LOG.md).
- **2026-12-06 · `main` traído a #53** (Claude Code para Juan): conflictos resueltos (`CONTEXTO_PARA_CLAUDE.md` sigue archivado; esta sección junta las dos versiones). La CI corre ya las pruebas en todos los PR: #63.
- **2026-11-26 · Fallos visibles antes de la beta** (#56): Inicio y ModLoader cuentan igual los mods que funcionan en Versus (`ModPresentation.WorksInVersus`, con prueba); nombres completos en Glows y notas de los módulos a todo el ancho; textos que prometían guardar solo el paquete corregidos. El indicador FPS / GPU / CPU no es de EITOX: es la capa de estadísticas de la NVIDIA App (Alt+R).
- **2026-11-26 · Decisiones del issue #15** (#55): DU11 a DU15 cerradas y DU16 abierta (Juan) en [DUDAS.md](DUDAS.md); redes de Eito en `Branding.cs` y donaciones en pausa; «Cambiar modo de carga…» oculto en los paquetes Versus; nota en el ADR 0001.
- **2026-11-26 · Plan del rediseño «El Refugio» (0.7)** (#54): decisiones de diseño de la 0.7 en [docs/planes/rediseno-refugio-0.7.md](docs/planes/rediseno-refugio-0.7.md) y DU5 a DU10 en [DUDAS.md](DUDAS.md). Licencias de las fuentes y contraste de la paleta comprobados. Solo documentos.
- **2026-11-26 · Reorganización de la carpeta** (#53, rama `docs/reorganizar-carpeta`): un solo documento de contexto (`AGENTES.md`, hoy [AGENTS.md](AGENTS.md)) con `CLAUDE.md` y `AGENTS.md` como entradas cortas; `docs/` agrupado en `auditorias/`, `planes/` y `referencia/`; bitácora dividida por mes ([docs/cambios/](docs/cambios/)); buzón del chat de planeación en `docs/equipo/chat/` con su [guía](docs/equipo/PARA_CHAT_FLUJO.md); `_archive` fuera del repositorio (`..\_archive-ModLoader\`). Sin cambios de código.
- **Cola vacía:** #53, #63, #54, #55, #56, #59, #64 y #65 están en `main` (2026-12-06).

## Menú principal (en `main`, falta probar en el juego)
Comprobado el 2026-12-27 en un juego de prueba, con el video ya convertido: sin franja a 1920x1088, tramo exacto de 10 s de un video de 1 minuto y los cinco archivos del menú solo con los fondos elegidos. Falta verlo dentro del juego:
- Fondos: imagen (#57) y video (#58); Eito los probó en el juego el 2026-11-27.
- Editor con vista previa y sin franja verde (#60): **falta que Eito confirme en el juego** (sin franja con 1920x1088 y el brillo de la carta de grises).
- Hasta 5 fondos y tramo exacto del video (#61): **falta que Eito lo pruebe en el juego** (un tramo de un video de 1 minuto y que solo salgan sus fondos).
- Íconos de los modos (#62), addon propio `addons\eitox_menu_iconos.vpk` que la biblioteca no lista: **falta que Eito lo vea en el juego.**

## Versión
- En `main`: **0.6.0-beta.3** (beta.2 más créditos, Narrador, redes, barra lateral y Configuración: #76 y #82–#86), con la auditoría, las correcciones, el rendimiento y la concha renovada ya integrados (#49, #48, #47, #50). Respaldo previo a esa tanda: tag `pre-mejoras` (= `4c696ae`). Detalle en [docs/auditorias/auditoria-2026-11-13.md §6](docs/auditorias/auditoria-2026-11-13.md) y [docs/planes/plan-mejoras-2026-11-13.md](docs/planes/plan-mejoras-2026-11-13.md).
- `dotnet test`: 681/681 (2026-12-27, rama `feat/refugio-animado`).
- Publicada (instalador entregado a usuarios): **0.6.0-beta.3** (2026-12-21, beta para testers), etiqueta `v0.6.0-beta.3`. Instalador y su SHA-256 en `..\_archive-ModLoader\2026-12-21_release-v0.6.0-beta.3\`. Para volver atrás: 0.6.0-beta.2, en `..\_archive-ModLoader\2026-12-12_release-v0.6.0-beta.2\`.
- Ramas: en GitHub quedan `main`, `feat/piel-refugio` (#90), `poc/medicion` y `poc/refugio-minimalista` (2026-12-27), más las de los PR que se abran. Las ya fusionadas se guardaron como etiquetas `archivo/<rama>` antes de borrarlas (`git checkout -b <rama> archivo/<rama>` las recupera); `fix/activar-mods-versus` se borró sin etiqueta porque ya está dentro de `main`.

## Issue #15 — checklist de la v0.6.0
- **Abiertas:** #13 (F-6, rutas y secretos en el historial), #17 (Sprays: de imagen a spray en 2 clics; hecho en `feat/spray-rapido`, falta verlo en una partida), #18 (constructor de autoexec) y #35 (pruebas manuales antes del release).
- **Cerradas:** #6 (H-3), #7 (H-1), #8 (H-2), #9 (H-6), #10 (H-7), #11 (N-1, límite del paquete Versus, en #70), #12 (H-14, carpeta de datos), #14 (F-8), #16 (limpieza de la interfaz) y #26.

## Siguiente paso: cerrar la v0.6.0
Checklist en el issue #15 (estado arriba).

**Pruebas a mano en el juego real** (#35, [auditoría §6.3](docs/auditorias/auditoria-2026-11-13.md)):
- Crear y actualizar un paquete desde la app, con la barra de progreso.
- «Vaciar papelera» (2,0 GB en el PC de Eito).
- Acceso directo de escritorio de un paquete.
- Recuperación de una operación interrumpida.

**Decisiones de Eito** (comentario del issue #15):
- ~~#11 (N-1)~~: decidido (Eito, 2026-11-26): aviso desde 2 GB y bloqueo por encima de 4 GB, aplicado en #70. Falta la prueba de unos 3 GB en el juego (#35).
- ~~`l4d2-banner.jpg`~~: resuelto en #52 (DU11, fusionado). Banner propio en pixel art (`banner-eitox.png`, propuesta C «Muro EITOX»). El JPG sigue en el historial (#13).
- ~~Redes sociales y donación~~: redes en `Branding.cs` y donaciones en pausa (DU12 y DU13).
- ~~Paquetes › «Cambiar modo de carga…»~~ (#16 fila 13): oculta en los paquetes Versus (DU14).
- ~~Herramientas › Mira y Cámara~~ (#16 filas 15 y 16): se muestran; comprobación en servidor oficial en #35 (DU15).
- Revisión en dos niveles (DU16): abierta, la responde Juan.

**Publicación:**
- #13 (F-6): rutas personales y secretos en el historial antes de hacer público el repositorio.
- Revisión de Juan a #49: P-3, P-4 y P-8 en #68; P-6 y P-7 en #69 (revisión de Juan).

## Pendientes fuera de la v0.6.0
- Rediseño «El Refugio» (0.7): se construye después de publicar la beta 0.6.0, con un encargo por pantalla. Plan: [docs/planes/rediseno-refugio-0.7.md](docs/planes/rediseno-refugio-0.7.md). Dirección «Minimalismo temático» aceptada (DU17 a DU21, 2026-12-10; [auditoría de interfaz](docs/auditorias/auditoria-ui-2026-12-06.md)); sección «Configuración» con accesibilidad (DU23).
- Paquete instalado sin guardar: desde `99feca5` (2026-11-03) «Crear paquete» en ModLoader ya no lo guarda en Paquetes (se quitó a propósito; ver F-8 en la auditoría del 2026-11-03). Hoy se guarda con «Guardar el paquete instalado». Meta 0.7: el paquete instalado siempre está guardado (DU9). Volver a guardarlo solo escribe en Modpacks: PR aparte con revisión de Juan.
- Fondos del menú fuera de la regla de escritura: `MenuBackgroundService` escribe en `left4dead2\media` con su propio mecanismo (copias `.staged`/`.previous` y `BackupStore`), no con `TransactionJournal`, y AGENTS.md y el ADR 0002 dicen que solo `Install`, `Config` y `Sprays` escriben en el juego, siempre por el diario. Decidir si se amplía la regla (con el porqué) o se pasa al diario. Responsables: Eito y Juan.
- Bug #38: Diagnóstico no avisa de un paquete montado con mods que ya no están en la biblioteca.
- E4 (escalado al 150 %), A16 (`GetPreviewAsync` y `DependencyResolver` sin uso), C1 (tamaño de `SprayCreatorViewModel`): [auditoría §6.3](docs/auditorias/auditoria-2026-11-13.md).
- E-8 (descarga del modelo a un servicio) y E-18 (probar en partida), de #48.
- Detección de mods locales (§5.4 del `CONTEXTO_PARA_CLAUDE.md` ya archivado): las carpetas dentro de `addons\` y los VPK renombrados (`.vpk.disabled`) no entran en la biblioteca, solo salen como aviso, y `LocalResourceClassifier` es estricto a propósito. Ampliarlo requiere evidencia de que el juego los carga.
- Mejoras abiertas: #19 perfiles de juego, #21 guardado manual de paquetes, #22 disposición de Herramientas.
- Fallos y parciales de la auditoría: [docs/auditorias/auditoria-2026-11-01.md](docs/auditorias/auditoria-2026-11-01.md).
- Desconocidos técnicos que requieren partida en línea (D1/D2, D3, D5, D6): [docs/hallazgos.md](docs/hallazgos.md).
- Funciones 🟡 y ⏸ frente a la referencia: [docs/paridad.md](docs/paridad.md).
- Decisiones del equipo: [DUDAS.md](DUDAS.md).

## Hallazgos abiertos
Los corregidos y obsoletos están en [docs/auditorias/hallazgos-corregidos.md](docs/auditorias/hallazgos-corregidos.md). Detalle en [docs/auditorias/auditoria-2026-11-01-b.md](docs/auditorias/auditoria-2026-11-01-b.md) (H-*) y [docs/auditorias/auditoria-2026-11-03.md](docs/auditorias/auditoria-2026-11-03.md) (N-*).

| Id | Hallazgo | Archivo |
|---|---|---|
| H-4 | Registro de propiedad fuera de la transacción (issue #31) | `src/ModLoader.Install/InstallEngine.cs` |
| H-5 | Importar `.mlpack` con nombres duplicados deja huérfanos | `src/ModLoader.Modpacks/PackArchive.cs` |
| H-8 | Papelera sin límite. Parcial (#49, C11): muestra su tamaño y se vacía con confirmación; sin borrado automático a propósito | `TrashBin.cs` |
| H-9 | Restos `.part` y caché de vistas previas | `WorkshopDownloader.cs`, `WorkshopClient.cs` |
| H-14 | Marca mezclada EITOX / ModLoader | instalador, `AppId`, mutex, `Product`, README |
| N-6 | La barra de peso suma lo que no entrará en el paquete | `LibraryViewModel.cs` |
