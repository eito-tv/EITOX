# Auditoría de ModLoader — 2026-11-01

## Método
1. **Pruebas automáticas:** 192/192 en verde.
2. **Botones:** los 45 comandos enlazados en la interfaz existen en los ViewModels (ninguno queda sin función).
3. **Arnés de extremo a extremo:** crea los **ViewModels reales** y ejecuta sus comandos (lo mismo que pulsar cada botón) con diálogos simulados. Trabaja sobre un **sandbox**, una copia de `gameinfo.txt`, `addonlist.txt`, `config.cfg`, 3 addons locales y 4 del Workshop de la instalación real, y comprueba los archivos resultantes. Resultado: 74 comprobaciones, 66 PASS y 8 FAIL. Tres de los FAIL fueron errores del propio arnés; los cinco restantes se analizan abajo.
4. **App real:** capturas de las 6 páginas y activación de perfil sin ventana (`--activate-profile`) sobre el sandbox.
5. **Instalación real del juego:** sin cambios. `gameinfo.txt` y `addonlist.txt` tienen el mismo SHA-256 antes y después.

## Resultados por área (✅ funciona · 🟡 parcial · ❌ roto · ⬜ no implementado · ❔ no verificable sin el juego)

### Biblioteca
| Función | Estado | Evidencia |
|---|---|---|
| Escaneo, metadatos API, vistas previas | ✅ | 7/7 VPK, 4 con datos oficiales |
| Búsqueda, categorías, orden | ✅ | búsqueda «mute» → 1 resultado |
| Favoritos (marcar, filtrar, persistir) | ✅ / 🟡 | Funciona. Al desmarcar con el filtro activo, la lista no se refresca hasta otro cambio |
| Activar / desactivar | ✅ | `addonlist.txt` correcto, 86 líneas conservadas, respaldo base creado |
| Instalar VPK | ✅ | copia verificada por hash, activada; reinstalar se rechaza sin sobrescribir |
| Desinstalar | ✅ | local → papelera y se quita de `addonlist`; Workshop → no se borra y se abre Steam |
| Conflictos | ✅ | el botón calcula conflictos entre mods activos |
| Descarga del Workshop | ✅ | descarga real verificada e instalada; si ya está suscrito, no duplica |

### Perfiles
| Función | Estado | Evidencia |
|---|---|---|
| Crear / guardar / eliminar | ✅ | JSON en `profiles/` |
| Exportar / importar `.mlpack` | ✅ | paquete de 24 MB válido; la importación crea «(2)» sin sobrescribir |
| Aplicar (modo addons) | ✅ / 🟡 | Deja exactamente el conjunto del perfil. Hace dos transacciones (desactivar y activar): si la segunda falla, queda un estado intermedio |
| Aplicar (modo ruta de carga) | ✅ / ❔ | `pak01_dir.vpk` válido, línea marcada, líneas ajenas intactas, reversión byte a byte. Que el juego lo cargue queda sin verificar (D1/D2). Los mods siguen activos también en `addonlist.txt` (carga doble) |
| Activación desde acceso directo | ✅ | `--activate-profile` montó el perfil; si el perfil no existe, avisa |
| Crear el acceso directo `.lnk` | ❔ | no probado (escribe en el Escritorio real) |

### Juego
| Función | Estado | Evidencia |
|---|---|---|
| Detección (Steam o ruta manual) | ✅ | |
| Rutas de carga (ver, quitar la propia, avisar de ajenas) | ✅ | |
| Restaurar originales | ✅ | `gameinfo` y `addonlist` idénticos al original por SHA-256 |
| Papelera (recuperar / purgar) | ✅ | |
| Respaldos | 🟡 | Se listan, pero **no se puede restaurar uno concreto** desde la interfaz (solo «Restaurar originales») |
| Jugar / abrir carpeta | ✅ (código) | `Process.Start`; no se ejecutó |

### Herramientas
| Función | Estado | Evidencia |
|---|---|---|
| `autoexec.cfg` por bloques; quitar conserva las líneas del usuario | ✅ / ❔ | Archivo correcto. Falta comprobar que el juego ejecute `autoexec.cfg` automáticamente |
| Presets (importar, ver, editar, guardar, usar, eliminar) | ✅ | |
| Mira | ✅ / ❔ | Escribe las variables; su efecto en el juego está sin verificar (D5) |
| Cámara | ✅ | detecta el conflicto real con `config.cfg` (V); escribe el bind |
| Visual | ✅ / ❔ | igual que la mira |
| Sprays (JPG, GIF animado → VTF; guardar; instalar + `cl_logofile`) | ✅ / ❔ | Funciona. Sin desinstalar spray ni reemplazar uno propio; efecto en el juego sin verificar (D3) |

