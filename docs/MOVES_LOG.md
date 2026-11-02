# Registro de movimientos

Reorganización de la carpeta de trabajo (opción A: el código no se mueve). Las rutas personales se escriben como `%USERPROFILE%`; `<repo>` es la carpeta del repositorio.

## 2026-11-02 — Opción A

**Antes de mover:** repositorio limpio y al día con `origin/main` (`524df59`). Copia completa de todo lo que se movía en `<repo>\_backup_2026-11-02_1512\` (14 elementos, comprobados por número de archivos y bytes).

**Destinos fuera de git** (añadidos a `.gitignore`): `_archive/`, `_backup_*/` y `reference/`. Así no se suben binarios de terceros, copias del juego ni versiones antiguas.

| # | Origen | Destino | Archivos | Tamaño | Motivo |
|---|---|---|---:|---:|---|
| 1 | `<repo>\build\anterior\0.1.0` | `<repo>\_archive\2026-11-02_builds-anteriores\0.1.0` | 4 | 270,1 MB | Copia manual de una versión antigua; git guarda el historial |
| 2 | `<repo>\build\anterior\0.2.0` | `…\2026-11-02_builds-anteriores\0.2.0` | 5 | 270,3 MB | Ídem |
| 3 | `<repo>\build\anterior\0.3.0` | `…\2026-11-02_builds-anteriores\0.3.0` | 4 | 271,6 MB | Ídem |
| 4 | `<repo>\build\installer\ModLoader-Setup-0.2.0.exe` | `…\2026-11-02_builds-anteriores\duplicados\` | 1 | 65,5 MB | Idéntico (SHA-256) al de `anterior\0.2.0` |
| 5 | `<repo>\build\installer\ModLoader-Setup-0.3.0.exe` | `…\2026-11-02_builds-anteriores\duplicados\` | 1 | 66,2 MB | Idéntico (SHA-256) al de `anterior\0.3.0` |
| 6 | `<repo>\build\installer\ModLoader-Setup-0.4.0.exe` | `…\2026-11-02_builds-anteriores\0.4.0\` | 1 | 66,2 MB | Versión antigua |
| 7 | `<repo>\logs\screenshots` | `<repo>\_archive\2026-11-02_capturas-0.1\screenshots` | 6 | 0,6 MB | Capturas de la 0.1 |
| 8 | `%USERPROFILE%\Downloads\Software Eito Mod loader\analisis_DCE_Mods_Loader` | `<repo>\reference\DCE\analisis` | 2.378 | 295,8 MB | Material de ingeniería inversa en la carpeta vigente |
| 9 | `%USERPROFILE%\Downloads\Software Eito Mod loader\original-referencia` | `<repo>\reference\DCE\instalador-original` | 1 | 101,3 MB | Ídem |
| 10 | `%USERPROFILE%\Downloads\Software Eito Mod loader\respaldos_juego` | `<repo>\reference\pruebas-juego` | 9 | 0,1 MB | Registros de las pruebas en el juego (H12, H14) |
| 11 | `%USERPROFILE%\Downloads\DCE_Mods_Loader_Setup.exe` | `<repo>\_archive\2026-11-02_duplicados\` | 1 | 101,3 MB | Idéntico (SHA-256) al del punto 9 |
| 12 | `%USERPROFILE%\Downloads\DCE MODPACK VERSUS SIMPLE.dcepack` | `<repo>\reference\DCE\ejemplos\` | 1 | 0,1 MB | Ejemplo real del formato del original |
| 13 | `%USERPROFILE%\Desktop\EITOX` | `<repo>\_archive\2026-11-02_copias-paralelas\Desktop-EITOX` | 45 | 0,1 MB | Copia paralela: git de la 0.1 solo con documentación, nunca publicado |
| 14 | `%USERPROFILE%\Downloads\Mod loader EITOX zip` | `<repo>\_archive\2026-11-02_copias-paralelas\Mod loader EITOX zip` | 9 | 0,05 MB | Duplicado de esa documentación (carpeta y `.zip`) |

**Ediciones (no de código):** `.gitignore`, y la ruta del informe técnico en `docs/paridad.md` y `docs/adr/0001-stack-y-decisiones-base.md`.

**Sin mover:** `src/`, `tests/`, `ModLoader.sln`, `build.ps1`, `installer/`, `assets/`, `config/`, los documentos del equipo, `build\bin`, `build\obj`, `build\publish` e `build\installer\ModLoader-Setup-0.5.0.exe` (vigentes), los datos de usuario de EITOX y la instalación del juego. Quedan vacías y sin borrar `<repo>\build\anterior` y la carpeta de trabajo de Downloads.

**Verificación:** `dotnet build` sin errores y `dotnet test` 298/298 después de mover.

**Cómo deshacerlo:** devolver cada destino de la tabla a su origen (`Move-Item`). La copia previa `_backup_2026-11-02_1512` se eliminó el 2026-11-02 con autorización del dueño, después de comprobar que los 14 destinos coincidían con ella en número de archivos y bytes.
