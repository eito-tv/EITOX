# Herramientas: constructor visual del autoexec

La sección «Autoexec» (antes «Personalizar») tiene tres vistas: **Fácil** (preguntas cortas), **Todas las opciones** (la que se describe aquí) y **Ver autoexec** (el botón de abajo a la izquierda: editar, copiar, reemplazar o borrar el archivo, con copia previa y una explicación de cada línea).

En «Todas las opciones»: **izquierda** qué configurar (módulos con interruptor y estado), **centro** cómo (tarjetas con vista previa, «Aplicar» y «Cancelar cambios»), **derecha** el `autoexec.cfg` real, con las líneas del módulo seleccionado resaltadas.

## Arquitectura

```
autoexec.cfg ─► AutoexecDocument (líneas + sentencias; comillas, «;» y «//» como el motor)
                     │
                     ▼
               AutoexecCatalog ─► módulos (AutoexecModule): Owns / Read / Validate / Apply / OnDisabled / OnEnabled
                     │
                     ▼
               AutoexecService ─► TransactionJournal (copia verificada antes de escribir, rollback si falla)
```

- `src/ModLoader.Config/Autoexec/`: sintaxis (`CfgSyntax`), documento (`AutoexecDocument`), módulos (`Modules.cs`), catálogo y análisis (`AutoexecCatalog`), comandos del juego (`GameCommandCatalog`) y servicio (`AutoexecService`).
- `src/ModLoader.Config/InfectedVisionManager.cs`: «Visión de infectado» (archivos del juego, no autoexec).
- UI: `ViewModels/ToolsViewModel.cs`, `ViewModels/ToolModules.cs`, `Views/ToolsPage.xaml`.
- **Añadir un módulo:** subclase de `AutoexecModule` (lista `Cvars` o `Owns/Read/Apply` propios), añadirla a `AutoexecCatalog.Modules` y crear su tarjeta (`ToolModuleViewModel` + `DataTemplate`).

## Reglas de escritura (no destruir el autoexec)

1. Un valor que ya existe se cambia **en su sitio**, conservando sangría, comillas o su ausencia y el comentario de la línea. No se añaden duplicados.
2. Un valor que falta va al bloque del módulo al final (`// >>> EITOX:<módulo> … // <<< EITOX:<módulo>`). Si una línea posterior (por ejemplo `echo x; fps_max 60`) lo pisaría, también va al bloque, que se ejecuta el último.
3. Solo se escribe lo que cambió. Los colores que no se tocaron no se reescriben (evita redondeos de 8 bits).
4. Líneas desconocidas, comentarios, alias y scripts del usuario no se tocan. Las líneas que mezclan comandos de varios módulos tampoco.
5. Desactivar un módulo comenta sus líneas con `//EITOX-OFF `; activarlo las devuelve tal cual (texto idéntico). Quitar un bind del usuario lo deja como `//EITOX-QUITADO `.
6. Los bloques de otras partes de la app (`// >>> ModLoader:spray`) nunca se editan desde aquí.
7. Codificación y saltos de línea se conservan (UTF-8 sin BOM, BOM si lo tenía, Windows-1252 si no era UTF-8 válido).
8. Antes de cada escritura: copia verificada (journal) y, la primera vez, copia del estado original. «Restaurar» lista esas copias y ofrece volver al último autoexec que escribió EITOX.

Estados por módulo: *No configurado*, *Configurado* (el archivo lo define, EITOX no lo aplicó), *Aplicado*, *Modificado manualmente* (cambió tras aplicarlo), *Cambios pendientes* (borrador sin aplicar), *Desactivado*. El registro está en `config/autoexec/eitox-estado.json` de los datos de la app.

## Evidencia de cada comando

Fuente: registros `ConVar` de `left4dead2/bin/client.dll`, `bin/engine.dll` y `bin/materialsystem.dll` de la instalación real (nombre, valor por defecto y flags), leídos en solo lectura el 2026-11-08. Ver H22 en `hallazgos.md`.

| Módulo | Comandos | Flags | Notas |
|---|---|---|---|
| Glows | `cl_glow_survivor`, `_hurt`, `_ability`, `_survivor_vomit`, `_survivor_health_high/med/low/crit`, `_ghost_infected`, `_infected`, `_infected_vomit`, `cl_witch_glow_idle/angry`, `_item`, `_item_far`, `_thirdstrike_item` (`_r/_g/_b`, 0–1) y gemelos `_colorblind` | sin CHEAT | Valores por defecto del binario. «Armas» y «objetos» comparten color en el motor. |
| Glows (pulso) | `cl_glow_survivor_health_bleed_pulse`, `_amount`, `_speed`, `cl_glow_survivor_health_include_buffer` | sin CHEAT | Único efecto animado nativo. |
| Crosshair | `crosshair`, `cl_crosshair_red/green/blue/alpha/thickness/dynamic` | ARCHIVE | No existen tamaño, separación ni estilo. |
| LERP / Red | `cl_interp`, `cl_interp_ratio`, `cl_updaterate`, `cl_cmdrate`, `rate` | `cl_updaterate` ARCHIVE·USERINFO, `rate` USERINFO | El servidor limita: `sv_client_min/max_interp_ratio` (1/5 por defecto), `sv_maxupdaterate` (60), `sv_maxcmdrate` (40). Presets con `cl_interp 0` para que el margen se adapte al tick. |
| FPS | `fps_max`, `cl_showfps` | sin CHEAT | Nada de precarga, caché, hilos ni «FPS boosts». |
| Controles | `m_rawinput`, `sensitivity`, script de null movement (alias `+mfwd`…) | ARCHIVE | Al quitarlo se reasigna W/A/S/D al movimiento normal: el juego guarda los binds en config.cfg. |
| Imagen | `mat_monitorgamma` (1,6–2,6), `fov_desired` (75–120), `cl_viewmodelfovsurvivor` | ARCHIVE | |
| Audio | `volume`, `snd_musicvolume`, `voice_enable`, `voice_scale` | ARCHIVE | Equivalentes al menú de opciones. |

**Descartados a propósito:** `cl_glow_brightness`, `cl_glow_blur_scale` (CHEAT); `mat_queue_mode`, `snd_mixahead`, precarga/caché/hilos (dependen del equipo); bucles con `wait` para parpadeos de color (pueden congelar el juego). **No existen en L4D2** (EITOX los marca como «el juego no los reconoce»): `cl_crosshair_size/gap/color`, `cl_disablehtmlmotd`, `cl_autowepswitch`, `cl_disablefreezecam`, `joystick_force_disabled`, `r_particle_per_second`, `snd_mute_losefocus`, `cl_glow_survivor_colorblind_*`.

La comprobación «el juego no lo reconoce» (`GameCommandCatalog`) busca el nombre en los binarios instalados: si no aparece en ninguno, no es un comando de L4D2. Lo contrario no se afirma (aparecer no prueba que funcione).

## Pendiente de comprobar en partida
- Que los glows y la mira aplicados se ven así en un servidor oficial (D5).
- El ritmo exacto del pulso: la vista previa es aproximada.
