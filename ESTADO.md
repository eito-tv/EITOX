# Estado de EITOX

*Actualizado: 2026-11-26*

## Última sesión
- **2026-11-26 · Fallos visibles antes de la beta** (rama `fix/fallos-visibles-0-6-0`, sobre #55): Inicio y ModLoader cuentan igual los mods que funcionan en Versus (`ModPresentation.WorksInVersus`, con prueba); nombres completos en Glows y notas de los módulos a todo el ancho; textos que prometían guardar solo el paquete corregidos. El indicador FPS / GPU / CPU no es de EITOX: es la capa de estadísticas de la NVIDIA App (Alt+R).
- **2026-11-26 · Decisiones del issue #15** (rama `feat/decisiones-issue-15`, sobre #54): DU11 a DU15 cerradas y DU16 abierta (Juan) en [DUDAS.md](DUDAS.md); redes de Eito en `Branding.cs` y donaciones en pausa; «Cambiar modo de carga…» oculto en los paquetes Versus; nota en el ADR 0001. El hueco de la columna de donaciones lo quita #52.
- **2026-11-26 · Plan del rediseño «El Refugio» (0.7)** (rama `docs/plan-refugio-0.7`, sobre #53): decisiones de diseño de la 0.7 en [docs/planes/rediseno-refugio-0.7.md](docs/planes/rediseno-refugio-0.7.md) y DU5 a DU10 en [DUDAS.md](DUDAS.md). Licencias de las fuentes y contraste de la paleta comprobados. Solo documentos. #52 ya no tiene conflictos (merge de `main`, `66bf26d`).
- **2026-11-26 · Reorganización de la carpeta** (#53, rama `docs/reorganizar-carpeta`): un solo documento de contexto ([AGENTES.md](AGENTES.md)) con `CLAUDE.md` y `AGENTS.md` como entradas cortas; `docs/` agrupado en `auditorias/`, `planes/` y `referencia/`; bitácora dividida por mes ([docs/cambios/](docs/cambios/)); buzón del chat de planeación en `docs-proyecto/chat/` con su [guía](docs-proyecto/PARA_CHAT_FLUJO.md); `_archive` fuera del repositorio (`..\_archive-ModLoader\`). Sin cambios de código.
- **Falta:** revisión de Juan a este PR y a #52 (banner en pixel art). El que entre después se rebasa sobre `main`.

## Versión
- En `main`: **0.6.0-beta.1**, con la auditoría, las correcciones, el rendimiento y la concha renovada ya integrados (#49, #48, #47, #50). Respaldo previo a esa tanda: tag `pre-mejoras` (= `4c696ae`). Detalle en [docs/auditorias/auditoria-2026-11-13.md §6](docs/auditorias/auditoria-2026-11-13.md) y [docs/planes/plan-mejoras-2026-11-13.md](docs/planes/plan-mejoras-2026-11-13.md).
- `dotnet test`: 534/534 (2026-11-26).
- Publicada (instalador entregado a usuarios): **[sin anotar — rellenar al publicar]**.
- Ramas remotas ya contenidas en `main`: `feat/eitox-beta`, `feat/mejoras-profesionales`, `feat/rediseno-eitox`, `fix/activar-mods-versus`, `feat/herramientas-autoexec`, `feat/sprays-capas-marcos`. Pendiente decidir si se archivan como etiquetas `archivo/<rama>` y se borran.

## Issue #15 — checklist de la v0.6.0
- **Abiertas:** #11 (N-1, límite del paquete Versus), #13 (F-6, rutas y secretos en el historial), #17 (Sprays: de imagen a spray en 2 clics), #18 (constructor de autoexec) y #35 (pruebas manuales antes del release).
- **Cerradas** (casillas marcadas el 2026-11-26): #6 (H-3), #7 (H-1), #8 (H-2), #9 (H-6), #10 (H-7), #12 (H-14, carpeta de datos), #14 (F-8), #16 (limpieza de la interfaz) y #26.

## Siguiente paso: cerrar la v0.6.0
Checklist en el issue #15 (estado arriba).

**Pruebas a mano en el juego real** (#35, [auditoría §6.3](docs/auditorias/auditoria-2026-11-13.md)):
- Crear y actualizar un paquete desde la app, con la barra de progreso.
- «Vaciar papelera» (2,0 GB en el PC de Eito).
- Acceso directo de escritorio de un paquete.
- Recuperación de una operación interrumpida.

**Decisiones de Eito** (comentario del issue #15):
- #11 (N-1): límite del paquete Versus, aviso a 2,5 GB o bloqueo; hoy solo se bloquea a 4 GB.
- ~~`l4d2-banner.jpg`~~: resuelto en #52 (DU11, pendiente de revisión de Juan). Banner propio en pixel art (`banner-eitox.png`, propuesta C «Muro EITOX»). El JPG sigue en el historial (#13).
- ~~Redes sociales y donación~~: redes en `Branding.cs` y donaciones en pausa (DU12 y DU13).
- ~~Paquetes › «Cambiar modo de carga…»~~ (#16 fila 13): oculta en los paquetes Versus (DU14).
- ~~Herramientas › Mira y Cámara~~ (#16 filas 15 y 16): se muestran; comprobación en servidor oficial en #35 (DU15).
- Revisión en dos niveles (DU16): abierta, la responde Juan.

**Publicación:**
- #13 (F-6): rutas personales y secretos en el historial antes de hacer público el repositorio.
- Revisión de Juan a #49: P-3, P-4, P-6, P-7 y P-8 quedan para otro PR.

## Pendientes fuera de la v0.6.0
- Rediseño «El Refugio» (0.7): se construye después de publicar la beta 0.6.0, con un encargo por pantalla. Plan: [docs/planes/rediseno-refugio-0.7.md](docs/planes/rediseno-refugio-0.7.md).
- Paquete instalado sin guardar: desde `99feca5` (2026-11-03) «Crear paquete» en ModLoader ya no lo guarda en Paquetes (se quitó a propósito; ver F-8 en la auditoría del 2026-11-03). Hoy se guarda con «Guardar el paquete instalado». Meta 0.7: el paquete instalado siempre está guardado (DU9). Volver a guardarlo solo escribe en Modpacks: PR aparte con revisión de Juan.
- Textos cortados que quedan: la opción «Respuesta rápida» de LERP en Herramientas.
- Bug #38: Diagnóstico no avisa de un paquete montado con mods que ya no están en la biblioteca.
- E4 (escalado al 150 %), A16 (`GetPreviewAsync` y `DependencyResolver` sin uso), C1 (tamaño de `SprayCreatorViewModel`), E10 («Próximamente» de Inicio): [auditoría §6.3](docs/auditorias/auditoria-2026-11-13.md).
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
| N-1 | Límite de 2,5 GB solo en la interfaz (acceso directo y CLI usan 4 GB). Decisión pendiente en #11 | `App.xaml.cs`, CLI, `InstallEngine.Mount` |
| N-3 | Cada build Release toca el Escritorio | `src/ModLoader.App/ModLoader.App.csproj` |
| N-6 | La barra de peso suma lo que no entrará en el paquete | `LibraryViewModel.cs` |