### Diagnóstico
| Función | Estado | Evidencia |
|---|---|---|
| Rutas ajenas o rotas, huérfanas, VPK dañados, `console.log`, `.mdmp` | ✅ | todo detectado en el sandbox |
| Reparaciones (línea rota, huérfanas, operación interrumpida) | ✅ | |
| Conflictos entre mods | 🟡 | no aparecen en Diagnóstico, solo en Biblioteca → Conflictos |
| Volcados antiguos | 🟡 | se muestran siempre como aviso, así que el estado nunca llega a «Todo en orden» |

### Actividad
| Función | Estado |
|---|---|
| Registro en vivo y JSONL en disco, errores incluidos | ✅ (escaneos repetidos: la biblioteca se analiza 2–3 veces al abrir) |

## Defectos confirmados
| # | Defecto | Gravedad | Prueba |
|---|---|---|---|
| A1 | **Operaciones simultáneas pierden cambios** en `addonlist.txt`: los botones no se bloquean mientras otra operación está en curso, y no hay exclusión entre operaciones (ni con el acceso directo si la app está abierta) | Alta | 15/15 rondas con 3 activaciones simultáneas perdieron cambios |
| A2 | **Cada reactivación en modo ruta de carga copia entero el `pak01_dir.vpk` anterior** al almacén de respaldos | Alta (disco) | +23 MB por reactivación con un pak de 23 MB; con un pak real de 2 GB serían +2 GB cada vez |
| A3 | **Sin poda automática** de respaldos ni del diario (`Prune` nunca se llama) | Media | 86 respaldos y 83 entradas de diario en una sola sesión de prueba |
| A4 | El modo addons aplica el perfil en dos transacciones separadas | Media | revisión de código |
| A5 | El modo ruta de carga deja los mods también activos en `addonlist.txt` | Media | revisión de código |
| A6 | Restaurar un respaldo concreto desde la interfaz no existe | Media | revisión de código |
| A7 | Los sprays no se pueden desinstalar ni reemplazar | Baja | revisión de código |
| A8 | El perfil activo queda registrado aunque se elimine | Baja | revisión de código |
| A9 | Escaneos duplicados al abrir páginas | Baja | Actividad |
| A10 | El filtro de favoritos no se refresca al desmarcar | Baja | revisión de código |

## Correcciones aplicadas (2026-11-01)
| # | Corrección | Verificación |
|---|---|---|
| A1 | `OperationLock`: archivo con acceso exclusivo en `journal/` que cubre toda la transacción, desde `Begin` hasta `Commit`/`Dispose`, y también la recuperación (`Rollback`). Sirve entre hilos y entre procesos (app, CLI y acceso directo); si el proceso muere, Windows lo libera. Espera hasta 60 s y luego avisa. La línea base y «Restaurar originales» ahora se ejecutan dentro del bloqueo. La interfaz deshabilita la página mientras haya una operación en curso (`AppState.IsIdle`) | `A1_ParallelOperationsNeverLoseAddonListChanges`, `A1_SecondInstanceWaits…`, `A1_LockIsReleased…`, `A1_RecoveryRollbackWaits…`. Arnés: 0/15 rondas con pérdida (antes 15/15) |
| A2 | El `pak01_dir.vpk` generado ya no se copia a los respaldos (solo `gameinfo.txt`). Al desmontar, la carpeta generada (propia y con marcador) se elimina en lugar de ir a la papelera; si falta el marcador, sigue yendo a la papelera | `A2_RemountDoesNotCopyThePak…`, `A2_UnmountDeletesGeneratedPak…`, `A2_UserFolderWithoutMarker…`. Arnés: +2 KB por reactivación (antes +23 MB) |
| A3 | Poda automática tras cada confirmación: se conservan los 50 respaldos y registros de diario más recientes. Nunca se tocan las líneas base ni los respaldos de transacciones pendientes. Si la limpieza falla, no hace fallar la operación | `A3_CommitPrunesOldBackupsAndJournal…`. Arnés: 53 respaldos (incluidas las líneas base) y 50 registros tras unas 90 operaciones |

