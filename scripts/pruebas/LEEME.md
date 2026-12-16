# Kit de pruebas manuales (issue #35)

Scripts de PowerShell para las pruebas manuales antes del release. Funcionan en Windows PowerShell 5.1 y en PowerShell 7.

**Regla de oro: nunca sobre la instalación real.** Se trabaja con una **copia** de la carpeta del juego y con una carpeta de datos de EITOX nueva. Los scripts solo **leen** el juego. Solo escriben en la carpeta de la sesión: `datos` (`EITOX_DATA`) y `fotos`.

| Script | Qué hace |
|---|---|
| `preparar.ps1 -Juego <copia>` | Crea la sesión, fija `EITOX_DATA` (y `MODLOADER_DATA` con la misma carpeta), `L4D2_DIR` y `EITOX_PRUEBAS_FOTOS` **en esa ventana**, toma la foto inicial y dice cómo lanzar EITOX (`-Lanzar` lo lanza). Se niega a seguir con una ruta dentro de `steamapps\common`, salvo con `-AceptoRiesgo`. |
| `foto.ps1 [-Nombre tras-montar]` | Nueva foto: SHA-256 y tamaño de `gameinfo.txt`, `addonlist.txt`, `cfg\autoexec.cfg` y de todo `mods\` (en la raíz del juego, junto a `left4dead2`: ahí monta EITOX el pak), `modloader_mount\` (la carpeta antigua que EITOX limpia), `sprays\`, `materials\vgui\logos\` y `materials\correction\`. De `addons\` y `addons\workshop\`, solo el primer nivel y sin SHA-256 (tamaño y fecha), porque son VPK grandes. Escribe la ruta de la foto. |
| `comparar.ps1 -Antes <foto> -Despues <foto>` | Tabla de archivos creados, cambiados y desaparecidos. Sale con código 0 si no hay diferencias y 1 si las hay. |
| `danar.ps1 -Que ownership\|library\|paquete\|interrumpida\|respaldo` | Daña a propósito un archivo de la carpeta de datos **de prueba** y antes guarda una copia en `datos\_copias-pruebas\`. Solo funciona en una carpeta que haya marcado `preparar.ps1`, nunca en `%LOCALAPPDATA%\EITOX` ni en la carpeta antigua `%LOCALAPPDATA%\ModLoader`. |

## Antes de empezar
1. Cierra Steam y L4D2, y copia la carpeta `Left 4 Dead 2` entera (la que contiene `left4dead2`) a otro sitio, por ejemplo `D:\L4D2-copia`.
2. Cierra cualquier EITOX abierto: solo se permite una instancia.
3. Abre PowerShell en la raíz del repo y permite los scripts **solo en esa ventana**:
   ```powershell
   Set-ExecutionPolicy -Scope Process Bypass
   .\scripts\pruebas\preparar.ps1 -Juego D:\L4D2-copia -Lanzar
   ```
   Las variables solo valen en esa ventana. EITOX y la CLI tienen que lanzarse desde ella. `L4D2_DIR` hace que EITOX use la copia; sin ella buscaría el juego de Steam.
4. Para comprobar qué cambió tras cada paso:
   ```powershell
   $antes = .\scripts\pruebas\foto.ps1 -Nombre antes
   # … haz la prueba en EITOX …
   .\scripts\pruebas\comparar.ps1 -Antes $antes -Despues (.\scripts\pruebas\foto.ps1 -Nombre despues)
   ```
   La foto inicial está en `$env:EITOX_PRUEBAS_FOTOS\foto-…-inicial.json`.

Para entrar en partida con la copia hay que lanzar el juego desde la copia (`left4dead2.exe` de esa carpeta) o comprobar en el juego real con cuidado. **«Jugar» de EITOX abre el juego de Steam, no la copia.**

## Por sección del issue #35

### Instalación y arranque
- El instalador se prueba en una máquina o un usuario de Windows **limpio**; ahí no hace falta el kit. Para generarlo, mira [Generar el instalador](#generar-el-instalador).
- Primer arranque con la copia: `preparar.ps1 -Juego <copia> -Lanzar`. La barra lateral debe decir «Left 4 Dead 2 · L4D2_DIR».

### Paquete Versus
- Montar, remontar y desmontar: `foto.ps1` antes y después de cada uno, y `comparar.ps1`. Al montar cambian `gameinfo.txt` y se crea `mods\pak01_dir.vpk` (en la raíz del juego) con sus notas. Al desmontar, compara con la foto inicial: cualquier diferencia que quede debe tener explicación. La carpeta `mods` se queda, pero la foto solo cuenta archivos.
- Juego abierto o pak bloqueado: tras el intento fallido, `comparar.ps1` contra la foto de antes debe dar **0** (sin diferencias).
- Carpeta `mods` de otra herramienta (DCE): pon sus archivos en `mods` de la raíz de la copia **antes** de `preparar.ps1`. Tras montar, `comparar` no debe mostrar ninguno como «Desaparecido».

### Paquetes y accesos directos
- Sin script. Los paquetes guardados quedan en `$env:EITOX_DATA\profiles\`. El acceso directo hay que abrirlo con las variables de la sesión, porque desde el Escritorio usaría los datos reales.

### Robustez
Cierra EITOX antes de usar `danar.ps1` y vuelve a abrirlo después (`& '<EITOX.exe>'` desde la misma ventana).
- **JSON de un paquete dañado:** `danar.ps1 -Que paquete` (o `-Paquete <nombre>`). Paquetes debe cargar los demás.
- **ownership.json dañado:** `danar.ps1 -Que ownership`. La app arranca, bloquea las operaciones, y Diagnóstico ofrece «Reconstruir registro» con confirmación. Con «Cancelar» no cambia nada, y la copia `.corrupt-<fecha>` aparece en `datos\config\`.
- **library.json dañado:** `danar.ps1 -Que library`.
- **CLI con ownership dañado:** desde la misma ventana, `build\bin\ModLoader.Cli\Release\net10.0\eitox-cli.exe versus --deactivate` (sale con código 2, `echo $LASTEXITCODE`) y `… detect`.
- **Matar a mitad de un montaje:** con un paquete grande, pulsa montar y `Stop-Process -Name EITOX -Force` antes de que termine. Al reabrir, «Operación interrumpida» debe revertir.
- **Operación interrumpida sin matar el proceso:** monta el paquete, cierra EITOX y `danar.ps1 -Que interrumpida`. Deja la **última** operación terminada como `Pending` (guarda antes una copia del registro en `_copias-pruebas`). Al reabrir, «Operación interrumpida» debe ofrecer revertirla, y tras aceptar, `comparar.ps1` contra la foto de antes del montaje debe dar **0**. Esto **simula** el corte, no lo reproduce: la operación terminó entera y su respaldo está completo, así que prueba el diálogo y la reversión, no un archivo a medio escribir. Para eso sigue haciendo falta el caso de arriba.
- **Borrar el respaldo de una operación interrumpida:** deja una operación `Pending` (matando el montaje o con `-Que interrumpida`) **sin** reabrir, luego `danar.ps1 -Que respaldo` (aparta `datos\backups\<id>` de las operaciones `Pending`) y reabre. Diagnóstico debe mostrar «No se pudo revertir».
- Para deshacer un daño, copia el archivo de vuelta desde `datos\_copias-pruebas\`.

### Sprays
- `foto.ps1` antes y después de crear el spray. Deben aparecer `materials\vgui\logos\custom\<n>.vtf/.vmt`, `materials\vgui\logos\UI\<n>.vmt` y `sprays\<n>.vtf`, y cambiar `cfg\autoexec.cfg` al equiparlo.

### Accesibilidad
- **Narrador anuncia los avisos:** `dotnet run scripts/pruebas/escuchar-avisos.cs -- <EITOX.exe> --screenshots <carpeta>`, con `EITOX_DATA`, `L4D2_DIR` y `EITOX_SCREENSHOT_SIZE` del kit. Debe listar «Paquete creado: 12 mods en Versus.», el aviso que muestran las capturas. Antes del arreglo listaba 0.

### Final
- **Restaurar originales:** `comparar.ps1` entre la foto inicial y una foto tras «Restaurar originales». `gameinfo.txt` y `addonlist.txt` no deben salir como cambiados.
- **Desinstalar:** se prueba con el instalador, fuera del kit. Mira qué queda en `%LOCALAPPDATA%\EITOX` y en el juego (si existía `%LOCALAPPDATA%\ModLoader` de una versión anterior, EITOX la renombra a `EITOX` al arrancar).

## Generar el instalador
`build.ps1` hace, en orden: pruebas, `dotnet publish` de la app y de la CLI (autocontenidas, `win-x64`, un solo archivo) e instalador con Inno Setup.

Necesita:
- **.NET SDK 10.0.403** o una versión posterior de la misma banda (`global.json`, `rollForward: latestFeature`).
- **Inno Setup 6.5 o posterior.** Lo pide `installer/EITOX.iss` (probado con la 6.7), que usa el idioma `Spanish.isl`, que viene con la instalación normal.
- `ISCC.exe` en una de estas rutas (`build.ps1:40` no busca en otras ni en el `PATH`):
  - `%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe` (instalación solo para el usuario)
  - `C:\Program Files (x86)\Inno Setup 6\ISCC.exe` o `C:\Program Files\Inno Setup 6\ISCC.exe` (para todos los usuarios)

Cómo ejecutarlo:
```powershell
powershell -ExecutionPolicy Bypass -File build.ps1            # o -SkipTests, -Edition Full
```
- Por defecto genera la edición Beta; `-Edition Full` genera la completa.
- La versión sale de `<Version>` y `<FileVersion>` en `Directory.Build.props` y se pasa con `/DAppVersion` y `/DFileVersion`.
- Resultado: `build\installer\EITOX-Setup-<versión>.exe`. Al final escribe su tamaño y su SHA-256.
