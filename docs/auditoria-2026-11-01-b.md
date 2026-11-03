# Auditoría integral — EITOX (ModLoader L4D2) — 2026-11-01

Repo: `https://github.com/eito-tv/EITOX` · clonado en `C:\modloader-eitox\EITOX` · rama `main` @ `3bd4e51` (v0.5.0)

## Alcance y método
- Lectura del código del núcleo: `Core`, `Backup` (diario, bloqueo, respaldos, papelera), `Install` (InstallEngine, descargas), `Vpk`, `Modpacks`, `Library` (escáner, Workshop), `Services`, arranque de la App y accesos directos.
- **No se compiló ni se ejecutaron las pruebas:** en esta máquina hay runtimes de .NET pero **ningún SDK** (`dotnet --info` → "No SDKs were found"). Todo lo de abajo sale de leer el código; los puntos marcados *(verificar)* necesitan una prueba.
- Ya existe una auditoría previa en `docs/auditoria-2026-11-01.md` (A1–A10, B1, corregidos según ese documento). Este informe no la repite: añade lo que esa auditoría no cubre.

## Resumen
| | |
|---|---|
| Stack | C# / .NET 10, WPF + CommunityToolkit.Mvvm, xUnit, Inno Setup |
| Tamaño | 137 archivos, ~23 k líneas, 15 proyectos, 246 pruebas `[Fact]/[Theory]` |
| Arquitectura | Por capas (ADR 0002), fachada única `ModLoaderContext`, transacciones con diario y respaldos SHA-256. Bien pensada |
| Calidad | Alta: `Nullable`, `TreatWarningsAsErrors`, `AnalysisLevel latest-recommended`, escrituras atómicas, `PathGuard` en entradas no confiables |
| Mayor riesgo técnico | Coherencia del paquete Versus cuando un remontaje falla a mitad (H-1) |
| Mayor riesgo para trabajar en paralelo | No hay CI, ni `global.json`, ni flujo de PR. Commits muy grandes en un solo día |

## Hallazgos

### Alta
**H-1. Si un remontaje falla, el `pak01_dir.vpk` nuevo queda puesto y el marcador sigue siendo el antiguo.** `src/ModLoader.Install/InstallEngine.cs:693-749`
El paso «combinar y verificar VPK» sustituye el pak (`File.Move(building, pak, overwrite: true)`), y a propósito no lo respalda (A2). Si después falla `addonlist`, el marcador o `gameinfo`, la reversión restaura `gameinfo.txt` y `addonlist.txt`, pero el pak nuevo se queda. Si ya estaba montado, la línea `Game mods` sigue en `gameinfo`: **el juego carga el conjunto nuevo mientras EITOX muestra como montado el antiguo** (el marcador viejo dice otros `ModIds`).
→ Arreglo mínimo: escribir el pak **al final** (construir en `.modloader-building`, hacer los pasos de `addonlist`, marcador y `gameinfo`, y solo después el `File.Move`). O, en caso de fallo, borrar el pak y el marcador para que el estado quede «no montado» de forma coherente.

**H-2. Una excepción en `Transaction.Dispose` oculta el error original, y una transacción sin respaldo queda «Pending» para siempre.** `src/ModLoader.Backup/TransactionJournal.cs:99-114, 220-232`
`Dispose` llama a `RollbackCore`. Si falla (respaldo podado o dañado, archivo bloqueado), lanza una excepción desde `Dispose`, que **reemplaza** la que causó la reversión; el usuario y el registro ven el error equivocado. Si el conjunto de respaldo no existe, `RollbackCore` lanza antes de marcar el registro como `RolledBack`, así que cada arranque vuelve a ofrecer «Operación interrumpida» y vuelve a fallar.
→ En `Dispose`, capturar el fallo de la reversión, registrarlo y no relanzarlo (o envolver ambos en `AggregateException`). Si falta el respaldo, marcar el registro como `RolledBack` o `Abandoned` con un aviso.

