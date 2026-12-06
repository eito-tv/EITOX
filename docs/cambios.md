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

---

## 2026-12-06 — La CI corre las pruebas en todos los PR
Claude Code (Opus 5.5) para Juan · fix/ci-todos-los-pr · 1 commit
- `ci.yml` solo se disparaba con `pull_request` a `main`: los PR apilados (#54, #55, #56, con base en otra rama) solo tenían el check de autoría, y `gh pr checks` salía en verde sin pruebas. Se quita el filtro de rama de `pull_request`; `push` sigue limitado a `main`.
- Validación: el propio PR debe mostrar el check `test`; #54–#56 lo tendrán al fusionarse esto y entrar en su cadena.
- Pendiente: nada.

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

## 2026-11-13 — Decisiones de la v0.6.0: ADR 0004, avisos y CHANGELOG
Claude Code (Opus 5.5) para Juan · docs/decisiones-v060 · 6f9a2d2, 5b00e0b, 800fdd9, 35dda53 y este commit
- ADR 0004 (Juan y Eito): Visión de infectado y el script de null movement se permiten (E-1, E-7). ADR 0001 solo recibe una nota con el enlace; `README.md` (principio 5) ajustado. La regla «nada que dé ventaja» de `AGENTES.md` y de la lista de «nunca» de `FLUJO_TRABAJO.md` remite ahora al ADR 0004 (`CLAUDE.md` no la menciona).
- Herramientas: «Algunos servidores o ligas pueden no permitirlo.» en la descripción de Visión de infectado y de null movement. Solo texto.
- E-15: CHANGELOG 0.6.0 con autoexec, capas e IA de sprays, Visión de infectado, migración de datos e instalador; sin «Brillo Neón». `app.manifest` toma la versión de `FileVersion` (`Directory.Build.props`) con el target `EitoxStampManifest`. D3 de `hallazgos.md`: 510 KB.
- GitHub: #17 y #18 al milestone v0.6.0 y al checklist #15; #12 cerrado (carpeta de datos y AppId nuevos aprobados) y marcado en #15.
- Validación: `dotnet build` de la app sin errores; la versión del manifest incrustado en `EITOX.exe` sale 0.6.0.1, y 9.8.7.6 al compilar con `-p:FileVersion=9.8.7.6`. No se abrió la app para ver los textos.
- Pendiente: E-3 (licencia) sin tocar; `docs-proyecto/LEEME.md` sigue nombrando `modloader-cli` y `ModLoader.iss` (resto de E-15); `docs-proyecto/MENSAJE_EQUIPO.md` sigue diciendo «funciones con ventaja» sin la excepción.

## 2026-11-13 — main en verde: pruebas del autoexec, kit de pruebas, créditos y regla de fusión
Claude Code (Opus 5.5) para Juan · fix/main-verde · 28add27, 22636c1, b8f5637 y este commit
- E-2 (auditoría del 2026-11-12, sin commitear): las 3 pruebas de `AutoexecTests.cs` que fallaban comparaban con `\n`, y el ejemplo sale en CRLF con `*.cs eol=crlf`. Prueba nueva `CrlfAutoexecKeepsCrlfAndOnlyTheManagedLineChanges`: con un autoexec CRLF, `AutoexecService` conserva CRLF, cambia solo la línea del módulo y apagar y encender el módulo deja el archivo idéntico. El código estaba bien; las pruebas comparan ahora con `ReplaceLineEndings`. No cambia código de producción ni `.gitattributes`.
- E-5: kit de pruebas (#35) con `EITOX.exe`, `eitox-cli.exe`, `EITOX_DATA` (la app la lee antes que `MODLOADER_DATA`; `preparar.ps1` fija las dos) y `installer/EITOX.iss`. `danar.ps1` se niega con `%LOCALAPPDATA%\EITOX` y con `%LOCALAPPDATA%\ModLoader`; la protección por archivo de marca no cambia.
- E-16: «Juan Manuel Velasco Duque» en `CREDITOS.md`, `Branding.cs` y `docs/beta/PRESENTACION_DISCORD.md`. La licencia queda pendiente de decidir con Eito.
- Regla nueva en `AGENTES.md`, `FLUJO_TRABAJO.md` y `CLAUDE.md`: antes de `gh pr merge`, `gh pr checks <N>`; si algo no está en verde, no se fusiona y se avisa (#45 entró con la CI en rojo).
- Validación: `dotnet test` antes, 3 fallidas de 517; después, 518/518. `preparar.ps1` y `danar.ps1` solo se comprobaron con el analizador de PowerShell (sin errores de sintaxis): no se ejecutaron, porque no había una copia sandbox del juego.
- Pendiente: el resto de la auditoría del 2026-11-12 (E-1 visión de infectado, E-3 licencia, E-4/E-8 alcance v0.7, E-6 #12…).

## 2026-11-08 — EITOX 0.6.0-beta.1: identidad EITOX, modo Beta, instalador y migración de datos
Claude Code (Opus 5.5) · feat/eitox-beta · sin commit todavía
- Identidad: `EITOX.exe` y `eitox-cli.exe`, producto EITOX, versión 0.6.0-beta.1 (propiedades de Windows 0.6.0.1), icono `assets/eitox.ico` del logo, mutex `Local\EITOX.SingleInstance`, textos de error y diagnóstico con EITOX, User-Agent sin enlace al repositorio. Se mantienen a propósito los identificadores internos ya escritos en las instalaciones de los usuarios: namespaces y proyectos `ModLoader.*`, marcador `// ModLoader` de gameinfo.txt, bloque `ModLoader:spray` del autoexec, `modloader.json` de los `.mlpack`, `ModLoader - mods incluidos.txt`. «ModLoader» sigue siendo el nombre del módulo de mods.
- Datos: `%LOCALAPPDATA%\EITOX` (`EITOX_DATA`; `MODLOADER_DATA` sigue valiendo). `DataFolderMigration` renombra una vez `%LOCALAPPDATA%\ModLoader` (sin copiar: 2,1 GB en el PC del dueño), escribe `config/migracion-desde-modloader.json` y lo anota en el registro; si EITOX ya tiene datos no toca la antigua; si está en uso la usa tal cual y reintenta.
- Beta/Full con una sola base: `-p:EitoxEdition=Beta|Full` → `AppEdition`. La Beta oculta Actividad, las tarjetas «Próximamente», «Descargar del Workshop» y los «Detalles técnicos» de sprays; muestra la insignia BETA y una bienvenida una vez por versión. Las dos tienen la nueva página «Feedback» (reporte copiable o guardado, abrir registros, créditos). La Full se identifica como «· Developer».
- Instalador `installer/EITOX.iss`: Inno Setup en modo oscuro con imágenes propias, AppId nuevo, quita en silencio una instalación «ModLoader» anterior (sus datos se conservan), accesos de Escritorio y Menú Inicio, solo los archivos necesarios, licencias y avisos. Al desinstalar pregunta si borrar los datos de EITOX (y la carpeta de extracción `%TEMP%\.net\EITOX`). `build.ps1` genera la Beta por defecto y deja preparada la firma (`-Sign`).
- Documentación: `LICENSE.txt` (borrador para revisar), `THIRD-PARTY-NOTICES.md`, `CREDITOS.md`, carpeta `licenses/` (licencias y avisos de .NET, WPF, CommunityToolkit.Mvvm y ONNX Runtime), `docs/beta/` (guía de testers, distribución y borrador para Discord).
- Validación: 517/517 pruebas (7 nuevas de migración). Migración sobre una copia de los datos reales (167 archivos) y la app abierta sobre ella, con el modelo de IA cargado desde la carpeta migrada. En este PC: instalar el `ModLoader-Setup-0.6.0` antiguo, instalar EITOX encima (quitó el antiguo, datos intactos), abrir desde el acceso de Escritorio y del Menú Inicio, reinstalar encima, desinstalar (programa, accesos, registro y datos borrados; `%LOCALAPPDATA%\ModLoader` intacto). CLI `detect` y `diagnose`.
- Pendiente: decidir el banner `l4d2-banner.jpg` (parece arte de Valve); canal de feedback (`Branding.FeedbackUrl`); firma de código; probar en un Windows limpio; los accesos directos de paquetes creados con versiones anteriores apuntan a `ModLoader.exe` y dejan de funcionar al actualizar.

## 2026-11-08 — Sprays: «Fondo» plano detrás de la imagen
Claude Code (Opus 5.5) · feat/herramientas-autoexec (mismo árbol que Herramientas) · sin commit todavía
- Barra de herramientas: grupo «Fondo» con Transparente · Blanco · Negro · Elegir color (14 colores, franja para tocar cualquier color y #RRGGBB). «Elegir color» aplica al momento el último color propio. Solo se habilita cuando la imagen tiene partes transparentes (tras «Eliminar fondo», un PNG transparente o una imagen que no cubre el lienzo) y sigue disponible mientras haya un color puesto.
- Es una capa de composición, no una edición: `Compose` dibuja la imagen sobre `ImageOps.OnBackground` (color sólido, sin degradados ni efectos) y después marco y texto. La imagen recortada y su transparencia no cambian, así que cambiar de color o volver a transparente no reprocesa ni degrada nada. Vale para Estático, GIF/Animado (todos los fotogramas) y Lenticular (todas las distancias).
- Con fondo el spray es opaco y usa DXT1: mitad de peso que DXT5, así cabe más resolución dentro de los 510 KB (ejemplo de prueba: 171 KB frente a 341 KB). Límite, optimización y VTF/VMT sin cambios.
- Va en el deshacer y en los borradores; «Restaurar», «Deshacer todos los cambios» y un spray nuevo lo quitan.
- Validación: 510/510 pruebas (nueva: el fondo rellena lo transparente, mezcla el borde suave, no toca la imagen y no se degrada al cambiarlo varias veces). Capturas (`EITOX_SCREENSHOT_SPRAY` + `EITOX_SCREENSHOT_SPRAY_ONLY=1`): deshabilitado antes de quitar el fondo, rosa, negro y vuelta a transparente.
- Pendiente: probar a mano la franja de color y guardar un spray con fondo en el juego.

## 2026-11-08 — Herramientas: constructor visual del autoexec
Claude Code (Opus 5.5) · feat/herramientas-autoexec · sin commit todavía
- Herramientas pasa a ser una sola pantalla: módulos a la izquierda (interruptor, estado, expandir), tarjetas con vista previa en el centro y el `autoexec.cfg` real a la derecha con las líneas del módulo seleccionado resaltadas. Fuera las pestañas Autoexec/Mira/Cámara/Visual (la cámara en tercera persona es ahora una acción de Binds).
- Módulos: Glows, Crosshair, LERP/Red, Binds, FPS, Controles (null movement + ratón), Imagen, Audio y Visión de infectado (archivos del juego, no autoexec). Borrador con vista previa inmediata; nada se escribe hasta «Aplicar <módulo>»; «Cancelar cambios» y «Valores del juego».
- Motor nuevo en `ModLoader.Config/Autoexec`: lee el autoexec existente, reconoce sus comandos y los asocia a módulos; cambia valores en su sitio, añade lo que falta en un bloque `EITOX:<módulo>`, conserva comandos desconocidos, comentarios, codificación y saltos de línea; desactivar comenta (`//EITOX-OFF`) y activar devuelve el texto idéntico. Copia verificada antes de cada escritura (journal), lista de copias y «volver al último autoexec de EITOX». Edición a mano con aviso, importación con análisis previo (reconocido, conflictos, comandos desconocidos) y elegir combinar o reemplazar.
- Comandos verificados en client.dll/engine.dll (H22, `docs/herramientas-autoexec.md`): la mira de L4D2 no tiene tamaño, separación ni estilo; `cl_glow_brightness`/`cl_glow_blur_scale` son CHEAT (no hay «intensidad» de glow); el autoexec real del dueño tiene 8 líneas que el juego no reconoce (`cl_glow_survivor_colorblind_*`, `joystick_force_disabled`, `r_particle_per_second`, `cl_autowepswitch`, `cl_disablefreezecam`, `mat_autoexposure_speed`): EITOX las marca y no las toca.
- Diagnóstico: la visión de infectado renombrada pasa a ser información (ya no «ventaja injusta») y remite a Herramientas.
- Validación: 509/509 pruebas (62 de Config, nuevas: sintaxis, documento, módulos, servicio, importación, visión de infectado; autoexec de muestra real recortado). Lectura del autoexec real en solo lectura: idéntico byte a byte al volver a serializar. Juego sandbox con copia del autoexec real: aplicar Crosshair/Glows/Binds cambia solo esas líneas, desactivar/activar Crosshair vuelve al texto exacto; capturas `EITOX_SCREENSHOT_TOOLS=apply`.
- Pendiente: probar a mano con el ratón (selector de color, captura de teclas) y en partida (D5). Las ventanas emergentes (Restaurar, colores) no salen en las capturas automáticas.

## 2026-11-08 — Sprays: eliminación de fondo con IA local (segmentación de personajes)
Claude Code (Opus 5.5) · feat/sprays-capas-marcos · sin commit todavía
- Antes: ninguna librería ni modelo, solo colores (los del borde, crecimiento hacia dentro y borde refinado). No sabe qué es un personaje: pelo del color del fondo (negro sobre negro, mechones finos, castaño oscuro sobre fondo oscuro) se iba con el fondo, y los fondos recargados no se podían quitar.
- Ahora, «anime-segmentation» de SkyTNT (ISNet, Apache-2.0, entrenado para personajes anime) con ONNX Runtime 1.31.1 (MIT) en la app (`SubjectSegmenter`). La CLI y la biblioteca de sprays no ganan dependencias. Entrada RGB 0–1 en 1024×1024 con relleno negro, salida 0–1 escalada al tamaño de la imagen.
- Distribución: el modelo (176 MB) se descarga la primera vez que se pulsa «Eliminar fondo», con permiso del usuario, desde una revisión fija de Hugging Face, y se comprueban tamaño y SHA-256 antes de instalarlo en `storage/models`. Las imágenes nunca salen del PC. Sin permiso o sin internet se usa el método por colores, como antes.
- Combinación conservadora (`BackgroundRemover.Remove(frames, subject)`):
  - Fondo plano: un píxel se queda si cualquiera de los dos métodos lo conserva. Los colores dan el borde limpio y la IA rescata el pelo.
  - Fondo recargado: decide la máscara, con una lectura generosa (desde 0,05 cuenta y desde 0,55 es sujeto) para que las puntas del pelo queden suaves y no cortadas.
  - Una máscara que no encuentra sujeto, lo abarca todo o se queda muy por debajo de lo que el método por colores ve como figura (un animal, un objeto, un meme) se descarta y se usa solo el resultado por colores.
  - Sin erosión ni umbral duro. Un PNG ya transparente no se toca.
- Validación: 470/470 pruebas. Las nuevas usan máscaras simuladas: pelo negro sobre negro rescatado y con punta suave, fondo de ruido resuelto por la máscara, máscara que no ve el sujeto ignorada, PNG transparente intacto. Comparativa con imágenes reales (personajes sobre blanco, negro, verde y claro; pelo largo y oscuro; fondo con explosión; meme con animal; tipografía; PNG transparente): la IA conserva todo el pelo donde los colores cortaban mechones y quita fondos complejos. Interfaz fuera de pantalla: rechazar la descarga, con el modelo instalado (unos 3,5 s), «Restaurar» exacto, spray guardado a 720×720 en 518 480 B con transparencia, GIF y PNG transparente. Descarga real de 176 MB con huella comprobada y carga del modelo desde un `.exe` de archivo único.
- Pendiente: probar a mano. En un GIF, la IA tarda unos 2 s por fotograma. Personajes pequeños sobre fondos muy recargados pueden caer en el resultado por colores (queda fondo, el personaje no se toca).

## 2026-11-08 — Sprays: marco pegado al borde, texto con color y tamaño, capas con orden y visibilidad, fondo más conservador
Claude Code (Opus 5.5) · feat/sprays-capas-marcos · sin commit todavía
- Marco: el dibujo tenía el margen blanco de las imágenes de referencia (4,7 %) y quedaba un hueco hasta el borde. Ahora la banda (4 % del lado) empieza en el borde: en el lienzo y en el VTF exportado el píxel 0 es del marco. Sigue siendo capa propia y se puede mover o escalar un poco.
- Texto: panel «Texto» al seleccionarlo (contenido con Enter, tamaño −/+, diez colores y «Otro» con #RRGGBB). El contorno contrasta solo (oscuro en colores claros, claro en oscuros). El botón «Texto» con un texto ya puesto lo selecciona en vez de crear otro.
- Capas: ojo para ocultar o mostrar marco y texto (oculto no se guarda en el spray), ↑/↓ para poner el texto encima o debajo del marco, fila seleccionada resaltada; la pulsación en el lienzo respeta ese orden y no coge capas ocultas.
- Eliminación de fondo, más conservadora: fondo plano (85 % del borde de un color) con tolerancia completa y degradados; fondo recargado con tolerancia más estricta y sin degradados. El fondo solo avanza por zonas de al menos 5 px de ancho y luego recoge la franja junto a las líneas (no se cuela por huecos de 1–4 px del contorno hacia ropa o pelo del mismo color). Si el resultado se comería al personaje, se intenta en estricto y, si no, no se quita nada y se avisa.
- Lenticular revisado de nuevo: sin cambios (el mip 1 mide por fuerza la mitad del 0 y el mip 0 a 1024 no cabe en 510 KB).
- Sin cambios: optimización, límite de 510 KB, VTF/VMT, GIF, línea de tiempo, instalación y Mis Sprays.
- Validación: 466/466 pruebas (nuevas: hueco en el contorno con chaqueta blanca, seguro que no se come al personaje; marcos actualizados). Arnés de interfaz: texto (contenido, tamaño, color de la lista, color propio, color inválido), orden y visibilidad, marco pegado al borde en pantalla y en el VTF exportado, foto + marco + texto a 720×720 en 518 480 B, Lenticular con marco, «Nuevo» tras GIF/Lenticular, y fondo con anime sobre verde, anime sobre blanco, logotipo y foto real.
- Pendiente: probar a mano y en partida. En fotos con fondo oscuro el recorte ahora deja parte del fondo (prioridad: no dañar al personaje).

## 2026-11-07 — Sprays: capas (Imagen, Marco, Texto), marcos RGB, «Deshacer todos los cambios» y fondo para personajes
Claude Code (Opus 5.5) · feat/sprays-capas-marcos (sobre feat/sprays-motor-calidad) · sin commit todavía
- Capas: el marco y el texto son capas propias (`SprayOverlay`) sobre la imagen. Se seleccionan desde «Capas» o pulsando encima (texto, banda del marco, imagen); se mueven y escalan con los mismos tiradores; Supr o ✕ quita solo esa capa; ✎ cambia el texto. Van en el deshacer y en los borradores, y se dibujan en todos los fotogramas y distancias al exportar (`Compose`). El texto ya no va pegado a la imagen (se quitó de `ImageEdits`).
- Marcos (`SprayFrames`): seis RGB como la referencia (cuadrados, esquinas rectas, banda del 3,4 % a un 4,7 % del borde, el tono da la vuelta en sentido horario empezando en verde, magenta, amarillo, cian, rojo o azul) y nueve colores sólidos. Otro marco sustituye al actual conservando su sitio. El marco se puede mover y escalar un poco (80–125 % del lienzo, centro a 32 px como mucho).
- «Nuevo spray» empieza siempre en Estático. «Deshacer todos los cambios» (rojo, con confirmación) deja solo la imagen original ajustada; se puede deshacer con Ctrl+Z. «Guardar en carpeta de Sprays» pasa abajo a la derecha (mismo comando).
- Eliminación de fondo: hasta 6 colores de fondo aprendidos del borde, avance por degradados que se detiene en el contorno, transparencia del borde según el color del personaje de al lado y quitando el color del fondo (sin halo), y segunda pasada para fondos dentro de un margen rectangular. Sigue sin red neuronal: fotos con fondo oscuro o recargado y composiciones tipo meme no se recortan bien.
- Corregido (venía del #43): un spray transparente guardado por EITOX aparecía como «Lenticular» al abrirlo, porque se comparaba el color bajo la transparencia, distinto en cada mipmap. Ahora solo cuenta lo que se ve.
- Lenticular, auditoría: la Imagen 1 es el mip 0 (512) y la Imagen 2 el mip 1 (256), con la cadena completa sin NoMip/NoLod; DXT5 349 632 B o DXT1 174 856 B. No hay manera de dar más calidad a las dos: el mip 0 a 1024 pesa 699 KB (DXT1) o 1,4 MB (DXT5), y el mip 1 siempre mide la mitad del 0. Motor sin cambios; la vista previa enseña además «De cerca» y «De lejos».
- Validación: 464/464 pruebas (marcos, capas sobre la imagen, fondo en degradado, dos tonos, borde sin halo, fondo enmarcado, estático no lenticular). Arnés de interfaz fuera de pantalla: texto, marco, mover y escalar cada capa, sustituir marco, quitar y deshacer, ajustes y fondo, guardar con texto y marco en un juego de prueba (512×512, 349 632 B), deshacer todo, «Nuevo» tras GIF y tras Lenticular (Estático), Lenticular con marco, y eliminación de fondo con cuatro imágenes reales.
- Pendiente: probar en el juego; probar a mano con el ratón; un recorte de calidad para fotos necesitaría un modelo de segmentación local (decisión del equipo: tamaño y licencia).

## 2026-11-07 — Sprays: motor de calidad (510 KB reales, sin Neon, sin halos) y editor sencillo
Claude Code (Opus 5.5) · feat/sprays-motor-calidad · sin commit todavía
- Neon eliminado: sin interruptor, sin `$model`, sin `UnlitGeneric` en el material del decal y sin dejar el `.vmt` de solo lectura. El material es el que escribe el propio «Importar spray» del juego (`LightmappedGeneric`, `$translucent`, `$decal`, `$decalscale` 0.250). Solo queda quitar el atributo de solo lectura que dejó la 0.6.0, para poder actualizar o borrar esos sprays.
- Límite de 510 KiB (522 240 bytes), medido en el archivo escrito. El planificador ya no salta de 512 a 256 a 128: busca el lado más grande (múltiplo de 4, hasta 1024) que cabe, con mipmaps solo en potencias de dos. Hay sprays en el juego de 1020×1024, 724×724 o 364×360 sin mipmaps. Nunca dibuja por encima del detalle que tiene la imagen (mínimo 512). Ejemplos: foto 720 (antes 512), GIF de 10 fotogramas 320 (antes 128), 64 fotogramas 88 (antes 64).
- DXT: ajuste de color por eje principal con refinamiento por mínimos cuadrados (antes, la caja de colores). Los píxeles invisibles no cuentan para el color y heredan el de sus vecinos antes de comprimir: sin halo oscuro en los bordes.
- «Ajustar» encaja lo que la imagen muestra (sus límites visibles, también la unión de los fotogramas de un GIF), sin deformar ni cortar. Se aplica al importar y al pulsar «Ajustar», no al mover. Fuera el «Auto-recorte».
- GIF: con 10 fotogramas o menos se usan todos; con más se eligen 10 representativos de principio a fin y se saltan los casi idénticos (`FrameSelector`).
- Editor: Rotar, Voltear (la figura no se mueve), Ajustes (brillo, contraste, saturación, exposición y nitidez, no destructivos y con deshacer), Texto (blanco con borde, también en GIF) y zoom de la vista (botones y Ctrl + rueda).
- Cualquier lienzo vacío muestra «Arrastra una imagen aquí, pégala o haz clic para buscarla». En Lenticular, «Imagen 2» tiene su propio «+ Añadir» y no se guarda hasta tener las dos imágenes; se explica qué falta.
- Panel derecho en lenguaje llano: peso, calidad en palabras y «Optimizado · Listo para Left 4 Dead 2». Los datos técnicos van plegados en «Detalles técnicos».
- Validación: 458/458 pruebas (13 nuevas en `SprayQualityTests` y en las de modos; las de tamaño antiguas actualizadas a los valores nuevos, ninguna borrada). Arnés con el decodificador real (WIC) sobre PNG, JPG, PNG con mucha transparencia, 6000×4000, 24×24, vertical, horizontal, GIF de 4, 10, 40 y con repeticiones, y archivo corrupto: todos por debajo de 510 KB, sin deformar y con la transparencia conservada. Arnés de interfaz fuera de pantalla con la página real: abrir, ajustes, rotar, voltear, texto, deshacer, JPG, GIF, Lenticular con una y con dos imágenes, archivo corrupto.
- Pendiente: probar en el juego los tamaños que no son potencia de dos hechos por EITOX y el material estándar en sprays animados. Probar arrastrar, pegar y el Explorador con el ratón en la app real (el arnés llama a los mismos comandos). Un GIF con poses repetidas pierde la duración de esas pausas al saltarse los fotogramas repetidos. El texto va pegado a la imagen (no se mueve por separado). Las fotos no cuadradas llevan bandas transparentes (DXT5). Un VTF rectangular daría más resolución, pero no se sabe cómo lo escala el juego.

## 2026-11-05 — Ventana propia para «Dejar Vanilla» y salida directa desde «Desmarcar todos»
Claude Code (Opus 5.5) para Juan · fix/ventana-vanilla · «fix: ventana propia para Dejar Vanilla»
- Con todo desmarcado, el botón único de la biblioteca abría el resumen «Antes de crear el paquete» con «Crear e instalar». Ahora, cuando `Action == PackageAction.Vanilla`, `PackageSummaryWindow` tiene título «EITOX · Dejar Vanilla», cabecera «Dejar el juego vanilla» y botón «Dejar Vanilla». El texto dice qué se quita (`mods\pak01_dir.vpk` con sus notas y su línea en `gameinfo.txt`), que el juego vuelve a vanilla y que los mods siguen instalados y vuelven a cargarse como antes. La lista «Salen del paquete» se mantiene. Paquetes y los demás caminos siguen con la ventana de siempre.
- `--screenshots` captura también esta ventana (`package-vanilla.png`), con el paquete montado si lo hay o con una línea de ejemplo.
- Validación: compila sin advertencias; 434/434 pruebas; capturas `package-vanilla.png` y `library-vanilla-offer.png` revisadas. Sin pruebas nuevas porque no cambia lógica fuera de la interfaz.
- «Desmarcar todos» ya no deja al usuario desmarcando el paquete mod a mod: si solo quedan marcados los mods del paquete, ofrece «Dejar Vanilla» (aviso de confirmación y después el mismo resumen de Vanilla; si se cancela, no cambia ni una marca). Si además había mods nuevos marcados, los desmarca como antes y el estado dice que otra pulsación ofrece dejar el juego vanilla. Con el juego abierto solo avisa. Sigue sin desmarcar el paquete de un clic, para que no se deshaga sin querer. Pasa de N+2 clics (N casillas, el botón y el resumen) a 3. Captura nueva: `library-vanilla-offer.png`.
- La guía de la biblioteca decía «Instalar Vanilla» y «Crear paquete de mods»; ahora dice «Dejar Vanilla» y «Crear paquete», como el botón.
- Pendiente: verlo con un paquete montado de verdad en las pruebas manuales de #35.

## 2026-11-05 — Kit de pruebas: carpetas que faltaban y operación interrumpida simulada (#35)
Claude Code (Opus 5.5) para Juan · fix/kit-pruebas · «fix: kit de pruebas con la carpeta mods de la raíz y danar -Que interrumpida (#35)»
- `comun.ps1`: la foto miraba `left4dead2\mods`, pero EITOX monta el pak en `mods` de la **raíz** del juego (`InstallEngine.MountDir`); se cambia por esa. Se añaden las demás carpetas del juego donde escribe EITOX: `modloader_mount` (la antigua, que limpia), `left4dead2\materials\correction` (Diagnóstico repone la visión) y el primer nivel de `left4dead2\addons` y `addons\workshop` (instalar y desinstalar). Los addons van sin SHA-256, con tamaño y fecha, porque son VPK grandes.
- `danar.ps1 -Que interrumpida`: deja como `Pending` la última operación del journal si está `Committed` y su respaldo existe (cambia solo la línea `State`, con copia previa del registro). Se niega si no hay operaciones, si la última no está terminada o si le falta el respaldo. Después, `-Que respaldo` aparta el respaldo de esa operación. `LEEME.md` explica que simula el corte y no lo reproduce.
- Validación: 10 casos en Windows PowerShell 5.1 contra un juego falso. La foto incluye `mods`, `modloader_mount`, `correction`, `addons\local.vpk` y `addons\workshop\123.vpk`, y deja fuera `left4dead2\mods` y las subcarpetas de `addons`. `comparar` detecta un addon instalado, un VPK del workshop cambiado y el pak quitado (código 1). `interrumpida` se negó sin journal, con la última `RolledBack`, sin respaldo, con la última ya `Pending` y sin la marca. Con todo en orden, solo cambió `State` en el registro más reciente y el anterior siguió `Committed`. `respaldo` apartó solo ese respaldo. No probado contra EITOX real (que el diálogo salga y revierta), ni en PowerShell 7.
- Pendiente: hacer las pruebas manuales de #35.

## 2026-11-05 — Kit de pruebas manuales (#35)
Claude Code (Opus 5.5) para Juan · chore/kit-pruebas-manuales · «chore: kit de pruebas manuales (#35)»
- `scripts/pruebas/`: `preparar.ps1` (sesión con `MODLOADER_DATA`, `L4D2_DIR` y fotos; se niega con rutas dentro de `steamapps\common` salvo `-AceptoRiesgo`; `-Lanzar`), `foto.ps1` (SHA-256 y tamaño de gameinfo, addonlist, autoexec, `mods`, `sprays` y `materials\vgui\logos`), `comparar.ps1` (creados, cambiados y desaparecidos; código 0 si son iguales) y `danar.ps1` (ownership, library, paquete o respaldo, con copia previa; solo en una carpeta que haya marcado `preparar.ps1`). `comun.ps1` reúne lo compartido.
- `LEEME.md`: pasos por sección de #35 y lo que necesita `build.ps1` para el instalador (Inno Setup 6.3 o posterior por `x64compatible`, `ISCC.exe` en una de dos rutas fijas, .NET SDK 10.0.403).
- Los scripts solo leen el juego; escriben en la carpeta de la sesión (`datos` y `fotos`). Guardados en UTF-8 con BOM para que Windows PowerShell 5.1 lea bien los acentos.
- Validación: 13 casos en Windows PowerShell 5.1 contra un juego falso y una «instalación de Steam» falsa: rechazo de `steamapps\common` y aceptación con `-AceptoRiesgo`, carpeta que no es juego, sesión ya usada, foto sin cambios (código 0), cambios simulados (tabla, código 1), los cuatro daños con copia, rechazo con `MODLOADER_DATA` real, sin marca o sin fijar, y fotos dentro del juego. Al final, el juego solo tenía los cambios simulados y la «instalación de Steam» seguía intacta. No probado en PowerShell 7 (no está instalado), ni `-Lanzar`, ni contra el juego real.
- Pendiente: hacer las pruebas manuales de #35.

## 2026-11-05 — #16: limpieza de botones de la interfaz
Claude Code (Opus 5.5) para Juan · fix/16-limpieza-interfaz · «fix: botones de redes y donar solo con URL (#16)», «fix: limpieza de botones y textos de la interfaz (#16)»
- Redes y «Apoyar proyecto» (Inicio y Eito): solo aparecen si su URL en `Branding` es https (`PublicLink.IsUsable`, en `ModLoader.Services`); al rellenar la URL aparecen solos. El aviso de abajo dice lo que falta y desaparece cuando está todo.
- Fuera: los comandos sin uso `DownloadWorkshop` (sigue como método, lo llama «Descargar del Workshop…») y `FitToCanvas` (`Fit` se sigue usando); «Jugar» de la página Juego (queda el de la barra lateral, visible en todas las páginas); «Exportar el paquete (.mlpack)…» de Biblioteca (queda en Paquetes, tras «Guardar el paquete instalado»).
- «Quitar ruta de ModLoader» → «Desactivar el paquete Versus…», con confirmación que explica qué borra y qué no; después, como «Dejar Vanilla», limpia el paquete activo de Paquetes y recarga la biblioteca (y con ella el botón único). No se quita: es la única salida si el paquete está montado y la biblioteca ya no lista ninguno de sus mods (ni «Dejar Vanilla» ni Paquetes ni Diagnóstico lo cubren).
- Textos: «Papelera de EITOX», título «EITOX» en los errores, «Crea primero tu paquete en EITOX.», textos de la página Juego y de Autoexec; «Desactivar del todo los marcados» → «Quitar del juego los marcados». Sin cambiar carpeta de datos, AppId, mutex ni marcadores.
- Validación: `dotnet build -c Release` sin avisos; `dotnet test -c Release` 432/432 (9 nuevas en `PublicLinkTests`). Capturas con `--screenshots` de Juego y Eito revisadas; el bloque de redes de Inicio queda fuera de la captura. La confirmación nueva vive en el ViewModel (WPF), sin prueba automática.
- Pendiente: filas 3, 13, 15, 16 y N-5 de #16; textos con «ModLoader» en Diagnóstico y Paquetes; un aviso de Diagnóstico para el paquete montado sin mods en la biblioteca.

## 2026-11-05 — La bitácora se une sola (merge=union)
Claude Code (Opus 5.5) para Juan · chore/bitacora-merge-union · «chore: la bitácora se une sola (merge=union)», «docs: recupera en la bitácora N-2 y F-6; regla de unión en FLUJO_TRABAJO»
- `.gitattributes`: `docs/cambios.md merge=union`. Dos ramas que añaden entradas arriba ya no chocan: git conserva las dos. Probado con dos ramas locales (sin la regla: conflicto con 3 marcadores; con ella: merge automático, 0 marcadores, las dos entradas). Solo se pierde la línea en blanco entre las dos entradas nuevas.
- `ESTADO.md` se deja fuera: es una tabla y, si dos ramas cambian filas cercanas, `union` deja las dos versiones de cada fila (la vieja y la corregida) sin avisar. Comprobado con `git merge-file --union`.
- `FLUJO_TRABAJO.md`: tras cada merge, revisar solo el orden y el espacio entre entradas.
- Recuperadas: la entrada de N-2 (texto original del PR #4; se perdió al fusionar #20) y una de F-6 (el PR #33 no traía entrada; escrita a partir de su descripción).
- Validación: solo configuración y documentación; `dotnet test` en `main` 423/423.

## 2026-11-05 — Versión 0.6.0 en un solo sitio y CHANGELOG
Claude Code (Opus 5.5) para Juan · chore/version-0.6.0 · «chore: versión 0.6.0 en un solo sitio y CHANGELOG (#14)»
- H-15: la versión solo se escribe en `<Version>` de `Directory.Build.props`. El User-Agent la lee del ensamblado; `build.ps1` la lee y la pasa al instalador con `/DAppVersion`; el README ya no la nombra. `installer/ModLoader.iss` conserva un valor de respaldo (Inno Setup no puede leer el `.props`) con un comentario que dice dónde cambiarla.
- H-13: User-Agent `EITOX/<versión> (+https://github.com/eito-tv/EITOX)` en lugar del marcador `ModLoader/0.5 (+https://github.com/)`.
- `CHANGELOG.md`: sección v0.6.0 «Sin publicar» en lenguaje para usuarios (sprays, botón único, paquete estricto y los arreglos H-1, H-2, H-3, H-6, H-7, N-2, #26 y nombres seguros).
- README: sin la carpeta `config/` (no existe), instalador sin número fijo, copia de `build.ps1` en `Escritorio\EITOX_Builds` y `EitoxCopyBuild`, `-SkipTests` y los comandos `versus` de la CLI.
- Validación: `dotnet test -c Release` 423/423; `build.ps1` sin errores de sintaxis y lee `0.6.0` del `.props`. No se ejecutó `build.ps1` completo: no hay Inno Setup en esta máquina, así que el paso `/DAppVersion` no está probado.

## 2026-11-05 — Preparar el repo para hacerlo público (F-6)
Claude Code (Opus 5.5) para Juan · chore/preparar-publico · «docs: sin rutas personales absolutas (F-6)» (entrada escrita después, a partir de la descripción del PR #33, que no traía entrada)
- F-6: las rutas absolutas de las máquinas de los desarrolladores pasan a «la raíz del repo» en `CONTEXTO_PARA_CLAUDE.md`, `docs/EITOX_REPORT.md`, `docs/WORKFLOW.md`, `docs/auditoria-2026-11-01-b.md` y `docs/auditoria-2026-11-03.md`. Quedan solo ejemplos genéricos (`C:\Users\<nombre>`, `D:\SteamLibrary`, rutas falsas en pruebas).
- Secretos en todo el historial: gitleaks y búsqueda manual (claves, tokens, Steam IDs, archivos `.env`/`.pfx`/`.pem`/`.key`…), sin hallazgos. Sin certificados, builds, binarios, logs ni datos personales en el historial.
- Validación: solo documentación; no se tocó código.
- Pendiente (decisión del equipo, #13): `docs/EITOX_REPORT.md:44-46` nombra carpetas de la máquina de Eito; `l4d2-banner.jpg` parece arte de Valve; los correos de autor de los commits quedan visibles al publicar.

## 2026-11-05 — H-1: un montaje que falla ya no deja el pak nuevo con el marcador antiguo
Claude Code (Opus 5.5) para Juan · fix/h1-remontaje-coherente · «fix: el pak nuevo se pone al final del montaje (H-1)»
- `InstallEngine.Mount`, orden nuevo: combinar y verificar en `pak01_dir.vpk.modloader-building`, `addonlist.txt`, `gameinfo.txt`, marcador y nota, apartar paquete ajeno, limpiar instalación antigua, y por último `File.Move` del pak; después `Register`/`SetPackage` y `Commit`. El marcador y la nota entran en el respaldo de la transacción, así que la reversión los devuelve. El temporal `.modloader-building` se borra si algo falla. Los restos que se dejan fuera del paquete y `CleanOrphans` no cambian.
- Efecto: cualquier fallo deja el pak anterior con su marcador, `addonlist.txt` y `gameinfo.txt` como estaban (sin pak nuevo bajo marcador viejo ni carga doble). Si falla el propio reemplazo del pak (por ejemplo, abierto por el juego u otro programa), la reversión devuelve todo lo demás y el paquete anterior sigue montado. Un montaje sobre la carpeta `mods` de otra herramienta que falla ya no manda sus archivos a la papelera.
- Validación: `dotnet test -c Release` 416/416 (5 casos nuevos en `RemountTests`). Con el orden anterior fallan 3 (pak nuevo bajo el marcador viejo, fallo en `gameinfo.txt` tras el reemplazo, paquete ajeno a la papelera); las otras 2 (fallo en el reemplazo final y primer montaje fallido) son de regresión y pasan en ambos. No probado con el juego.
- Pendiente: H-4 (el registro de propiedad se escribe fuera de la transacción), aplazado a v0.6.1. `Register`/`SetPackage` de `Mount` ya quedan después del reemplazo del pak.

## 2026-11-05 — #26: JSON internos dañados ya no impiden arrancar ni se sobrescriben
Claude Code (Opus 5.5) para Juan · fix/26-json-internos · «fix: los JSON internos dañados ya no tumban EITOX ni se sobrescriben (#26)»
- `ownership.json`, `versus-package.json` y `local-copies.json`: si están dañados, nunca se tratan como vacíos ni se sobrescriben. Se guarda una copia `<archivo>.corrupt-<fecha>` (una por contenido, aunque se arranque varias veces) y el error queda en el registro. `OwnershipRegistry` no escribe nada mientras haya uno dañado, e `InstallEngine` bloquea con un mensaje claro instalar, desinstalar, instalar o quitar como local, montar, desmontar, aplicar Versus y limpiar restos. EITOX y la CLI arrancan igual; en la CLI esas operaciones salen con el mensaje y código 2.
- Diagnóstico: error «Registro de EITOX dañado» con «Reconstruir registro»: empieza de nuevo los archivos dañados (sus copias quedan) y vuelve a registrar la carpeta del paquete Versus si lleva la marca de EITOX. No hay «Restaurar desde respaldo» porque estos archivos no tienen copia en ningún sitio. Es seguro porque el registro solo permite a EITOX quitar lo que creó: con menos datos quita menos, nunca más. Lo que se pierde: lo demás que instaló EITOX deja de reconocerse como suyo, y una copia local ya no reactiva su versión del Workshop al quitarla.
- «Reconstruir registro» pide confirmación antes con su propio texto (`DiagnosticIssue.Confirmation`): qué archivos se empiezan de nuevo; que las copias locales de mods del Workshop pasan a verse como ajenas (se quitan como cualquier mod local o a mano, y su versión del Workshop no se reactiva sola); que los VPK instalados con EITOX se siguen pudiendo desinstalar; que las copias `.corrupt` se conservan. Sin confirmar, `DiagnosticsService.Repair` no hace nada.
- `library.json` dañado: se sigue sin favoritos ni categorías manuales, con copia `.corrupt-<fecha>`, aviso en el registro y en Diagnóstico.
- `ProfileActivator.ActiveProfileName` dañado: `null` y aviso en el registro (es solo una pista que la siguiente activación vuelve a escribir).
- Validación: `dotnet test -c Release` 418/418 tras unir `main` con H-2 (7 casos nuevos en `DamagedRecordsTests`); fallan los 7 sin el arreglo. Interfaz y CLI no probadas a mano.
- Pendiente: H-4 (el registro se escribe fuera de la transacción) sigue abierto.

## 2026-11-05 — H-2: una reversión fallida ya no oculta el error ni deja operaciones `Pending` para siempre
Claude Code (Opus 5.5) para Juan · fix/h2-rollback-oculta-error · «fix: una reversión fallida ya no oculta el error original (H-2)»
- `Transaction.Dispose`: si la reversión falla, se registra (con el paso) y se adjunta como `ex.Data["rollback"]` a la excepción del paso que falló, que es la que sigue. El aviso de error de la interfaz añade «Además, no se pudo deshacer: …».
- Estado nuevo `Abandoned`, para cuando falta el respaldo o está dañado y para un `Restore` que se para a medias por `IntegrityMismatch` (`AbandonReason` lleva la ruta). `FindInterrupted` ya no lo devuelve; `FindRecentlyAbandoned` da los de los últimos 14 días. `Maintain` borra los `Abandoned` solo con más de 14 días y no toca registros con un estado que no conoce (ni sus respaldos). Cada registro guarda los archivos de la operación (`Files`).
- Arranque: `InterruptedRecoveryService` (en `ModLoader.Backup`, sin interfaz) pregunta por cada operación interrumpida, revierte cada una en su propio `try/catch` y devuelve el resultado; `App.xaml.cs` solo muestra los diálogos, y `InitializeAsync` se ejecuta siempre.
- Diagnóstico: cada `Abandoned` reciente aparece como aviso («No se pudo revertir: …») con el motivo y, si hay copia original (`baseline`) de sus archivos, el botón «Restaurar original».
- Validación: `dotnet test -c Release` 380/380 en la rama, 411/411 tras unir `main` con H-12 (7 casos nuevos: 6 en `TransactionJournalTests` y 1 en `DiagnosticsTests`). Con el código anterior fallan 6; `UnknownStateDoesNotBreakTheJournal` ya pasaba (la carga ya omitía los registros ilegibles) y queda como protección. Interfaz no probada a mano.
- Pendiente: si `Dispose` se llama sin `Commit` y sin que haya fallado ningún `Step`, un fallo de la reversión solo queda en el registro y en el estado del diario (no hay excepción a la que adjuntarlo).

## 2026-11-05 — Nombres de archivo seguros: corte a 80 caracteres y nombres reservados (H-12)
Claude Code (Opus 5.5) para Juan · fix/nombres-seguros · «fix: nombres de archivo seguros tras cortar y sin nombres reservados (H-12)»
- `PathGuard.ToSafeFileName`: tras cortar a 80 caracteres quita puntos y espacios finales (un nombre largo con punto o espacio en el carácter 80 ya se encuentra desde el acceso directo; queda resuelto el pendiente de H-3 y se quita la nota `shortcut:` de `ProfileStore`). Si la raíz (lo que va antes del primer punto) es un nombre de dispositivo de Windows (`CON`, `PRN`, `AUX`, `NUL`, `COM0-9`, `LPT0-9`, `COM¹²³`, `LPT¹²³`, `CONIN$`, `CONOUT$`, con o sin extensión, sin distinguir mayúsculas), le añade `_`: `CON` → `CON_`, `nul.txt` → `nul_.txt`. El resultado es estable: aplicar la función dos veces da lo mismo.
- Vale para paquetes (`ProfileStore`), presets (`ConfigManager`) y la carpeta de un `.mlpack` importado. **No** para el nombre del VPK instalado: `InstallEngine.PlanInstall` es el único sitio que recalcula el nombre de un VPK, y con las reglas nuevas reinstalar un VPK puesto antes como `con.vpk` (o con nombre largo cortado en un punto) creaba una segunda copia (`con_.vpk`) en vez de decir «ya está instalado». Por eso `InstallEngine.AddonFileName` conserva las reglas anteriores. Desinstalar y montar no cambian: usan la ruta escaneada (`mod.FullPath`).
- Validación: `dotnet test -c Release` 404/404 tras unir `main` (31 casos nuevos: 29 en `PathGuardTests`, `ProfileStoreTests` y `ConfigManagerTests`, de los que 27 fallan con el código anterior y 2 son controles; y 2 en `InstallEngineTests.VpkInstalledUnderItsOldNameIsNotCopiedTwiceAndUninstallsCleanly`, que fallaban con `ToSafeFileName` aplicado a los VPK).
- Pendiente: Windows 11 sí deja guardar `CON.json` o `CON.cfg`. Un paquete o preset guardado antes con un nombre reservado exacto ya no se encuentra por su nombre (sigue en la lista). Sin migración; parece improbable que exista alguno.

## 2026-11-05 — H-7: `ReadEntry` exige un límite de tamaño
Claude Code (Opus 5.5) para Juan · fix/h7-readentry-limite · «fix: ReadEntry exige un límite de tamaño (H-7)»
- `VpkArchive.ReadEntry(entry, maxBytes)`: el límite es obligatorio (ya no existe la versión sin él) y, si la entrada declara más, lanza `ModLoaderException` antes de reservar memoria. Constantes `VpkArchive.MaxTextBytes` (1 MB) y `MaxImageBytes` (16 MB).
- Puntos de llamada: vista previa de `LibraryScanner` 16 MB (era el único sin tope: la imagen se omite con un aviso en el registro); `AddonInfo`, misiones, scripts de juego y `.nut` de `VersusClassifier` 1 MB; `.wav` para detectar silencio 512 KB y scripts del juego original (`StockGameIndex.ReadText`) 4 MB, los mismos topes que ya filtraban antes, ahora pasados también a `ReadEntry`. Sprays no lee VPK. `VpkWriter` usa `CopyEntryTo` (por bloques) y no cambia.
- Validación: `dotnet test -c Release` 371/371 en la rama, 373/373 tras unir `main` con H-6 (2 casos nuevos: `VpkArchiveTests.ReadEntryRefusesADeclaredSizeOverTheCapWithoutAllocatingIt`, `ModLoaderRefinementTests.HugeDeclaredPreviewDoesNotCrashTheScan`). Con el límite desactivado fallan los 2: el escaneo cae con `OverflowException` y la lectura reserva ~200 MB. Las llamadas de las pruebas existentes pasan `MaxTextBytes`.
- Pendiente: nada de H-7. Interfaz no probada a mano con un addon real dañado.

## 2026-11-05 — H-6: un JSON dañado ya no tumba Paquetes ni la Papelera
Claude Code (Opus 5.5) para Juan · fix/h6-json-corrupto · «fix: un JSON dañado ya no tumba Paquetes ni la Papelera (H-6)»
- `ProfileStore.List` y `TrashBin.List`: mismo `try/catch (JsonException)` + registro que `BackupStore.List`. El archivo dañado se omite y se queda donde está (no se borra ni se sobrescribe: `Create` sigue viendo que el nombre existe).
- `ProfileStore.Find` (acceso directo, renombrar): si el `.json` del paquete está dañado lanza `ModLoaderException` con un mensaje claro en vez de `JsonException`; el acceso directo lo muestra en su aviso. `ProfileStore` recibe el registro (`ModLoaderContext` le pasa `Log`; parámetro opcional, las pruebas existentes no cambian).
- Validación: `dotnet test -c Release` 371/371 (2 casos nuevos: `ProfileStoreTests.CorruptPackageFileIsSkippedNotFatal`, `TrashBinTests.CorruptItemIsSkippedNotFatal`); con el código anterior fallan los 2 con `JsonException`. Interfaz no probada a mano.
- Pendiente: otros lectores sin `catch` que no entran en H-6: `OwnershipRegistry` (constructor), `LibraryStore` (constructor) y `ProfileActivator.ActiveProfileName`. En `ownership.json` tratar el archivo dañado como vacío haría que el siguiente guardado lo sobrescriba y se pierda qué es de EITOX; necesita decisión aparte.
## 2026-11-05 — Sprays: brillo neón protegido, editor en 3 columnas y borradores
Claude Code para Eito · feat/sprays-editor-3-columnas · PR pendiente
- Brillo Neón: el VMT del decal con el interruptor encendido es `UnlitGeneric` con `"$model" "1"`, `$translucent` y `$decal` (prueba pedida por el dueño); apagado sigue `VertexLitGeneric` sin `$model`. Evidencia en la instalación real: EITOX sí escribe `logos/custom/<n>.vmt` y `logos/UI/<n>.vmt`, pero el importador del propio juego reescribe el de `custom` como `LightmappedGeneric` al elegir el spray en su menú. Por eso `SprayInstaller` deja ese VMT de solo lectura cuando es neón y lo desbloquea antes de actualizar o quitar; además ya no cuenta ese VMT para decidir si un spray es de EITOX (el VTF sigue haciendo de prueba).
- Barra lateral: el icono de «Sprays» estaba vacío (el carácter se perdió en una edición); ahora es `\uE8B9` escrito como escape.
- Editor en 3 columnas: izquierda «+ Crear nuevo lienzo», nombre y «Mis Sprays» con «Ver spray equipado»; centro «Elige el tipo de spray», lienzo con estado vacío pulsable («Crea un nuevo spray aquí», también soltar o pegar), botón principal centrado bajo el lienzo («Habilitar Edición» / «Añadir…» / «Actualizar Spray»), lienzos o línea de tiempo con una casilla por fotograma, y herramientas; derecha «Así se verá en el juego», barra de peso «N KB / 511 KB» (roja por encima; guardar pide confirmación pero no se bloquea), Brillo Neón y Auto-recorte.
- Borradores: al abrir otro spray, cambiar de tipo o crear uno nuevo sin guardar, el trabajo queda en «Mis Sprays» como «nombre · borrador» (lápiz amarillo) y se recupera tal cual; solo en memoria.
- Sin cambios en ModLoader, `InstallEngine` ni `TransactionJournal`.
- Validación: `dotnet build -c Release` sin avisos; `dotnet test` (3 pruebas nuevas: VMT con `$model`, VMT protegido y actualizable, VMT reescrito por el juego). UI Automation sobre una copia del juego: 35 comprobaciones (borradores, botón central, barra de peso, interruptor ↔ VMT).
- Pendiente: probar en partida si el VMT protegido hace brillar el spray; si no, el juego no usa ese VMT para el decal y conviene quitar la protección.

## 2026-11-05 — H-3: el nombre del paquete ya no entra en los argumentos del acceso directo
Claude Code (Opus 5.5) para Juan · fix/h3-acceso-directo · «fix: nombres de paquete seguros para el acceso directo (H-3)», «fix: el acceso directo usa el nombre de archivo del paquete (H-3)»
- `ProfileStore.IsValidName`: rechaza `"`, caracteres de control y `\` al final. Lo aplican `ProfileStore.Save` (crear y renombrar) y `PackArchive.Validate` (importar `.mlpack`, con mensaje claro).
- `ProfileStore.ShortcutArguments`: el acceso directo lleva el nombre de archivo del paquete (`ToSafeFileName`, sin `"` ni `\` posibles), no el nombre visible; `Find` lo resuelve al mismo paquete. Sirve también para paquetes guardados antes del arreglo con nombres raros.
- `--render-icon` solo se atiende cuando es el único argumento.
- Accesos directos viejos (`--activate-package "<nombre>"` y `--activate-profile`) siguen funcionando: `Find(nombre)` y `Find(nombre de archivo)` llegan al mismo `.json`. Sin migración.
- Validación: `dotnet test -c Release` 359/359 (9 casos nuevos: 3 en `PackArchiveTests`, 6 en `ProfileStoreTests`); con el código anterior fallan 8 (el caso de control `Versus: limpio?` pasa en ambos). Acceso directo real no probado a mano.
- Pendiente: un nombre de más de 80 caracteres cuyo carácter 80 sea punto o espacio no se vuelve a encontrar desde el acceso directo (anotado en el código).

## 2026-11-05 — Sprays: corrección del shader, «Crear nuevo spray» y rediseño del editor
Claude Code para Eito · main · «Sprays: shader del interruptor, Crear nuevo spray y editor rediseñado»
- Bug del shader: al cargar otra imagen o cambiar de modo, `StartNewSpray` volvía a encender «Brillo Neón» sin avisar, y el spray se guardaba con `UnlitGeneric` aunque el usuario lo hubiera apagado. Ahora el interruptor conserva la elección (solo al abrir un spray de la lista se lee su shader). «Equipar» de un spray ajeno también escribe el shader del interruptor. El VMT del decal lleva solo `$translucent`, `$decal` y `$decalscale` (nada que fuerce la luz).
- «Crear nuevo spray aquí» es ahora un único botón grande: limpia el lienzo y el nombre (mismo modo) y abre el selector de archivo; admite soltar archivos y tiene menú contextual (Pegar imagen, Elegir archivo…, Empezar de cero). El botón pequeño se quitó.
- Una imagen nueva deja el nombre vacío (nada de nombres automáticos ni del archivo); guardar espera a que se escriba.
- Rediseño responsivo: columnas proporcionales (izquierda `*` entre 320 y 400 px, derecha `2.6*`); arriba el tipo de spray y «Brillo Neón»; lienzo grande con una columna lateral (vista previa de 180 px «Así se verá», lienzos en dos columnas, «Imagen para este lienzo» y «Añadir lienzo»); debajo del lienzo el banner de calidad, la línea de tiempo, las herramientas y el botón de guardar. Margen alrededor del tablero de 64 a 40 px (lienzo más grande).
- Validación: `dotnet build -c Release` sin avisos; `dotnet test` 357/357. UI Automation sobre la copia del juego: 29 comprobaciones, entre ellas apagar «Brillo Neón», cargar otra imagen y guardar → `VertexLitGeneric`; nombre vacío tras cargar, pegar o crear; «Crear nuevo spray» mantiene el modo; Lenticular con «Imagen para este lienzo».
- Pendiente: comprobar en partida la diferencia Unlit / VertexLit.

## 2026-11-05 — Sprays: deshacer/rehacer, modo lectura, pegar, vídeo y Brillo Neón
Claude Code para Eito · main · «Sprays: deshacer/rehacer, modo lectura, pegar, vídeo y Brillo Neón»
- Deshacer / Rehacer (Ctrl+Z, Ctrl+Y o Ctrl+Shift+Z) en la barra: pila de estados (imagen y posición/tamaño de cada lienzo, lienzo elegido y, en un GIF, rango y limpiezas). Un arrastre o una ráfaga de rueda o de rango cuentan como un paso; Rehacer solo tras Deshacer. No hay rotación en el editor, así que no se guarda.
- Lienzo: un clic fuera de la imagen oculta el contorno y las esquinas; un clic sobre ella los vuelve a mostrar. La imagen no puede salir del todo: siempre quedan 24 px dentro. Ctrl+V pega una imagen del portapapeles (con transparencia si viene en PNG) o un archivo copiado.
- Flujo: el nombre es obligatorio para guardar; un spray de la lista se abre en modo lectura (botón «Habilitar Edición») y, si se cambia, el botón dice «Actualizar Spray» y guarda sin preguntar (si se renombra, el anterior va a la papelera; los sprays ajenos siguen pidiendo confirmación). «Crear nuevo» limpia sin preguntar; cambiar de spray tampoco pregunta. Sin destello: el spray se prepara en segundo plano y se muestra de una vez, con una capa de carga opaca.
- «Brillo Neón (Luz Propia)» (activado por defecto, UnlitGeneric; desactivado, VertexLitGeneric) con ayuda (?) al pasar el ratón o al hacer clic. Una sola generación de VMT para estático, animado y lenticular; solo cambia la línea del shader. Antes el VMT usaba LightmappedGeneric. Al abrir un spray se lee su shader.
- Vídeo .mp4 / .webm: el reproductor de Windows extrae los primeros 10 s a 5 FPS (50 fotogramas como mucho, 512 px) a la línea de tiempo. WebM necesita las «Extensiones de multimedia web».
- Sin cambios en «Eliminar Fondo», ModLoader ni `InstallEngine`.
- Validación: `dotnet build -c Release` sin avisos; `dotnet test` 357/357. UI Automation sobre la copia del juego (25 comprobaciones): Deshacer/Rehacer y sus estados, Ctrl+Z/Ctrl+Y, nombre obligatorio, guardar con UnlitGeneric, Crear nuevo, modo lectura y desbloqueo, «Actualizar Spray» con VertexLitGeneric, renombrar, Ctrl+V, vídeo de 12 s → 50 fotogramas.
- Pendiente: el clic para deseleccionar y el límite de arrastre solo se revisaron en el código (necesitan el ratón); comprobar en partida la diferencia Unlit/VertexLit en un decal.

## 2026-11-05 — Sprays: GIF con todos sus fotogramas y calidad en vivo
Claude Code para Eito · main · «Sprays: GIF con todos sus fotogramas y calidad en vivo»
- GIF / Animado: se cargan todos los fotogramas del GIF (hasta 500) en la línea de tiempo, que se virtualiza (solo se dibujan las celdas visibles). Por defecto se eligen los 5 primeros; la barra de selección tiene dos tiradores y un clic en un fotograma mueve el extremo más cercano. Sin límite de 5: el número de fotogramas lo decide el usuario. Un spray animado reabierto desde la lista entra con todos sus fotogramas elegidos.
- Calidad en vivo: «Así se verá en el juego (5 FPS) · N fotogramas · Calidad: 256x256 (Excelente)» (128 «Baja, se verá borroso», 64 «Muy baja…», en ámbar). El lienzo y la vista previa muestran al momento los fotogramas a la resolución final y luego el resultado exacto ya comprimido.
- Motor: `SprayBuilder.PlanForGame` baja la resolución hasta 64 px (con mipmaps primero) antes de quitar fotogramas; DXT1 si es opaco y cubre el lienzo, DXT5 si hay transparencia; nunca más de 511 KB. Los fotogramas se dibujan directamente al tamaño final.
- Memoria: el GIF se decodifica fotograma a fotograma, cada uno a lo sumo 1024×1024 y todos juntos dentro de ~190 MB; los búferes grandes se devuelven al sistema al terminar de cargar o al descartar un GIF.
- Cambiar entre Estático, GIF y Lenticular empieza con lienzos vacíos. Lenticular: la vista previa alterna «cerca» y «lejos» con un fundido en bucle.
- Corregido durante las pruebas: guardar justo después de mover la selección usaba aún el rango anterior (ahora el botón espera a «Preparando fotogramas…» y guardar prepara el rango si hace falta); una conversión antigua podía pisar el texto de calidad.
- Validación: `dotnet build -c Release` sin avisos; `dotnet test` 356/356. Estrés con UI Automation sobre la copia del juego, con GIF de 39 MB (60 fotogramas de 720 px), 27 MB (240 fotogramas) y 98 MB (40 fotogramas de 1400 px): carga en 5,8 / 5,1 / 26,5 s, la interfaz siempre respondió en menos de 0,3 s, picos de 347 / 587 / 881 MB; guardados con todos los fotogramas a 128 / 64 / 128 px, 491 600 / 491 600 / 437 520 bytes, igual que lo anunciado. Tres recargas del GIF de 39 MB: 672 → 658 → 578 MB (sin fugas).
- Pendiente: arrastrar los tiradores con el ratón solo se revisó a mano en el código (la prueba usó clics en la línea de tiempo); probar en partida un spray animado largo.

## 2026-11-04 — v0.6.0: Spray Maker (estático, animado y lenticular)
Claude Code para Eito · main · «v0.6.0: Spray Maker (estático, animado y lenticular)»
- Versión 0.6.0 (`Directory.Build.props` e instalador).
- Selector de tipo en el lienzo: «Estático» (1 lienzo), «GIF / Animado» (2 lienzos, «+» hasta 5; un GIF los rellena desde su línea de tiempo, remuestreado a 5 FPS con sus tiempos reales, con «Inicio» y clic en un fotograma; vista previa a 5 FPS) y «Lenticular» («Cerca» 512, «Lejos», «+» añade «Media distancia»; se escriben como mipmaps distintos). Los fotogramas de un mismo GIF se mueven, limpian y recortan juntos. Se puede soltar una imagen en cada lienzo pequeño.
- Lo que muestra el lienzo es el archivo ya comprimido (decodificado del VTF de cada reconstrucción), y spinner mientras se carga.
- Motor (`ModLoader.Sprays`): `SafeLimitBytes` = 511 KB (523 264 bytes) para todo lo que crea EITOX; tamaño desde 512 px hacia abajo (con mipmaps primero); `AnimationFps` = 5 en el VMT; `VtfFile.WriteMipLevels` y `ReadFrames(data, mip)`; `SprayBuilder.BuildLenticular` y `ReadLenticularLevels` (un lenticular de la lista se abre en su modo); `ImageOps.SampleAtRate`. El cargador de GIF lee los retardos y solo guarda los fotogramas usados.
- Mis Sprays: etiqueta verde «Equipado» (último `cl_logofile` del bloque de autoexec o, si no hay, de `cfg/config.cfg`); «N archivos» abre `left4dead2\sprays` y el icono de carpeta abre el explorador con el .vtf del lienzo seleccionado. Detalle de cada spray en lenguaje llano («Animado · 10 fotogramas…»).
- Bug de la lista (se seleccionaba el de abajo): la selección por arrastre del ListBox seguía al ratón mientras el panel cambiaba de alto; ahora se selecciona al pulsar y el panel izquierdo ya no cambia de alto (se quitó el deslizador de FPS).
- «Previsualización» queda fuera del recuadro; el área de carga lleva el título «Crear nuevo spray aquí».
- Sin cambios en ModLoader, `VersusPlanner`, `TransactionJournal` ni `InstallEngine`.
- Validación: `dotnet build -c Release` sin avisos; `dotnet test` 350/350 (10 nuevas en `SprayModesTests`). UI Automation sobre la copia del juego: estático 512×512 de 349 632 bytes; GIF → 5 lienzos, 5 fotogramas a 256, 218 600 bytes, VMT a 5 FPS; lenticular 512 con 10 mipmaps; clics reales con el ratón en cuatro sprays de la lista (cada uno queda seleccionado y abierto, animado y lenticular en su modo); «Equipado» en un único spray. Instalación real no tocada.
- Pendiente: probar en partida un spray animado y uno lenticular creados por EITOX (los 5 FPS del motor son un dato del dueño, sin verificar aquí).

## 2026-11-04 — Sprays: pulido de UX (guías, edición desde la lista, equipar)
Claude Code para Eito · main · «Sprays: guías con imán, edición desde la lista y equipar»
- Menú: «Sprays» ahora va entre «Paquetes de mods» y «Herramientas».
- Panel izquierdo sin textos técnicos («Se guardará como…», «Formato detectado»): «Mis Sprays» ocupa el resto del alto. Es una lista con selección; al hacer clic en un spray se abre en el lienzo tal cual (sin recorte; FPS leído de su VMT si es animado). Botón «Equipar en el juego» (`cl_logofile` en autoexec.cfg); si el spray solo está en `left4dead2\sprays`, pide confirmación, manda el original a la papelera y lo instala idéntico en el formato del juego.
- Lienzo: guías tenues (tercios y centro) mientras se mueve o escala, e imán a bordes, tercios y centro (`ModLoader.Services/CanvasSnap`, umbral 6 px; Alt para mover libre). La guía usada se dibuja en cian.
- «Eliminar Imagen» en la barra: vacía el lienzo y todo lo de la imagen en memoria y deshabilita el botón principal. «Auto-recorte» pasa a la cabecera del lienzo para que la barra quepa en una fila.
- Abajo a la derecha, «Añadir a la carpeta de Sprays» (deshabilitado sin imagen o por encima de 512 KB) en lugar de la línea «256×256 · DXT5 · …» (ahora en su tooltip); el aviso rojo de 512 KB sigue a su izquierda. Ya no pregunta «¿Usarlo ahora?»: eso lo hace «Equipar». Al guardar, la lista selecciona el spray, lo desplaza a la vista y lo hace parpadear 1 s. Guardar un spray ajeno abierto desde la lista pide confirmación y manda el original a la papelera.
- Sin cambios en la conversión VTF, `SprayInstaller` ni `InstallEngine` (solo se usan sus métodos públicos).
- Validación: `dotnet build -c Release` sin avisos; `dotnet test` 340/340 (6 nuevas de `CanvasSnap`). UI Automation sobre la copia del juego: orden del menú, botón deshabilitado sin imagen y tras «Eliminar Imagen», arrastre real con guías e imán (capturas), guardar → seleccionado en la lista, abrir JunoRGB desde la lista, equiparlo (VTF idéntico + `cl_logofile`), editar y guardar bocchi (original en la papelera). Instalación real no tocada.
- Entrega: `ModLoader.exe` autocontenido de un solo archivo en el Escritorio (y copia Release en `EITOX_Builds\EITOX-0.5.0`).
- Pendiente: probar en partida un spray equipado así; revisar a mano el parpadeo (las capturas no lo pillan a mitad).

## 2026-11-04 — Creador de Sprays (página propia)
Claude Code para Eito · main · «Sprays: creador con lienzo, quitar fondo y formato del juego»
- Nueva entrada «Sprays» en el menú (entre Herramientas y Juego); se retira la pestaña Sprays de Herramientas. La tarjeta «Sprites» de Inicio abre la página nueva.
- `SprayCreatorPage` + `SprayCreatorViewModel`: zona de arrastrar y soltar, nombre, FPS solo para GIF (leído del archivo), lienzo de 256×256 con tablero de transparencia (arrastrar para mover, esquinas o rueda para escalar, lo que sobresale se ve atenuado y se corta), «Eliminar Fondo», «Restaurar», «Recortar», interruptor «Auto-recorte», línea de resultado (resolución, formato, KB; rojo por encima de 512 KB) y «Mis Sprays» con miniaturas y papelera.
- Motor (`ModLoader.Sprays`; `InstallEngine`, `VersusPlanner` y ModLoader sin tocar): `ImageOps.Place/TrimTransparent/Crop`, `BackgroundRemover` (relleno desde el borde con el color dominante, borde suave, sin red), `SprayBuilder.BuildForGame` (tamaño automático ≤ 512 KB: 256 con mipmaps → 256 → 128 con mipmaps → 128 → menos fotogramas a ritmo proporcional), DXT5 si hay algún alfa < 255 y DXT1 si es opaco, VMT como la importación del juego, `VtfFile.ReadFrames` lee 7.3+ y la miniatura 0×0 de los 7.1.
- `SprayInstaller` escribe el formato del menú del juego (`logos/custom/<n>.vtf/.vmt`, `logos/UI/<n>.vmt`) y una copia en `left4dead2/sprays`, en una transacción con archivos creados rastreados y registro SHA-256 de los cuatro. `ListLibrary` crea la carpeta si falta. `Remove` (antes `Uninstall`) mueve a la papelera el spray y su pareja del juego, también si es ajeno (decisión del dueño), siempre con confirmación. Registros antiguos (`logos/<n>`) siguen reconocidos.
- Sin librerías nuevas: la decodificación sigue en WIC (PNG, JPG, GIF, BMP y WEBP con el códec de Windows) y el VTF es propio, así que no se añadió ImageSharp.
- Validación: `dotnet build` sin avisos; `dotnet test` 334/334 (antes 314). Modo captura con `EITOX_SCREENSHOT_SPRAY` sobre una copia del juego con 6 sprays reales: miniaturas de VTF 7.1 y animados, PNG con fondo quitado, GIF de 12 fotogramas → 128×128 DXT5 256 KB. UI Automation sobre la copia: cargar, quitar fondo, instalar (4 archivos + `cl_logofile`), quitar un spray ajeno con su pareja y el propio (autoexec limpio). Instalación real solo leída.
- Pendiente: probar en partida un spray creado por EITOX (estático y animado); arrastrar/escalar con el ratón solo revisado a mano en el código, no automatizado.

## 2026-11-03 — Botón único, tarjetas con «Agregar al paquete» y cuadrícula adaptable
Claude Code para Eito · main · «ModLoader: botón único, tarjetas y cuadrícula adaptable»
- Un solo botón de paquete (`LibraryViewModel.Action`): «Crear paquete», «Actualizar paquete» o «Dejar Vanilla»; siempre instalación limpia.
- `ModPresentation.CanPackage`: desde la biblioteca, los mods locales (VPK puestos a mano en addons) quedan bloqueados como los mapas. El planificador y «Paquetes de mods» no cambian.
- «Seleccionar todos» sin ventanas: marca solo los compatibles sin advertencias; se retira `ModListWindow`. «Con advertencias» queda para Host-Only o choque con otro mod; silenciar sonidos ya no lo activa.
- Tarjetas sin casilla: botón «Agregar al paquete» → «Añadido ✓» (verde suave, animado) o «Bloqueado» con candado; marcadas en cian. Cuadrícula adaptable (`CardWidthConverter`): columnas de ~230 px que llenan la fila. Filtros con casilla visual e iconos en Origen. Sin el texto «X de Y mods».
- Motor: «Dejar Vanilla» conserva la carpeta `mods` (solo borra `pak01_dir.vpk` y sus dos notas, y la línea de `gameinfo.txt`). Pruebas de desmontaje actualizadas.
- Validación: `dotnet test` 314/314. E2E con UI Automation sobre copia del juego: botón Crear → Actualizar → Dejar Vanilla, «Seleccionar todos» (73, sin ventanas), 2 añadidos a mano y paquete creado, vanilla con `mods` vacía conservada, cuadrícula a dos tamaños. Instalación real sin cambios.

## 2026-11-03 — CleanOrphans ya no toca carpetas mods ajenas (N-2)
Claude Code (Opus 5.5) para Juan · fix/clean-orphans-foreign · «test: CleanOrphans no debe tocar una carpeta mods ajena», «fix: CleanOrphans solo borra los temporales exactos de ModLoader», «test: temporal real con GUID de 32 hex y .bak ajeno intacto»
- `CleanOrphans` solo borra `pak01_dir.vpk.modloader-building` y los `.{nombre}.{guid32}.tmp` de AtomicFile para los tres archivos que ModLoader escribe en `mods`. Se elimina la rama que mandaba cualquier `*.tmp`/`*.bak` a la papelera: la función que creaba esos `.bak` solo existió en local de Eito y nunca se publicó.
- Alcance: Montar siempre; Desmontar solo con la línea marcada `Game mods // ModLoader` y una carpeta `mods` ajena (con línea sin marcar ya salía antes de `CleanOrphans`, queda una prueba de regresión).
- Validación: `dotnet test -c Release -p:EitoxCopyBuild=false` 316/316 tras integrar `main` (313 + 3 nuevas). Sin el arreglo fallan Montar, Desmontar con línea marcada y `CleanPackageTests`; la de línea sin marcar pasa. «Apartar paquete ajeno» sin tocar.
- Pendiente: revisión de Eito.

## 2026-11-03 — El mod que pierde un choque no deja piezas sueltas
Claude Code para Eito · main · «Paquete: quitar del mod perdedor las piezas del ítem que pierde» (motor tocado con autorización del dueño)
- `VersusPlanner.FindLeftovers` → `VersusPlan.Leftovers`: del mod que pierde un choque se quitan las demás piezas y la animación del modelo perdido (`v_knife.vvd`, `.ani`) y las texturas con el mismo nombre en esa carpeta (`knife.vtf` → `knife.vmt`, `knife_normal.vtf`). Se conservan sus otros ítems (`v_katana`, `knifeholder.vtf`) y todo lo que gana o comparte en otro choque.
- Motor: solo se pasa la lista. `VpkMerger.Plan/Merge` aceptan `leftOut` opcional; `InstallEngine.PlanMount/Mount` lo traducen de id a ruta. Transacción, respaldos y verificación sin cambios. Un paquete con archivos quitados siempre se reconstruye al aplicarlo.
- El resumen previo y la ventana «¿Qué prefieres ver?» explican qué se quita.
- Validación: `dotnet test` 312/312 (3 nuevas: plan, VPK combinado real y orden inverso). Comprobación de solo lectura con la biblioteca real: sus 2 choques actuales afectan a las 3 piezas completas, así que no sobra nada.

## 2026-11-03 — UX amigable: mapas bloqueados, filtros desplegables y límite suave
Claude Code para Eito · main · «ModLoader: UX amigable, mapas bloqueados y filtros desplegables»
- Sin cambios en `TransactionJournal`, `InstallEngine`, `VersusPlanner` ni `ModLoader.Vpk`.
- Mapas: `ModRecord.IsMap` (`.bsp` en `maps/`, `missions/` o mapa oficial reemplazado) los deja fuera de `VersusCompatible`: candado en la biblioteca, nunca en el paquete aunque el análisis sea «No determinado».
- «Seleccionar todos» además ignora los mods con VScript; el estado dice cuántos dejó (Host, scripts, locales).
- Ventana de elección: «¿Qué prefieres ver?», «Estos N mods cambian lo mismo…», botón «Elegir este», nota de que el otro sigue aportando el resto de sus archivos y aviso si se mezclan modelo y textura. Sin «VS», «Gana» ni «Conflicto».
- Barra lateral: Categorías, Compatibilidad y Origen en acordeones cerrados que muestran lo elegido; selección múltiple (O dentro de cada sección, Y entre secciones), y si no queda nada marcado vuelve a «Todos».
- Límite de 2,5 GB solo como aviso: naranja desde 2 GB, rojo desde 2,5 GB, aviso en el resumen; solo se bloquea por encima de 4 GB (límite del formato VPK). Botones masivos sin icono; mods marcados con advertencias en cian.
- No hecho: quitar del paquete los archivos sobrantes del mod que pierde (exige pasar un filtro a `InstallEngine.Mount` y `VpkMerger.Merge`, que no se podían tocar). «Dejar vanilla» ya borra solo los archivos de EITOX y la línea de `gameinfo.txt`; la carpeta `mods` solo desaparece si queda vacía.
- Validación: compilación sin avisos, `dotnet test` 309/309 (3 nuevas). Pasada con UI Automation sobre copia del juego: filtros múltiples (Armas + Personajes = 28), mapa con candado, «Seleccionar todos» (66 marcados) y ventana de elección. Instalación real sin cambios.

## 2026-11-03 — CI, global.json y .gitattributes
Claude Code (Opus 5.5) para Juan · chore/infra-ci · «docs: auditorías visibles y hallazgos abiertos en ESTADO.md», «chore: CI, global.json, .gitattributes y copia al Escritorio opcional»
- Auditorías en `docs/` y tabla de hallazgos abiertos (H-1…H-15, N-1…N-6) en `ESTADO.md`, sin corregirlos.
- CI en `windows-latest` (`dotnet test -c Release`), `global.json` con 10.0.403 y `latestFeature`, `.gitattributes` (conserva la regla LF de `.githooks/*`). La copia a `Escritorio\EITOX_Builds` pasa a opt-in con `EitoxCopyBuild=true`, que `build.ps1` pasa en su paso de pruebas; `build.ps1` usa `dotnet` del PATH.
- Sin commit de normalización: `git add --renormalize .` no cambia ningún archivo (el índice ya está en LF).
- Validación: `dotnet test -c Release -p:EitoxCopyBuild=false` 308/308; Escritorio sin cambios.
- Pendiente: un `dotnet build -c Release` a mano ya no copia al Escritorio; para eso, `-p:EitoxCopyBuild=true` o `build.ps1`.

## 2026-11-03 — gameinfo.txt conserva sus finales de línea
Claude Code (Opus 5.5) para Juan · fix/gameinfo-eol · «test: gameinfo con finales mezclados…», «fix: GameInfoEditor conserva el final de línea…», «test: StockGameInfo siempre en LF»
- `GameInfoEditor` guarda el final de cada línea; antes un `gameinfo.txt` con CRLF y LF mezclados volvía entero en CRLF al montar o desmontar. Prueba nueva de ida y vuelta byte a byte.
- `FakeSteam.StockGameInfo` en LF siempre: con `core.autocrlf=true` heredaba CRLF del `.cs` y `CustomGameInfoKeepsTheUsersLinesInPlace` fallaba (también en `main`).
- Validación: `dotnet test -c Release -p:EitoxCopyBuild=false` 308/308. La prueba nueva falla sin el arreglo del motor y pasa con él. `InstallEngine.cs` sin tocar.
- Pendiente: fusionar antes que `chore/infra-ci` (su `.gitattributes` saca los `.cs` en CRLF).

## 2026-11-03 — Sin coautoría de IA en commits
Claude Code para Juan · chore/sin-coautoria-ia · «Prohibir coautoría de IA en commits y PR» (sin merge)
- `attribution` vacío en `.claude/settings.json`, hook `.githooks/commit-msg` (LF por `.gitattributes`, modo 100755), workflow «Autoría de commits», regla en `AGENTS.md`, `CLAUDE.md`, `FLUJO_TRABAJO.md`, `README.md` y ADR 0003.
- Validación: hook probado en un repositorio desechable (2 trailers rechazados; normal, coautor humano, mención en el cuerpo y línea comentada aceptados). YAML válido; lógica simulada contra las ramas reales.
- Pendiente: los 23 commits existentes llevan el trailer; reescribirlos solo con autorización. Cada integrante debe correr `git config core.hooksPath .githooks`.

## 2026-11-03 — Rediseño visual del ModLoader
Claude Code (Opus 5.5) para Eito · main · «ModLoader: rediseño visual» (rebasado sobre «Activar hooks de Claude Code» de Juan)
- Motor intacto (`VersusPlanner`, `InstallEngine`). Cambios en vistas, ViewModels, `Theme.xaml` y las reglas de presentación de `PackageGuide`.
- Barra lateral única: Categorías, Compatibilidad (sustituye al desplegable), Origen (selector segmentado) y, abajo, «Ordenar por» y el interruptor «Ver solo marcados» (estilo `ToggleSwitch` nuevo en el tema). Se quitan los tres desplegables superiores; la cuadrícula es la vista por defecto.
- Barra inferior: «Crear paquete», «Actualizar paquete», «Dejar juego vanilla» (quita el paquete sin desmarcar nada) y «Ver conflictos», cada uno habilitado solo cuando tiene sentido.
- Límite de peso: 2,5 GB recomendado (`PackageGuide.MaxRecommendedBytes`), con botón (i) explicativo; por encima, la barra se pone roja y crear o actualizar se bloquea (también en el resumen). `VersusPlan.MaxPackageBytes` (4 GB, formato VPK) no se toca para no cambiar el motor.
- Conflictos: duelo de tarjetas grandes con «Mantener este»; la descartada se atenúa y se tacha. Rutas, consecuencias y orden de carga quedan en «Ver detalles técnicos» (cerrado por defecto).
- Advertencias de «Seleccionar todos»: ventana nueva `ModListWindow` con miniatura, título y píldora corta (sonido, efecto visual, revisar…); el motivo completo solo al pasar el ratón.
- Validación: compilación sin avisos, `dotnet test` 307/307. Pasada visual con UI Automation sobre copia del juego: filtros laterales, interruptor, aviso de límite, lista de advertencias, duelo de conflictos y habilitación de los cuatro botones. Instalación real sin cambios.
- Pendiente: probarlo en el juego real.

## 2026-11-03 — Hooks de Claude Code activados
Claude Code (Opus 5.5) para Juan · main · «Activar hooks de Claude Code»
- Nuevo `.claude/settings.json`: al empezar hace `git fetch` y `git status -sb`; al final de cada respuesta avisa si hay cambios sin commit. Cierra DU4.
- Validación: los dos comandos probados en Git Bash con el árbol limpio y con cambios. Que Claude Code los cargue se ve al abrir la próxima sesión.

## 2026-11-03 — Barra del paquete y selección inteligente
Claude Code (Opus 5.5) para Eito · main · «ModLoader: barra del paquete y selección inteligente» (local, sin push)
- Solo `LibraryViewModel.cs` y `LibraryPage.xaml`; `VersusPlanner` e `InstallEngine` sin tocar.
- Barra inferior según la referencia: «Seleccionar todos» (verde) y «Desmarcar todos» (rojo), «Peso del paquete» con barra y porcentaje, y botones grandes: principal (verde «Crear paquete de mods», azul «Actualizar paquete», rojo «Instalar Vanilla (Vaciar paquete)», apagado «Paquete al día») y «Ver conflictos de mods» (ámbar, con contador).
- Ninguno de los dos botones masivos toca los mods del paquete instalado; solo se quitan desmarcando su casilla. Al actualizar, los mods que ya estaban conservan su orden de carga y los nuevos van detrás.
- «Seleccionar todos» no marca mods con valores de juego (etiqueta nueva «Solo si eres Host»), locales ni incompatibles; el estado dice cuántos dejó sin marcar.
- Validación: compilación Release sin avisos, `dotnet test` 305/305. E2E con UI Automation sobre copia del juego (texto copiado, VPK enlazados, incluidos los `pak01` originales para comparar scripts): 66 marcados y «x3 DAMAGE» sin marcar como «Solo si eres Host»; crear → «Paquete al día»; los botones masivos respetan el paquete; desmarcar uno → «Actualizar»; desmarcar todos → «Instalar Vanilla», que quita el paquete y la carpeta `mods`. Instalación real sin cambios.
- Pendiente: probarlo en el juego real.

## 2026-11-03 — Paquete estricto y limpio (refactorización del ModLoader)
Claude Code (Opus 5.5) para Eito · main · «ModLoader: paquete estricto, limpio y protegido», «Bitácora: paquete estricto» (solo en local, **sin push** por petición del dueño)
- Selección: lo marcado es el paquete. Al cargar la biblioteca se marcan los mods montados; `Chosen()` devuelve solo lo marcado; ya no se resalta un mod por defecto al filtrar. Las casillas bloqueadas (instalado como local, mapa, campaña/VScript, dañado) muestran el motivo en lenguaje casual (`ModPresentation.LockReason`).
- «Crear e instalar paquete» = instalación limpia (`VersusPlanner.Plan(..., cleanInstall: true)`): el paquete se rehace solo con lo marcado y lo que sale vuelve a cargarse como antes. El ModLoader ya no guarda paquetes en «Paquetes de mods».
- Conflictos solo bajo demanda (botón «Conflictos»); nada se calcula al arrancar. Ventana de conflictos con «Resolver todo automáticamente» (gana el mod más completo) y «Priorizar más recientes».
- Motor: al montar o desmontar se retiran los `.tmp`/`.bak` huérfanos de `<juego>\mods` (los temporales propios se borran; los ajenos van a la papelera). Comprobado que el `pak01_dir.vpk` anterior no se copia a respaldos ni a la papelera.
- Barra de capacidad (ámbar >2 GB «Puede causar fallos de sonido», bloqueo >4 GB) y modo protegido: con L4D2 abierto el botón dice «Cierra L4D2 para instalar». «Jugar» único (`AppState.LaunchGameCommand`): solo con paquete instalado y el juego cerrado.
- Compilación: `dotnet build -c Release` deja la app en `Escritorio\EITOX_Builds\EITOX-<versión>` (desactivable con `-p:EitoxCopyBuild=false`); las carpetas `*_wpftmp` ya no se acumulan en `build/bin` (51 vacías eliminadas). Las versiones 0.1–0.4 ya estaban en `_archive/`.
- Validación: `dotnet test` 305/305 (7 nuevas en `CleanPackageTests`). E2E con UI Automation sobre una copia del juego (texto copiado, VPK con enlaces duros) y `MODLOADER_DATA` temporal: 68 mods, 2 conflictos resueltos en lote, paquete instalado, al reabrir los 68 salen marcados, sin temporales en `mods`; modo protegido probado con un proceso falso `left4dead2.exe`. Instalación real: solo lecturas, SHA-256 de `gameinfo.txt`, `addonlist.txt` y marcador iguales antes y después.
- Pendiente: probar a mano en el juego real; decidir si se publica (push) y si sube la versión.

## 2026-11-02 — Reorganización, documentación de comportamiento e ingeniería inversa
Claude Code (Opus 5.5) para Eito · main · «Reorganización (opción A)…», «Documentación: handoff, comportamiento, ingeniería inversa e informe», «Política de trabajo limpio y CHANGELOG»
- Reorganización sin mover código: builds antiguos, duplicados y copias paralelas a `_archive/`; material de DCE y registros de pruebas a `reference/` (ambos fuera de git). Detalle y forma de deshacerlo en `docs/MOVES_LOG.md`; copia previa en `_backup_2026-11-02_1512/` (local).
- Nuevos: `docs/EITOX_HANDOFF.md`, `EITOX_BEHAVIOR.md`, `EITOX_REVERSE_ENGINEERING.md`, `EITOX_REPORT.md`, `WORKFLOW.md`, `docs/examples/` (generados con el motor), `docs/screenshots/LEEME.md` y `CHANGELOG.md` (raíz).
- Validación: `dotnet build` sin errores y `dotnet test` 298/298 después de mover; los documentos se revisaron en busca de rutas personales y secretos (ninguno). No se tocó la instalación del juego.
- `CONTEXTO_PARA_CLAUDE.md` (raíz): contexto autocontenido para otro asistente. Su sección 5 documenta cuatro problemas aportados por el dueño con su causa probable en el código; **no se han reproducido**.
- `_backup_2026-11-02_1512` eliminado con autorización del dueño, tras comprobar que los 14 destinos están intactos (1,5 GB liberados).
- Pendiente: capturas de la app real; actualizar `docs/paridad.md` a la 0.5.0; decidir si el ejecutable y el instalador pasan a llamarse EITOX.

## 2026-11-01 — Vista en cuadrícula y barra del paquete compacta
Claude Code (Opus 5.5) para Eito · main · «EITOX 0.5.0: vista en cuadrícula y barra del paquete compacta»
- ModLoader: interruptor lista/cuadrícula (tarjetas con vista previa, casilla, favorito, distintivos, tamaño y estado; la lista sigue virtualizada) y barra del paquete en una sola línea.
- Validación: `dotnet test` 298/298; `build.ps1` completo (ejecutable autónomo e instalador 0.5.0 generados en local, **no publicados**); capturas en sandbox con `MODLOADER_DATA` revisadas. Instalación real: solo lecturas; `gameinfo.txt` igual por SHA-256.
- Aviso: `addonlist.txt` real cambió a las 16:31 tras un montaje hecho desde la app a las 16:27 (registros de EITOX); no lo causaron las pruebas.
- Pendiente: probar a mano la cuadrícula y el arrastre de prioridades con ratón; el commit anterior de esta sesión se creó con `git add -A` (solo contenía archivos propios), antes de existir estas reglas.

## 2026-11-01 — Flujo de trabajo en equipo
Claude Code (Opus 5.5) para Juan · main · ver el commit «Flujo de trabajo en equipo»
- Nuevos: `CLAUDE.md`, `AGENTS.md`, `AGENTES.md`, `ESTADO.md`, `DUDAS.md`, `docs-proyecto/` (LEEME, FLUJO_TRABAJO, PARA_JUAN_FLUJO, MENSAJE_EQUIPO) y esta bitácora.
- Validación: solo documentación; no se tocó código. `git fetch`/`push` comprobados.
- Pendiente: datos del equipo y hooks (DU1–DU4 en `DUDAS.md`).
