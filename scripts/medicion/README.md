# Medición de rendimiento

Dos guiones de PowerShell y uno de C# que repiten las mediciones de `docs/auditorias/auditoria-2026-11-13.md`. Ninguno escribe en la instalación real del juego.

## `medir-arranque.ps1` — arranque, memoria y CPU en reposo

```powershell
.\scripts\medicion\medir-arranque.ps1 -Exe <ruta\EITOX.exe> -Data <carpeta de datos> -Label caliente-1
```

- Abre la app con `MODLOADER_DATA=<Data>`, mide el tiempo hasta que aparece la ventana y hasta que el registro anota «Biblioteca escaneada», espera `-SettleSeconds` (2 por defecto) y mide la CPU usada durante `-IdleSeconds` (8) más memoria e hilos. Después cierra la app.
- La primera ejecución tras compilar o copiar el ejecutable es «en frío» (caché de disco vacía); las siguientes son «en caliente». Mide al menos tres veces y toma la mediana: el ruido entre ejecuciones es de ±0,4 s.
- Con `-SettleSeconds 10` se mide la CPU en reposo real; con 2 s aún se están decodificando miniaturas y consultando el Workshop.
- Usa una **copia** de la carpeta de datos (`%LOCALAPPDATA%\EITOX`) sin la papelera ni el modelo de IA, para que las cifras sean comparables.

## `activar-en-sandbox.ps1` — activación del paquete Versus con los mods reales

```powershell
.\scripts\medicion\activar-en-sandbox.ps1 -Cli <ruta\eitox-cli.exe> -Sandbox <carpeta sandbox> -Data <carpeta de datos nueva>
```

- Construye un sandbox del juego (archivos de texto copiados, VPK y paks enlazados con enlaces duros, así no duplica los gigas) fuera de `steamapps\common`, apunta `L4D2_DIR` y `MODLOADER_DATA` a él y cronometra `library`, `versus --activate-compatible`, la reactivación del mismo conjunto, `--deactivate` y una nueva activación.
- Antes y después compara el SHA-256 de `gameinfo.txt`, `addonlist.txt` y `mods\pak01_dir.vpk` del juego real y avisa si cambiaron.
- `-Rebuild` borra y vuelve a crear el sandbox; `-RealGame` cambia la instalación de origen.
- El sandbox ocupa unos 2 GB (el pak fusionado); bórralo al terminar.

## `medir-biblioteca.ps1` — Biblioteca con 100, 500 y 1 000 addons (prueba de concepto, DU19; solo en `poc/*`)

```powershell
dotnet run scripts\pruebas\generar-biblioteca.cs -c Release -- <gameinfo.txt de una copia> <carpeta>\game-1000 1000
.\scripts\medicion\medir-biblioteca.ps1 -Exe <ruta\EITOX.exe> -Bibliotecas <carpeta> -Salida <carpeta de resultados>
```

- `generar-biblioteca.cs` crea un juego falso con N addons generados (misma semilla, mismos addons): títulos, autores y miniaturas de unos 50 KB generados, títulos largos, seis tipos de contenido (personaje, arma, sonido, script, campaña e interfaz) y uno de cada cinco en `workshop` con un número que no existe en Steam. Nada de terceros. Se niega a escribir en una carpeta con contenido o dentro de `steamapps\common`.
- `medir-biblioteca.ps1 -Exe <main.exe>,<piel.exe> -Etiquetas main,piel` abre `EITOX --perf <csv>` con cada biblioteca: una pasada por ejecutable para llenar la caché de miniaturas y tres medidas **alternando los ejecutables** (main, piel, main, piel…), cada una con su copia de esa carpeta de datos. Guarda la mediana de cada medida y rama en `resumen.csv`.
- Alternar es obligatorio para comparar: el estado del PC cambia entre sesiones. El mismo ejecutable de `main` dio 3,7 % y 5,9 % de CPU en la cuadrícula con dos horas de diferencia; dos medidas de sesiones distintas no se comparan.
- `--perf` (`src/ModLoader.App/PerfMode.cs`) muestra la ventana (1400×860 por defecto, `-Ventana` para otro tamaño), espera a la biblioteca y mide, cada cosa por separado:
  - desplazamiento continuo de 10 s en lista y en cuadrícula a velocidad fija: fotogramas, percentil 95 del tiempo de fotograma, porcentaje de fotogramas de más de 33 ms y CPU media;
  - memoria privada en reposo y tras desplazar;
  - búsqueda («tank»), borrar la búsqueda, «Seleccionar todos» y deshacerlo: desde el cambio hasta que la lista se vuelve a dibujar.
- Cierra EITOX antes de medir y no uses el PC durante la medida: cualquier otra actividad cambia las cifras. Las dos ramas se miden en el mismo equipo, con el mismo plan de energía y las mismas bibliotecas.

## `medir-paquete.cs` — combinar y verificar el paquete (sin tocar el juego)

```powershell
dotnet run scripts\medicion\medir-paquete.cs -c Release -- "<L4D2>\left4dead2\addons" <carpeta de salida> 5
```

- Cronometra `VpkMerger.Merge` y `VpkValidator.Validate(verifyCrc: true)` con tus mods reales (hasta unos 2 GB), con tiempo real y tiempo de CPU de cada fase, y el SHA-256 del pak para comprobar que no cambia.
- Solo lee los mods del juego; el pak se escribe en la carpeta de salida y se borra tras cada medida.
- El tiempo real de «combinar» depende mucho de cuándo Windows vuelca el disco (de 3 a 17 s con los mismos datos): compara la CPU y la mediana de varias medidas.
