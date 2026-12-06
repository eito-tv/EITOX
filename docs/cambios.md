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

---

## 2026-11-13 — Auditoría, correcciones, rendimiento y concha renovada (entra en 0.6.0)
Claude Code (Fable 5.1) · feat/mejoras-profesionales · 80c28c6…86d2018 + cierre (tag de respaldo `pre-mejoras` = `main` 4c696ae, en origin)
- Fase 0/1: `docs/auditoria-2026-11-13.md` (inventario de 28 funciones, línea base medida, auditoría A1–A16/B/C/D/E) y `docs/plan-mejoras-2026-11-13.md` (plan aprobado con 7 decisiones).
- Correcciones (una por commit): finales de línea en las pruebas (3 fallos); errores no controlados capturados en arranque, `Dispatcher`, tareas y lanzamiento del juego, con registro de emergencia en `%TEMP%\EITOX-errores.log`; `settings.json` dañado se conserva como copia y no se sobrescribe; espacio en disco desconocido no bloquea; paquete activo dañado avisa una vez; reparación de visión de infectado con diario; cierres del juego solo de los últimos 30 días; comprobación de «juego cerrado» repetida tras tomar el bloqueo; «Vaciar papelera…» con confirmación y tamaño.
- Rendimiento: ReadyToRun en el publicado; escaneo en paralelo con caché idéntica; lista reconstruida una vez por recarga reutilizando elementos; miniaturas decodificadas en caché; progreso real al fusionar y verificar; registros de propiedad en caché; copia de VPK con búfer compartido (corrigió una regresión de 24→29 s); temporizadores de Glows y Mira solo con Herramientas visible.
- Interfaz: avisos no bloqueantes, tarjeta del juego con build y estado, «Jugar» siempre que el juego exista y esté cerrado, lateral plegable y modo compacto (<1300 px) con menú desplazable, ventana que recuerda su sitio, Diagnóstico con estado explícito, rutas con mayúsculas reales, Bahnschrift en títulos, biblioteca con cabecera de chips, filtros plegables, cajón de detalle y barra del paquete de una fila.
- Validación: 527/527 pruebas en la rama y 534/534 tras unir `main` (#47, #48); capturas de todas las páginas a 1440×900 y 1280×672; CLI `detect`/`diagnose`/`library` sobre la instalación real (lectura); activación de 80 mods en sandbox con el juego real intacto (SHA-256). Cifras antes/después en la sección 6 de la auditoría: arranque en frío del publicado 3,8→3,3 s; caliente y memoria sin cambio medible; activación ligada al disco (24–34 s, sin ganancia demostrable); CPU en reposo 0,05 s/8 s.
- Revisión de #49 (Juan): la versión vuelve a 0.6.0-beta.1 (el PR entra en el primer lanzamiento público, 0.6.0) y el CHANGELOG se funde en la sección 0.6.0; ReadyToRun y SatelliteResourceLanguages se quedan. `activar-en-sandbox.ps1` (P-5) se niega si el sandbox o los datos coinciden con el juego real, lo contienen o están dentro, exige la marca `.eitox-pruebas` de `preparar.ps1`, fija `EITOX_DATA` y solo borra con `-Rebuild` un sandbox con su propia marca (10 casos probados contra un juego falso). `main` unido en local con los 5 conflictos resueltos como pidió la revisión.
- Entrega: `EITOX.exe` en el Escritorio (0.6.0-beta.1) y `Desktop\EITOX_Builds\EITOX-0.6.0-beta.1`. Guiones de medición en `scripts/medicion/`.
- Pendiente: pruebas a mano en el juego real (crear paquete desde la app, vaciar papelera, acceso directo, recuperación), PR en github.com (gh sin sesión), E4 escalado 150 %, A16 código sin uso, E10 «Próximamente».

---

## 2026-11-13 — Endurecer la estable: E-9 a E-19 de la auditoría
Claude Code (Opus 5.5) para Juan · fix/endurecer-estable · 84c2683, 70af6d9, 8a367d1, 50a3693, 77df837, 0a18b30, 8f47217, c25dfc3 y este commit
- E-10: `eitox-estado.json` tolera `Applied: null`, JSON dañado (copia `.corrupt-<fecha>`, como #26) y errores de lectura.
- E-11: `ConfigManager` avisa a `AutoexecService` tras escribir (`AcceptOwnWrite`): equipar un spray ya no sale como «cambió fuera de EITOX»; un cambio externo anterior se sigue avisando. Los dos sistemas siguen separados.
- E-12: no se reproduce. `WithText` vuelve a unir el texto con el final de línea del autoexec antes de escribir; queda una prueba de regresión y el código no cambia.
- E-13: descarga del modelo de IA con tope (tamaño + 1 MiB), 30 s sin datos = error, botón «Cancelar» en el aviso de estado y SHA-256 al cargar (si no coincide, se borra el modelo descargado).
- E-14: pegar una imagen rechaza más de 48 Mpx antes de convertirla y muestra un error si no se puede leer.
- E-17: `EITOX_SCREENSHOT_TOOLS=apply` solo escribe con `EITOX_DATA`/`MODLOADER_DATA` y el juego de `L4D2_DIR`; si no, se niega y lo registra.
- E-19: comillas en la ruta de `explorer.exe` (Feedback, y las llamadas iguales de `Shell` y `GameViewModel`). Con espacios ya funcionaba; con una coma abría Documentos.
- E-9: el CLI abre la carpeta de datos con `migrate: false` (`diagnose`, `library`, `download`, `versus`); solo la app la traslada. `detect` no la abría.
- Validación: `dotnet test` 525/525 (7 pruebas nuevas). E-13, E-14, E-17 y E-19 están en `ModLoader.App`, que el proyecto de pruebas no referencia: se comprobaron con programas temporales (servidor HTTP local, portapapeles, tabla de variables de entorno) y con Explorer a mano. No se abrió la app para ver el botón «Cancelar».
- Pendiente: E-8 (descarga a un servicio) y E-18 (probar en partida), fuera de este PR.

---

## 2026-11-13 — Decisiones de la v0.6.0: ADR 0004, avisos y CHANGELOG
Claude Code (Opus 5.5) para Juan · docs/decisiones-v060 · 6f9a2d2, 5b00e0b, 800fdd9, 35dda53 y este commit
- ADR 0004 (Juan y Eito): Visión de infectado y el script de null movement se permiten (E-1, E-7). ADR 0001 solo recibe una nota con el enlace; `README.md` (principio 5) ajustado. La regla «nada que dé ventaja» de `AGENTES.md` y de la lista de «nunca» de `FLUJO_TRABAJO.md` remite ahora al ADR 0004 (`CLAUDE.md` no la menciona).
- Herramientas: «Algunos servidores o ligas pueden no permitirlo.» en la descripción de Visión de infectado y de null movement. Solo texto.
- E-15: CHANGELOG 0.6.0 con autoexec, capas e IA de sprays, Visión de infectado, migración de datos e instalador; sin «Brillo Neón». `app.manifest` toma la versión de `FileVersion` (`Directory.Build.props`) con el target `EitoxStampManifest`. D3 de `hallazgos.md`: 510 KB.
- GitHub: #17 y #18 al milestone v0.6.0 y al checklist #15; #12 cerrado (carpeta de datos y AppId nuevos aprobados) y marcado en #15.
- Validación: `dotnet build` de la app sin errores; la versión del manifest incrustado en `EITOX.exe` sale 0.6.0.1, y 9.8.7.6 al compilar con `-p:FileVersion=9.8.7.6`. No se abrió la app para ver los textos.
- Pendiente: E-3 (licencia) sin tocar; `docs-proyecto/LEEME.md` sigue nombrando `modloader-cli` y `ModLoader.iss` (resto de E-15); `docs-proyecto/MENSAJE_EQUIPO.md` sigue diciendo «funciones con ventaja» sin la excepción.

---

## 2026-11-13 — main en verde: pruebas del autoexec, kit de pruebas, créditos y regla de fusión
Claude Code (Opus 5.5) para Juan · fix/main-verde · 28add27, 22636c1, b8f5637 y este commit
- E-2 (auditoría del 2026-11-12, sin commitear): las 3 pruebas de `AutoexecTests.cs` que fallaban comparaban con `\n`, y el ejemplo sale en CRLF con `*.cs eol=crlf`. Prueba nueva `CrlfAutoexecKeepsCrlfAndOnlyTheManagedLineChanges`: con un autoexec CRLF, `AutoexecService` conserva CRLF, cambia solo la línea del módulo y apagar y encender el módulo deja el archivo idéntico. El código estaba bien; las pruebas comparan ahora con `ReplaceLineEndings`. No cambia código de producción ni `.gitattributes`.
- E-5: kit de pruebas (#35) con `EITOX.exe`, `eitox-cli.exe`, `EITOX_DATA` (la app la lee antes que `MODLOADER_DATA`; `preparar.ps1` fija las dos) y `installer/EITOX.iss`. `danar.ps1` se niega con `%LOCALAPPDATA%\EITOX` y con `%LOCALAPPDATA%\ModLoader`; la protección por archivo de marca no cambia.
- E-16: «Juan Manuel Velasco Duque» en `CREDITOS.md`, `Branding.cs` y `docs/beta/PRESENTACION_DISCORD.md`. La licencia queda pendiente de decidir con Eito.
- Regla nueva en `AGENTES.md`, `FLUJO_TRABAJO.md` y `CLAUDE.md`: antes de `gh pr merge`, `gh pr checks <N>`; si algo no está en verde, no se fusiona y se avisa (#45 entró con la CI en rojo).
- Validación: `dotnet test` antes, 3 fallidas de 517; después, 518/518. `preparar.ps1` y `danar.ps1` solo se comprobaron con el analizador de PowerShell (sin errores de sintaxis): no se ejecutaron, porque no había una copia sandbox del juego.
- Pendiente: el resto de la auditoría del 2026-11-12 (E-1 visión de infectado, E-3 licencia, E-4/E-8 alcance v0.7, E-6 #12…).
