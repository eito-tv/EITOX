# Estado de EITOX

*Actualizado: 2026-11-27*

## Menú principal (en curso)
- Imagen (#57) y video (#58) fusionados en `main`; Eito los probó en el juego el 2026-11-27.
- Editor (rama `feat/menu-principal-editor`): sección renombrada a «Menú principal» con pestañas «Fondo» e «Íconos»; editor con vista previa y esquema del menú; salida a lados múltiplos de 16 contra la franja verde. **Falta que Eito confirme en el juego** con `Escritorio\EITOX_Builds\pruebas-menu-principal\` (sin franja con 1920x1088, y el brillo de la carta de grises).
- Varios fondos y videos (rama `feat/menu-principal-videos`, sobre #60): hasta 5 fondos repartidos entre los 5 archivos, tramo de video elegido con miniaturas, niveles Ligero/Equilibrado/Máxima medidos con SSIM, siempre 30 fps y fundido en el bucle. **Falta que Eito lo pruebe en el juego** (un tramo exacto de un video de 1 minuto y que solo salgan sus fondos).
- Íconos de los modos (rama `feat/menu-principal-iconos`, sobre #61): pestaña «Íconos» con los 10 íconos del juego, cambiar, revertir uno o todos; addon propio `addons\eitox_menu_iconos.vpk` que la biblioteca no lista (los paquetes no lo desactivan). **Falta que Eito lo vea en el juego.**

## Fondos del menú (historial)
- PR 1 (imágenes), rama `feat/fondos-menu-imagen`: sección «Fondos» debajo de Sprays; imagen → Bink 1 (`/Bink1Old`, «BIKi», el formato de los fondos del juego) con RAD Video Tools, aplicar con copia única de los originales, detectar si Steam los devolvió y «Volver al fondo original». Probado en sandbox con los fondos reales del juego copiados; **falta la prueba de Eito en el juego** (menú principal y selección de partida).
- PR 2 (videos), rama `feat/fondos-menu-video` (sobre el PR 1): MP4, MOV, M4V, WMV y AVI directamente con RAD (sin ffmpeg); 16:9 central, máximo 1920x1080 y 30 fps, primeros 60 s con aviso, sin sonido y una velocidad de datos que lo deja bajo 100 MB (recompresión con aviso si se pasa). **Falta la prueba de Eito en el juego.**

## Versión
- En `main`: **0.6.0-beta.1**, con la auditoría, las correcciones, el rendimiento y la concha renovada ya integrados (#49, #48, #47, #50). Respaldo previo a esa tanda: tag `pre-mejoras` (= `4c696ae`). Detalle en [docs/auditoria-2026-11-13.md §6](docs/auditoria-2026-11-13.md) y [docs/plan-mejoras-2026-11-13.md](docs/plan-mejoras-2026-11-13.md).
- `dotnet test`: 534/534 (2026-11-22).
- Publicada (instalador entregado a usuarios): **[sin anotar — rellenar al publicar]**.
- Ramas remotas ya contenidas en `main`: `feat/eitox-beta`, `feat/mejoras-profesionales`, `feat/rediseno-eitox`, `fix/activar-mods-versus`, `feat/herramientas-autoexec`, `feat/sprays-capas-marcos`. Pendiente decidir si se archivan como etiquetas `archivo/<rama>` y se borran.

## Siguiente paso: cerrar la v0.6.0
Checklist en el issue #15 (sus casillas de H-1, H-2, H-3, H-6, H-7 y #12 están sin marcar aunque ya están corregidas).

**Pruebas a mano en el juego real** (#35, [auditoría §6.3](docs/auditoria-2026-11-13.md)):
- Crear y actualizar un paquete desde la app, con la barra de progreso.
- «Vaciar papelera» (2,0 GB en el PC de Eito).
- Acceso directo de escritorio de un paquete.
- Recuperación de una operación interrumpida.

**Decisiones de Eito** (comentario del issue #15):
- #11 (N-1): límite del paquete Versus, aviso a 2,5 GB o bloqueo; hoy solo se bloquea a 4 GB.
- ~~`l4d2-banner.jpg`~~: resuelto en #52 (pendiente de revisión de Juan). Banner propio en pixel art (`banner-eitox.png`, propuesta C «Muro EITOX»). El JPG sigue en el historial (#13).
- URL de donación y redes sociales para `Branding.cs` (los botones están ocultos sin ellas).
- Paquetes › «Cambiar modo de carga…» (#16 fila 13): mantener el modo Addons o quitarlo.
- Herramientas › Mira y Cámara (#16 filas 15 y 16): verificarlas en el juego u ocultarlas en la v0.6.0.

**Publicación:**
- #13 (F-6): rutas personales y secretos en el historial antes de hacer público el repositorio.
- Revisión de Juan a #49: P-3, P-4, P-6, P-7 y P-8 quedan para otro PR.

## Pendientes fuera de la v0.6.0
- Bug #38: Diagnóstico no avisa de un paquete montado con mods que ya no están en la biblioteca.
- E4 (escalado al 150 %), A16 (`GetPreviewAsync` y `DependencyResolver` sin uso), C1 (tamaño de `SprayCreatorViewModel`), E10 («Próximamente» de Inicio): [auditoría §6.3](docs/auditoria-2026-11-13.md).
- E-8 (descarga del modelo a un servicio) y E-18 (probar en partida), de #48.
- Mejoras abiertas: #19 perfiles de juego, #21 guardado manual de paquetes, #22 disposición de Herramientas.
- Fallos y parciales de la auditoría: [docs/auditoria-2026-11-01.md](docs/auditoria-2026-11-01.md).
- Desconocidos técnicos que requieren partida en línea (D1/D2, D3, D5, D6): [docs/hallazgos.md](docs/hallazgos.md).
- Funciones 🟡 y ⏸ frente a la referencia: [docs/paridad.md](docs/paridad.md).
- Decisiones del equipo: [DUDAS.md](DUDAS.md).

## Hallazgos abiertos
Registrados, sin corregir salvo los marcados como «Corregido». Detalle en [docs/auditoria-2026-11-01-b.md](docs/auditoria-2026-11-01-b.md) (H-*) y [docs/auditoria-2026-11-03.md](docs/auditoria-2026-11-03.md) (N-*).

| Id | Hallazgo | Archivo |
|---|---|---|
| H-1 | **Corregido** (`fix/h1-remontaje-coherente`): un remontaje fallido dejaba el pak nuevo con el marcador antiguo | `src/ModLoader.Install/InstallEngine.cs` |
| H-2 | **Corregido** (`fix/h2-rollback-oculta-error`): `Dispose` ocultaba el error original; transacción `Pending` eterna | `src/ModLoader.Backup/TransactionJournal.cs` |
| H-3 | **Corregido** (`fix/h3-acceso-directo`): inyección de argumentos en el acceso directo | `src/ModLoader.App/ViewModels/PackagesViewModel.cs`, `App.xaml.cs` |
| H-4 | Registro de propiedad fuera de la transacción (issue #31) | `src/ModLoader.Install/InstallEngine.cs` |
| H-5 | Importar `.mlpack` con nombres duplicados deja huérfanos | `src/ModLoader.Modpacks/PackArchive.cs` |
| H-6 | **Corregido** (`fix/h6-json-corrupto`): un JSON dañado tumbaba Paquetes y la Papelera | `Profile.cs`, `TrashBin.cs` |
| #26 | **Corregido** (`fix/26-json-internos`): `ownership.json` (u otro JSON interno) dañado impedía arrancar o se trataba como vacío y se sobrescribía | `OwnershipRegistry.cs`, `LibraryStore.cs`, `ProfileActivator.cs` |
| H-7 | **Corregido** (`fix/h7-readentry-limite`): `ReadEntry` sin límite de tamaño (memoria) | `src/ModLoader.Vpk/VpkArchive.cs` |
| H-8 | Papelera sin límite. Parcial (#49, C11): muestra su tamaño y se vacía con confirmación; sin borrado automático a propósito | `TrashBin.cs` |
| H-9 | Restos `.part` y caché de vistas previas | `WorkshopDownloader.cs`, `WorkshopClient.cs` |
| H-10 | **Corregido** (#49, C12): el juego cerrado se vuelve a comprobar con el `OperationLock` ya tomado | `src/ModLoader.Install/InstallEngine.cs` |
| H-11 | **Obsoleto** (2026-11-13): «Guardar VTF» ya no existe en el código | `ToolsViewModel.cs` |
| H-12 | **Corregido** (`fix/nombres-seguros`): `ToSafeFileName` no evitaba nombres reservados de Windows | `ToSafeFileName` |
| H-13 | **Corregido** (`chore/version-0.6.0`): User-Agent con marcador sin rellenar | `ModLoaderContext.cs` |
| H-14 | Marca mezclada EITOX / ModLoader | instalador, `AppId`, mutex, `Product`, README |
| H-15 | **Corregido** (`chore/version-0.6.0`): versión escrita a mano en 4 sitios (queda un respaldo comentado en el `.iss`) | `Directory.Build.props`, `installer/ModLoader.iss`, `README.md`, User-Agent |
| N-1 | Límite de 2,5 GB solo en la interfaz (acceso directo y CLI usan 4 GB). Decisión pendiente en #11 | `App.xaml.cs`, CLI, `InstallEngine.Mount` |
| N-2 | **Corregido** (`fix/clean-orphans-foreign`): `CleanOrphans` borraba en una carpeta `mods` ajena | `src/ModLoader.Install/InstallEngine.cs` |
| N-3 | Cada build Release toca el Escritorio | `src/ModLoader.App/ModLoader.App.csproj` |
| N-4 | **Corregido** (#49, C3): la vigilancia del juego captura los errores de cada comprobación y sigue viva | `Shell.cs` |
| N-5 | **Corregido** (#49, I6): «Jugar» ya no exige paquete; basta con que el juego exista y esté cerrado | `Shell.cs` (`CanLaunch`) |
| N-6 | La barra de peso suma lo que no entrará en el paquete | `LibraryViewModel.cs` |