**H-3. Inyección de argumentos en el acceso directo a partir de nombres de paquete importados.** `src/ModLoader.App/ViewModels/PackagesViewModel.cs:453` + `App.xaml.cs:28,147`
Los argumentos se forman como `$"--activate-package \"{card.Name}\" --launch"` y no se valida el nombre en ningún sitio. Un `.mlpack` puede traer un `Name` como `x" --render-icon "C:\…\archivo`. Como `--render-icon` se evalúa **primero** en `OnStartup`, al abrir ese acceso directo se sobrescribe un archivo cualquiera con un ICO. Requiere importar un paquete malicioso y crear su acceso directo, pero destruye datos. Con un nombre que contenga `"` o termine en `\`, el acceso directo falla aunque no haya mala intención.
→ Rechazar `"` (y los caracteres de control) en los nombres de paquete, en `ProfileStore.Save` o en `PackArchive.Validate`. Mejor todavía: pasar al acceso directo el nombre de archivo saneado o un id, no el nombre visible. Y solo atender `--render-icon` cuando sea el único argumento.

### Media
**H-4. El registro de propiedad se escribe fuera de la transacción.** `InstallEngine.cs:214, 320, 406-412, 758-760, 829`
`ownership.Register`, `SetPackage` y `AddLocalCopy` escriben en disco antes del `Commit`, y en `Unmount` se ejecuta `SetPackage(null)` antes de confirmar. Si el proceso se corta entre esa escritura y el `Commit`, la reversión deja los archivos del juego como estaban, pero el registro ya cambió (por ejemplo, un archivo «propio» que no existe, o un paquete que ya no consta como propio y deja de poder desmontarse sin intervención).
→ Hacer estas escrituras dentro de un `tx.Step` y guardar su estado en el respaldo (`ownership.json` en `filesToModify`).

**H-5. Importar un `.mlpack` puede dejar archivos huérfanos o chocar de nombre.** `src/ModLoader.Modpacks/PackArchive.cs:197-243`
- Si el manifiesto repite un `FileName`, `ExtractToFile(overwrite:false)` lanza una `IOException`. No se captura ni se limpia, así que los VPK ya extraídos quedan en `Storage\packs\…` sin perfil asociado.
- `ToSafeFileName` trunca a 80 caracteres: dos nombres largos distintos pueden compartir carpeta en `packs/`.
- `Validate` confía en `e.Length` (tamaño declarado en la cabecera ZIP) para el límite de 16 GB *(verificar si .NET 10 corta la lectura en el tamaño declarado)*.
→ Rechazar nombres duplicados en `Validate`, envolver la extracción en `try` y limpiar ante cualquier excepción, y usar una carpeta con GUID.

**H-6. Un JSON dañado tumba la página entera.** `Profile.cs:75-81` (`ProfileStore.List`/`Find`), `TrashBin.cs:46-50` (`List`)
No capturan `JsonException`; `BackupStore.List` sí lo hace. Un solo `profiles/*.json` o `trash/*/item.json` corrupto rompe Paquetes, la activación desde el acceso directo o la Papelera.
→ Aplicar el mismo `try/catch` + `log` que ya usa `BackupStore.List`.

**H-7. Un VPK manipulado puede agotar la memoria.** `src/ModLoader.Vpk/VpkArchive.cs:198-204`
`ReadEntry` reserva `entry.TotalLength` (hasta unos 4 GB) sin límite. Lo usan la extracción de vistas previas (`LibraryScanner.cs:169`), `AddonInfo.cs:26` y varias rutas de `VersusClassifier` (solo una limita a 4 MB). Un addon del Workshop con una entrada `addoninfo.txt` o de imagen enorme cuelga o cierra la app al escanear.
→ Añadir `ReadEntry(entry, maxBytes)` y usarlo en todos los puntos de llamada (por ejemplo, 1 MB para texto y 16 MB para imágenes).

**H-8. La papelera crece sin límite.** `TrashBin.cs`
Al tomar una carpeta `mods` ajena, su `pak01_dir.vpk` (unos 2 GB en la instalación real, H9) va a la papelera. Si `%LOCALAPPDATA%` está en otro disco, además se copia entero. No hay cuota ni caducidad: solo se purga a mano.
→ Avisar del tamaño en Diagnóstico y ofrecer «vaciar elementos de más de N días».

**H-9. Restos de descargas y caché.** `WorkshopDownloader.cs:41-61`, `WorkshopClient.cs:68-95`
- Si se cancela o falla la red, el `.part` queda en `Storage\downloads`.
- La vista previa del Workshop se guarda en caché para siempre (`File.Exists` → la devuelve) y no se refresca aunque el autor la cambie.
- `ReadAsByteArrayAsync` sin `Content-Length` puede almacenar hasta el límite de `HttpClient` antes de comprobar el máximo.
→ Usar `try/finally` para borrar el `.part`, invalidar la caché con `time_updated` y leer por stream con tope.

