# Hallazgos verificados durante el desarrollo

Cada entrada indica cómo se verificó. Las lecturas de la instalación real fueron de **solo lectura**, o se hicieron sobre copias.

| # | Hallazgo | Verificación | Impacto en el diseño |
|---|---|---|---|
| H1 | `addonlist.txt` usa claves `workshop\<id>.vpk` con barra invertida literal, saltos LF y tabuladores dobles | Lectura de la instalación real | `AddonListFile` conserva el formato byte a byte (prueba `RoundTripsRealFormatByteForByte`) |
| H2 | Los archivos del cliente Steam (`libraryfolders.vdf`, `*.acf`, `550_subscriptions.vdf`) escapan `\\` | Lectura real | `KvParseOptions.SteamClient` frente a `GameFile` |
| H3 | `addons/workshop/<id>.jpg` existe junto a cada VPK del Workshop | Listado real | Vista previa sin conexión en `LibraryScanner` |
| H4 | El lector VPK abre y valida con CRC addons reales (de 98 B a 283 MB) | CLI `inspect --crc` sobre copias | Motor VPK validado con datos reales |
| H5 | La Web API oficial devuelve `file_url` (HTTPS, `cdn.steamusercontent.com`) y `file_size`; ese tamaño coincide con el VPK local | Consulta real a `GetPublishedFileDetails` con 3 IDs | Descarga oficial con verificación de tamaño + estructura + CRC; desconocido D4 resuelto |
| H6 | La respuesta de `GetPublishedFileDetails` **no** incluye "children" | Misma consulta | Dependencias: `addoninfo` + texto de la descripción + manifiesto propio |
| H7 | El `gameinfo.txt` real contiene `Game mods` sin que exista la carpeta, y además `Game preset-a867a4` | Lectura real | El editor de `SearchPaths` solo toca líneas con el marcador de ModLoader; el diagnóstico informa de las ajenas |
| H8 | Rutas estándar de Valve: `update`, `left4dead2_dlc3/2/1`, `\|gameinfo_path\|.`, `hl2` | Lectura real | Clasificación de líneas propias, de Valve y ajenas |

| H9 | `Game mods` resuelve a `<raíz L4D2>\mods\` (no a `left4dead2\mods\`). Esa carpeta contiene un `pak01_dir.vpk` de 2 GB creado por el programa de referencia. El motor monta el `pak01_dir.vpk` de cada ruta `Game` | Listado real (solo lectura) | `modloader_mount` en la raíz del juego con `pak01_dir.vpk`. **Corrige** la inferencia del informe de ingeniería inversa (§6.2), que situaba la carpeta en `left4dead2\mods` |
| H10 | La línea `Game preset-a867a4` apunta a una carpeta inexistente | CLI `diagnose` en solo lectura | El diagnóstico la marca como ruta ajena rota, con reparación que exige confirmación |
| H11 | El diagnóstico y la biblioteca en la instalación real no alteran `gameinfo.txt` ni `addonlist.txt` | SHA-256 antes y después de ejecutar el CLI | Las operaciones de lectura son verdaderamente de solo lectura |

## Desconocidos que siguen abiertos
- **D1/D2:** si el motor monta y prioriza el contenido de una ruta `Game` adicional en partidas Versus en línea. Requiere una prueba del usuario en el juego.
- **D3:** límites reales de los sprays (tamaño, animación).
- **D5:** variables de crosshair y viewmodel aceptadas sin `sv_cheats`.
