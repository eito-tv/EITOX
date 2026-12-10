# Hallazgos corregidos u obsoletos

Salieron de la tabla «Hallazgos abiertos» de [ESTADO.md](../../ESTADO.md) el 2026-11-26 para que ESTADO quede corto. Detalle de cada uno en [auditoria-2026-11-01-b.md](auditoria-2026-11-01-b.md) (H-*) y [auditoria-2026-11-03.md](auditoria-2026-11-03.md) (N-*); #26 es el issue de GitHub.

| Id | Hallazgo | Archivo |
|---|---|---|
| H-1 | **Corregido** (`fix/h1-remontaje-coherente`): un remontaje fallido dejaba el pak nuevo con el marcador antiguo | `src/ModLoader.Install/InstallEngine.cs` |
| H-2 | **Corregido** (`fix/h2-rollback-oculta-error`): `Dispose` ocultaba el error original; transacción `Pending` eterna | `src/ModLoader.Backup/TransactionJournal.cs` |
| H-3 | **Corregido** (`fix/h3-acceso-directo`): inyección de argumentos en el acceso directo | `src/ModLoader.App/ViewModels/PackagesViewModel.cs`, `App.xaml.cs` |
| H-6 | **Corregido** (`fix/h6-json-corrupto`): un JSON dañado tumbaba Paquetes y la Papelera | `Profile.cs`, `TrashBin.cs` |
| #26 | **Corregido** (`fix/26-json-internos`): `ownership.json` (u otro JSON interno) dañado impedía arrancar o se trataba como vacío y se sobrescribía | `OwnershipRegistry.cs`, `LibraryStore.cs`, `ProfileActivator.cs` |
| H-7 | **Corregido** (`fix/h7-readentry-limite`): `ReadEntry` sin límite de tamaño (memoria) | `src/ModLoader.Vpk/VpkArchive.cs` |
| H-10 | **Corregido** (#49, C12): el juego cerrado se vuelve a comprobar con el `OperationLock` ya tomado | `src/ModLoader.Install/InstallEngine.cs` |
| H-11 | **Obsoleto** (2026-11-13): «Guardar VTF» ya no existe en el código | `ToolsViewModel.cs` |
| H-12 | **Corregido** (`fix/nombres-seguros`): `ToSafeFileName` no evitaba nombres reservados de Windows | `ToSafeFileName` |
| H-13 | **Corregido** (`chore/version-0.6.0`): User-Agent con marcador sin rellenar | `ModLoaderContext.cs` |
| H-15 | **Corregido** (`chore/version-0.6.0`): versión escrita a mano en 4 sitios (queda un respaldo comentado en el `.iss`) | `Directory.Build.props`, `installer/ModLoader.iss`, `README.md`, User-Agent |
| N-2 | **Corregido** (`fix/clean-orphans-foreign`): `CleanOrphans` borraba en una carpeta `mods` ajena | `src/ModLoader.Install/InstallEngine.cs` |
| N-1 | **Corregido** (`fix/limite-paquete-unico`, #11): un solo par de umbrales en `VersusPlan` (aviso desde 2 GB, bloqueo por encima de 4 GB) para la interfaz, el acceso directo y el CLI; desaparece el 2,5 GB | `VersusPlanner.cs`, `PackageGuide.cs`, `App.xaml.cs`, CLI |
| N-3 | **Corregido** (`99feca5`): copiar la build al Escritorio solo pasa con `-p:EitoxCopyBuild=true` (lo pasa `build.ps1`) | `src/ModLoader.App/ModLoader.App.csproj` |
| N-4 | **Corregido** (#49, C3): la vigilancia del juego captura los errores de cada comprobación y sigue viva | `Shell.cs` |
| N-5 | **Corregido** (#49, I6): «Jugar» ya no exige paquete; basta con que el juego exista y esté cerrado | `Shell.cs` (`CanLaunch`) |
