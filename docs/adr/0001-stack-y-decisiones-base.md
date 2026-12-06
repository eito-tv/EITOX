# ADR 0001 — Tecnología y decisiones base

**Estado:** aceptada (autorizada por el usuario el 2026-10-31)

## Contexto
ModLoader es una implementación independiente de un gestor de mods para Left 4 Dead 2. La referencia funcional es el informe de ingeniería inversa `reference/DCE/analisis/INFORME_TECNICO.md` (solo en local, fuera de git). No se reutiliza código, recursos ni textos del programa analizado.

## Decisiones

| # | Decisión | Motivo |
|---|---|---|
| A | C# / .NET 10 LTS, WPF + MVVM para la interfaz; bibliotecas `net10.0` independientes de la interfaz | Soporte hasta 2028, acceso nativo a Windows, rendimiento en VPK/DXT, binario pequeño |
| B | Modo de carga por defecto: **sistema oficial de addons** (`addons/` + `addonlist.txt`). El modo **SearchPath** (VPK fusionado y una línea `Game` en `gameinfo.txt`) es **opcional**, con aviso, respaldo y reversión | Respeta el funcionamiento previsto del juego; el modo opcional mantiene la paridad funcional |
| C | Workshop solo por canales oficiales: suscripción en el cliente Steam o el `file_url` de la Web API cuando exista, verificando tamaño y estructura | Sin intermediarios externos ni HTTP sin cifrar |
| D | Excluidas: quitar la visión de infectado, telemetría, descargas por intermediarios, captura de sprays ajenos y cierre forzado del juego. Aplazado: "dark fix" (efecto desconocido) | Juego limpio, privacidad y seguridad |

> **Nota (2026-11-13):** la exclusión de «quitar la visión de infectado» (D) fue reemplazada por [ADR 0004](0004-vision-de-infectado-y-null-movement.md).

> **Nota (2026-11-26):** desde la v0.6.0 el modo principal de la decisión B es el **paquete Versus** (`<L4D2>\mods\pak01_dir.vpk` + `Game mods`), que carga en todos los modos de juego; EITOX desactiva en `addonlist.txt` los mods incluidos en el paquete. Los mods de «solo campaña» y los locales siguen usando el sistema de addons. La opción de cambiar un paquete al modo clásico se oculta en la v0.6.0 y su código se revisa en la 0.7: ver [DU14](../../DUDAS.md).

## Principios de seguridad
1. **Propiedad:** solo se modifica o elimina lo que ModLoader creó, identificado por marcador y hash.
2. **Transacciones:** plan → respaldo → pasos con diario escrito antes de cada paso → confirmación. Al arrancar se detectan operaciones interrumpidas.
3. **Escritura atómica:** archivo temporal en la misma carpeta, `flush`, y luego reemplazo.
4. **Sin borrado permanente** sin confirmación explícita; se usa la papelera propia.
5. **Validación de rutas:** toda ruta destino se normaliza y debe quedar dentro de su raíz permitida.

## Formatos observados en la instalación real (solo lectura, 2026-10-31)
- `libraryfolders.vdf`, `appmanifest_550.acf` y `550_subscriptions.vdf` son KeyValues **con** escapes (`\\`).
- `addonlist.txt` es KeyValues **sin** escapes: las claves son `workshop\<id>.vpk` con barra invertida literal.
- `gameinfo.txt` es KeyValues con tokens sin comillas y comentarios `//`. Se edita **por líneas** dentro de `SearchPaths` para conservar el formato y los comentarios.
- Rutas estándar de Valve en `SearchPaths`: `update`, `left4dead2_dlc3`, `left4dead2_dlc2`, `left4dead2_dlc1`, `|gameinfo_path|.`, `hl2`.

## Consecuencias
- El parser KeyValues tiene un modo `ProcessEscapes` configurable.
- Las pruebas de integración usan árboles L4D2 falsos en carpetas temporales. La instalación real solo se lee, salvo autorización explícita.
