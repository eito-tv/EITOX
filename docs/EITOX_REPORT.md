# EITOX — Informe interno de inventario y reorganización (2026-11-02)

Uso interno. Para compartir con otro asistente, usar `EITOX_HANDOFF.md`.

## 1. Versión vigente y criterio
**Vigente:** el repositorio git `C:\REA-Projects\software\ModLoader`, rama `main`, sincronizado con `github.com/eito-tv/EITOX`. Versión **0.5.0**.

**Por qué:**
- es la única copia con todo el código (15 proyectos) y con historial git;
- la versión declarada en `Directory.Build.props` y en el instalador es la más alta;
- compila y pasan 298/298 pruebas;
- los ejecutables más recientes del disco (01/11, 18:44) salen de ella.

**El resto, clasificado:**

| Elemento | Clasificación | Destino |
|---|---|---|
| `build\anterior\0.1.0–0.3.0` | Antiguo (copias manuales) | `_archive` |
| Instaladores 0.2.0 y 0.3.0 en `build\installer` | Duplicados (mismo SHA-256) | `_archive` |
| Instalador 0.4.0 | Antiguo | `_archive` |
| `build\bin\…\Debug` (0.3.0) y 49 carpetas `*_wpftmp` vacías | Restos de compilación | Sin mover (se regeneran) |
| Escritorio `EITOX\` (git con un commit de la 0.1, solo documentación, nunca publicado) | Copia paralela obsoleta | `_archive` |
| Descargas `Mod loader EITOX zip\` (carpeta y `.zip`) | Duplicado de esa documentación | `_archive` |
| `DCE_Mods_Loader_Setup.exe` suelto en Descargas | Duplicado (mismo SHA-256) | `_archive` |
| Análisis DCE, instalador original, `.dcepack`, registros de pruebas en el juego | Material de referencia vigente | `reference` |
| `logs\screenshots` (capturas de la 0.1) | Antiguo | `_archive` |

## 2. Inventario
- **Solución:** `ModLoader.sln` con 15 proyectos.
  - 12 bibliotecas de motor: Core, Logging, Vpk, Steam, Backup, Library, Install, Modpacks, Config, Sprays y Diagnostics.
  - La fachada `Services`, la app WPF (`net10.0-windows`, CommunityToolkit.Mvvm 8.4.0), el CLI (`Exe`) y las pruebas (xUnit 2.9.3).
- **Interfaz:** 12 XAML: 6 ventanas, 5 diccionarios de recursos y `App.xaml`. Recursos: logo de Eito (RGB y blanco), banner de L4D2 e icono.
- **Pruebas:** 19 archivos, 246 métodos, 298 casos.
- **Artefactos vigentes:** `build\publish\ModLoader\ModLoader.exe` (135 MB, autónomo), `modloader-cli.exe` (71 MB) y `build\installer\ModLoader-Setup-0.5.0.exe` (66 MB). Están construidos desde el contenido del commit `e9e63a8`; el sello de versión dice `3bd4e51` porque se compilaron antes de hacer ese commit.
- **Paquetes:** ningún `.mlpack` guardado en disco (solo el ejemplo en `docs/examples`). Hay un `.dcepack` del original en `reference`.
- **En el juego real (solo leído):** `<L4D2>\mods\pak01_dir.vpk` (2,0 GB, generado por EITOX el 01/11 a las 16:27). En los datos de usuario de EITOX hay 2 paquetes guardados.
- **Trazas de ingeniería inversa:** ver `EITOX_REVERSE_ENGINEERING.md` §2. En el repositorio: `docs/hallazgos.md`, `docs/paridad.md`, `docs/adr/0001`, comentarios en `InstallEngine.cs` y una prueba en `InstallTests.cs`.

## 3. Árbol antes y después
**Antes** (lo relevante):
```
C:\REA-Projects\software\ModLoader\   1.566 MB (1.563 MB en build\)
  build\anterior\ 0.1.0 0.2.0 0.3.0     812 MB
  build\installer\ Setup 0.2.0 0.3.0 0.4.0 0.5.0
  logs\screenshots\ (0.1)