### Baja
- **H-10.** `EnsureGameClosed()` se comprueba antes de tomar el `OperationLock` (pequeña ventana TOCTOU, `InstallEngine.cs:196…`). Volver a comprobarlo dentro de `Begin` cuesta una línea.
- **H-11.** «Guardar VTF» sobrescribe el `.vmt` vecino sin preguntar (`ToolsViewModel.cs:294-295`).
- **H-12.** `ToSafeFileName` no evita nombres reservados de Windows (`CON`, `NUL`, `COM1`…) para paquetes y presets.
- **H-13.** User-Agent con un marcador sin rellenar: `ModLoader/0.5 (+https://github.com/)` (`ModLoaderContext.cs:216`).
- **H-14.** La marca está mezclada: la UI dice EITOX, pero el instalador, el `AppId`, el mutex, `%LOCALAPPDATA%\ModLoader`, `Product` y el README dicen ModLoader. **Ojo:** renombrar la carpeta de datos dejaría inaccesibles los respaldos y la línea base existentes; si se cambia, hace falta migrarlos.
- **H-15.** La versión está escrita a mano en 4 sitios (`Directory.Build.props`, `installer/ModLoader.iss`, `README.md`, User-Agent). El README menciona una carpeta `config/` que no existe.

## Riesgos para trabajar a la par
| Riesgo | Por qué importa | Acción mínima |
|---|---|---|
| **Sin CI** | Nadie sabe si `main` compila o pasa las 246 pruebas tras un push del otro | `.github/workflows/ci.yml` en `windows-latest`: `dotnet test ModLoader.sln -c Release` en cada PR |
| **Sin `global.json`** | El proyecto exige .NET 10 SDK; cada uno puede compilar con un SDK distinto (y aquí no hay ninguno) | `global.json` con `"version": "10.0.xxx", "rollForward": "latestFeature"` |
| **`build.ps1` con ruta fija** | `C:\Program Files\dotnet\dotnet.exe` falla en otras máquinas | Usar `dotnet` del PATH |
| **Sin `.gitattributes`** | Hay archivos con BOM y sin BOM; con dos personas en Windows, el `autocrlf` de cada uno ensucia los diffs | `* text=auto eol=crlf` + `*.png binary` etc. |
| **Archivos «imán» de conflictos** | `LibraryViewModel.cs` (991 líneas), `InstallEngine.cs` (946), `Theme.xaml` (715), `LibraryPage.xaml` (605) | Repartiros el trabajo por proyecto o capa; si los dos tocáis estos archivos, PR pequeños y rebase frecuente |
| **Commits gigantes** | 7 commits en un día, alguno con miles de líneas; imposible revisar o revertir por partes | Una rama por cambio, PR a `main`, protección de rama (exigir CI verde) |
| **Ramas viejas** | `feat/rediseno-eitox` es idéntica a `main` y `fix/activar-mods-versus` ya está fusionada | Borrarlas en el remoto |
| **Datos compartidos** | Las pruebas manuales tocan `%LOCALAPPDATA%\ModLoader` y la instalación real | Usar siempre `MODLOADER_DATA=<carpeta>` y una copia del juego para probar; ya está soportado |

## Lo que está bien (no tocar)
- Diario de transacciones con bloqueo entre procesos, respaldos verificados por SHA-256 y línea base intocable.
- `PathGuard` aplicado en todas las entradas no confiables (ZIP, manifiestos, portadas) y en las escrituras dentro del juego.
- Descarga del Workshop solo por HTTPS, con verificación de tamaño, estructura y CRC antes de instalar.
- Nunca sobrescribe addons ajenos, y lo del Workshop se deja a Steam.
- Documentación de decisiones (ADR) y hallazgos con su forma de verificación: muy por encima de la media.

## Prioridad sugerida
1. CI + `global.json` + `.gitattributes` (lo que permite trabajar en paralelo sin pisarse).
2. H-1, H-2, H-3.
3. H-6 y H-7 (robustez ante datos externos).
4. H-4, H-5, H-8, H-9.
5. Los de prioridad baja, cuando se toque ese código.