Con las correcciones: 201/201 pruebas (3 ejecuciones adicionales sin fallos intermitentes) y arnés de auditoría 71 PASS / 1 FAIL (el FAIL es el punto menor «conflictos en Diagnóstico», pendiente). Quedan abiertos A4–A10.

## Correcciones A4–A10 y hallazgos nuevos (2026-11-01)
| # | Corrección | Verificación |
|---|---|---|
| A4 | `InstallEngine.ApplyExactSet`: el perfil se aplica en **una** transacción, calculada contra `addonlist.txt` tal como está dentro de ella. Corrige además un caso que habría aparecido al pasar de modo ruta a modo addons | `A4_AddonsProfileIsAppliedInOneTransaction`, `A4_SwitchingFromSearchPath…` |
| A5 | Al montar se desactivan en `addonlist.txt` los mods que sirve el paquete y se anotan en el marcador (`DisabledKeys`). Al desmontar o remontar se restauran. Se sigue leyendo el marcador antiguo (v0.1.0) | `A5_*` (3 pruebas). Arnés: sin carga doble; `addonlist` idéntico tras desactivar |
| A6 | `RestoreBackup` + botón «Restaurar este respaldo…» en Juego. Pide confirmación, es reversible (copia previa del estado actual) y solo admite archivos dentro del juego | `A6_RestoreSpecificBackup…`; arnés (botón) |
| A7 | `SprayInstaller` con registro SHA-256: reemplazar o quitar solo sprays propios y sin modificar; quitar va a la papelera y limpia `cl_logofile` si apuntaba a él. **Además** corregía un fallo latente: `replaceOwnFiles` habría sobrescrito archivos ajenos | `A7_*` (2 pruebas); arnés (botones) |
| A8 | `ProfileActivator.ForgetIfActive` al eliminar un perfil | `A8_DeletedProfile…` |
| A9 | Diagnóstico con la biblioteca ya escaneada (un solo escaneo por análisis) y sin la llamada duplicada del modo captura. **Regresión detectada por el arnés y corregida:** el diagnóstico debe refrescar antes la biblioteca, o no ve archivos añadidos fuera de ModLoader | `A9_DiagnosticsReuses…`; arnés «Detecta VPK dañado» |
| A10 | Al desmarcar un favorito con el filtro activo, la lista se refresca | revisión de código (lógica de interfaz) |
| — | Conflictos entre mods activos en Diagnóstico, como información (no impiden «Todo en orden») | `Diagnostics_ReportsConflicts…` |
| **B1 (nuevo)** | **Diálogos abiertos desde hilos en segundo plano.** «Guardar VTF», la confirmación final de «Instalar spray» y la de «Cámara» con tecla ocupada **fallaban en la app real** (`InvalidOperationException`). El arnés no lo detectaba por usar diálogos simulados. `DialogService` ahora pasa siempre al hilo de la interfaz | Prueba con WPF real: `Confirm` y `SaveFile` desde un hilo de fondo funcionan; el patrón anterior lanza `InvalidOperationException` |

**Estado tras todas las correcciones:** 212/212 pruebas (3 ejecuciones sin fallos intermitentes) y arnés de auditoría **76/76**. La instalación real del juego sigue sin cambios (mismo SHA-256).

**Pendiente:**
- Pruebas dentro del juego (D1–D3, D5).
- Acceso directo `.lnk` sin probar.
- Barra de desplazamiento con el estilo claro de Windows (cosmético).
- Los volcados antiguos siguen apareciendo como aviso.
- Los rechazos que solo muestran un mensaje (por ejemplo, «ya existe») no se registran en Actividad.

## Riesgo de pérdida de datos
- No se encontró ninguna ruta que borre definitivamente archivos del usuario sin confirmación. Todo pasa por la papelera o por respaldos con SHA-256.
- A1 puede dejar `addonlist.txt` con un estado distinto del esperado (activaciones perdidas), sin corromperlo: la escritura es atómica.
- A2 y A3 pueden llenar el disco si se usa a menudo el modo ruta de carga con paquetes grandes.
- «Restaurar originales» devuelve `addonlist.txt` a la primera copia: se pierden las entradas añadidas después. Es el comportamiento previsto y pide confirmación.