Descargas\Software Eito Mod loader\   analisis_DCE_Mods_Loader (296 MB), original-referencia (101 MB), respaldos_juego
Descargas\DCE_Mods_Loader_Setup.exe, DCE MODPACK VERSUS SIMPLE.dcepack, Mod loader EITOX zip\
Escritorio\EITOX\
```
**Después:**
```
C:\REA-Projects\software\ModLoader\
  src\ tests\ docs\ docs-proyecto\ assets\ installer\ config\     (en git; sin cambios de código)
  build\  bin\ obj\ publish\ installer\ModLoader-Setup-0.5.0.exe   (vigente; anterior\ vacía)
  reference\  DCE\{analisis, instalador-original, ejemplos}\  pruebas-juego\      (fuera de git)
  _archive\   2026-11-02_{builds-anteriores, copias-paralelas, duplicados, capturas-0.1}\  (fuera de git)
  _backup_2026-11-02_1512\                                         (fuera de git; copia previa)
Descargas\Software Eito Mod loader\   (vacía; carpeta de trabajo de las sesiones)
```

## 4. Movimientos (resumen)
14 movimientos, todos comprobados por número de archivos y bytes; el detalle está en `docs/MOVES_LOG.md`. El código no se movió. En git solo cambiaron:
- `.gitignore`: añade `_archive/`, `_backup_*/` y `reference/`;
- dos rutas en `docs/paridad.md` y `docs/adr/0001`;
- el nuevo `MOVES_LOG.md` (commit `3f088df`).

Después de mover: `dotnet build` sin errores y 298/298 pruebas.

## 5. Tamaño por categoría (después)
| Categoría | Tamaño |
|---|---:|
| Código y pruebas (`src`, `tests`) | 1,4 MB |
| Documentación y recursos (`docs`, `docs-proyecto`, `assets`, `installer`, `config`) | 0,2 MB |
| Historial git (`.git`) | 1,3 MB |
| Compilación vigente (`build\bin`, `obj`, `publish`, `installer`) | 553 MB |
| `_archive` | 1.112 MB (de ellos, 1.010 MB son builds antiguos) |
| `reference` | 397 MB |
| `_backup_2026-11-02_1512` | 1.509 MB |
| **Total de la carpeta** | **3.574 MB** |

## 6. Riesgos
1. **Espacio:** la copia `_backup_2026-11-02_1512` duplica lo movido (1,5 GB). Se puede eliminar cuando confirmes que todo funciona; no se borra sin tu permiso.
2. **Material de terceros:** `reference/` contiene binarios y código extraído de DCE, además de un token de webhook del original dentro de `inventario/telemetry.*`. Está fuera de git; no debe subirse ni compartirse.
3. **Datos personales:** `reference/pruebas-juego/` contiene tu `config.cfg`, `gameinfo.txt`, `addonlist.txt` y opciones de lanzamiento de Steam. También está fuera de git.
4. **Marca incoherente:** el ejecutable, el instalador y los metadatos se llaman «ModLoader»; la interfaz, «EITOX».
5. **Documentación desfasada:** `docs/paridad.md` (filas anteriores a la 0.5.0) y `docs/auditoria-2026-11-01.md`.
6. **Sin comprobar en el juego:** D1/D2, D3, D5 y D6, y el comportamiento de H14 en partidas seguras.

## 7. Recomendaciones (por prioridad)
1. Probar a mano la 0.5.0 instalada desde el instalador (cada página y sus botones, y una partida con un paquete activo) antes de publicarla, como exige `FLUJO_TRABAJO.md`, y anotar la versión publicada en `ESTADO.md`.
2. Seguir `docs/WORKFLOW.md`: no más copias manuales. Las versiones viven en git (etiquetas `v0.5.0`…) y los binarios publicados se archivan una sola vez.
3. Crear la etiqueta `v0.5.0` en git (no se ha hecho; depende de que se publique).
4. Actualizar `docs/paridad.md` a la 0.5.0.
5. Decidir si el ejecutable y el instalador pasan a llamarse EITOX. Afecta a rutas de instalación y accesos directos existentes, así que conviene avisar al equipo.
6. Eliminar `_backup_2026-11-02_1512` cuando lo confirmes.
7. Decidir (DU1–DU4) y activar los hooks propuestos por Juan.
8. Si se quiere la estructura por capas en carpetas (opción B), hacerla en un commit aparte, avisando antes al equipo.
