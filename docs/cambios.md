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
