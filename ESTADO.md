# Estado de EITOX

*Actualizado: 2026-11-13*

## Versión
- En `main`: **0.6.0-beta.1** (tag `pre-mejoras`). En `feat/mejoras-profesionales` (PR #49): auditoría, correcciones, rendimiento y concha renovada, que entran en **0.6.0** (ver `docs/auditoria-2026-11-13.md` §6 y `docs/plan-mejoras-2026-11-13.md`).
- Publicada (instalador entregado a usuarios): **[sin anotar — rellenar al publicar]**.
- Ramas remotas `feat/rediseno-eitox` y `fix/activar-mods-versus` ya están integradas en `main`.

## Pendientes
- Fallos y parciales de la auditoría: [docs/auditoria-2026-11-01.md](docs/auditoria-2026-11-01.md).
- Pendientes de la auditoría del 2026-11-13 (pruebas a mano en el juego real, escalado 150 %, código sin uso): [docs/auditoria-2026-11-13.md §6.3](docs/auditoria-2026-11-13.md).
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
| H-4 | Registro de propiedad fuera de la transacción | `src/ModLoader.Install/InstallEngine.cs` |
| H-5 | Importar `.mlpack` con nombres duplicados deja huérfanos | `src/ModLoader.Modpacks/PackArchive.cs` |
| H-6 | **Corregido** (`fix/h6-json-corrupto`): un JSON dañado tumbaba Paquetes y la Papelera | `Profile.cs`, `TrashBin.cs` |
| #26 | **Corregido** (`fix/26-json-internos`): `ownership.json` (u otro JSON interno) dañado impedía arrancar o se trataba como vacío y se sobrescribía | `OwnershipRegistry.cs`, `LibraryStore.cs`, `ProfileActivator.cs` |
| H-7 | **Corregido** (`fix/h7-readentry-limite`): `ReadEntry` sin límite de tamaño (memoria) | `src/ModLoader.Vpk/VpkArchive.cs` |
| H-8 | Papelera sin límite | `TrashBin.cs` |
| H-9 | Restos `.part` y caché de vistas previas | `WorkshopDownloader.cs`, `WorkshopClient.cs` |
| H-10 | TOCTOU: juego cerrado se comprueba antes del `OperationLock` | `src/ModLoader.Install/InstallEngine.cs` |
| H-11 | **Obsoleto** (2026-11-13): «Guardar VTF» ya no existe en el código | `ToolsViewModel.cs` |
| H-12 | **Corregido** (`fix/nombres-seguros`): `ToSafeFileName` no evitaba nombres reservados de Windows | `ToSafeFileName` |
| H-13 | **Corregido** (`chore/version-0.6.0`): User-Agent con marcador sin rellenar | `ModLoaderContext.cs` |
| H-14 | Marca mezclada EITOX / ModLoader | instalador, `AppId`, mutex, `Product`, README |
| H-15 | **Corregido** (`chore/version-0.6.0`): versión escrita a mano en 4 sitios (queda un respaldo comentado en el `.iss`) | `Directory.Build.props`, `installer/ModLoader.iss`, `README.md`, User-Agent |
| N-1 | Límite de 2,5 GB solo en la interfaz (acceso directo y CLI usan 4 GB) | `App.xaml.cs`, CLI, `InstallEngine.Mount` |
| N-2 | **Corregido** (`fix/clean-orphans-foreign`): `CleanOrphans` borraba en una carpeta `mods` ajena | `src/ModLoader.Install/InstallEngine.cs` |
| N-3 | Cada build Release toca el Escritorio | `src/ModLoader.App/ModLoader.App.csproj` |
| N-4 | La vigilancia del juego puede morir sin avisar | `Shell.cs` |
| N-5 | «Jugar» exige tener paquete | `CanLaunch` |
| N-6 | La barra de peso suma lo que no entrará en el paquete | `LibraryViewModel.cs` |
