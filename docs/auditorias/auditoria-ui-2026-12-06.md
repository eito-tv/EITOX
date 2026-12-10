# Auditoría de interfaz y propuesta «El Refugio — Minimalismo temático» — 2026-12-06

*Claude Code (Opus 5.5) para Juan. Fases 1 y 2 del encargo «Actualización integral del diseño UI/UX». Solo documentos: no cambia código, ni la planificación de la beta 0.6.0, ni ninguna decisión cerrada. **Lo que aquí se propone es una recomendación pendiente de Eito, no una decisión.***

## Resumen para la revisión

**Recomendación:** construir la 0.7 como «El Refugio — Minimalismo temático» (§4). Se conserva la identidad de L4D2 del plan [rediseno-refugio-0.7.md](../planes/rediseno-refugio-0.7.md), pero concentrada en zonas concretas (marca, navegación, Inicio, estados vacíos y las animaciones del plan), y la interfaz donde se consultan datos y se actúa pasa a ser neutra y funcional. Se llegó a ella comparando tres variantes con prototipos de la misma pantalla y con medidas (§4.4, §4.5).

![Biblioteca, Personalizar y capas superpuestas en las tres variantes, con los mismos datos y componentes](ui-2026-12-06/variantes.png)

*De izquierda a derecha: A (plan original), A refinada (recomendada) y B (identidad actual pulida). Las miniaturas son rellenos de color por categoría; los íconos de pixel art son provisionales, no el arte de Eito.*

**Qué cambia respecto al plan** (todo pendiente de DU17 y DU18):

| Plan 0.7 hoy | Propuesta | Por qué |
|---|---|---|
| Pixel art «en casi todo» (§2) | Pixel art en logo, navegación, Inicio, estados vacíos y animaciones §9 | En los datos y las acciones compite con la información (§4.4) |
| Silkscreen en títulos, botones y números | Silkscreen solo en títulos de página y logo; Rubik en el resto | Mayúsculas de píxel en acciones; parte más etiquetas (§4.4) |
| Una pintada (Permanent Marker) por pantalla como máximo | Pintadas solo en Inicio y en estados vacíos | En pantallas de datos es decoración sin función (§4.2) |
| Borde de 2 px y sombra dura de 4 px en paneles y botones (§4) | Filete de 1 px, borde de control de 3:1 y elevación por tonos; sombra corta solo en menús, avisos y diálogos | La sombra dura no se ve sobre la paleta del plan: 1,04 a 1,19:1 (§4.4) |
| Botones de al menos 44 px (§10) | 36 px por defecto, 32 en listas, 44 en «Jugar» y acciones principales | 44 px es medida táctil; WCAG pide 24 px (§4.8) |
| Acción primaria: sin definir | Acción primaria neutra y clara, a validar en la prueba de concepto | Deja el color para estados y selección (§4.3, §4.6) |
| — | Velo oscuro detrás de los diálogos | Centra la atención; es translucidez sin desenfoque (§4.3) |

**Qué no cambia:** esquinas rectas, la paleta con significado (§3 del plan), el arcoíris solo en el logo y en «Jugar», los íconos de objetos y la regla de propiedad intelectual (DU7), el menú de 7 secciones (DU8), lo simple primero (DU9), las animaciones del plan y el calendario: nada se construye en `main` antes de publicar la beta 0.6.0 (DU5).

**Decisiones que se piden** (abiertas en [DUDAS.md](../../DUDAS.md)): DU17 dirección visual (revisa DU6), DU18 tamaño de botones (revisa DU10), DU19 alcance y criterios de la prueba de concepto, DU20 si los arreglos de accesibilidad entran en la 0.6.0, y DU21 soporte del alto contraste de Windows.

**Riesgos pendientes:**
- Que A refinada acabe pareciendo una plantilla oscura con otros íconos (§4.2).
- Que Silkscreen salga borrosa a 125 % y 150 % de escala.
- Que la acción primaria neutra pierda jerarquía en el uso real.
- El rendimiento con bibliotecas de 500 a 1 000 mods, que hoy nadie ha medido.
- Los íconos y las ilustraciones definitivos, que dependen del arte de Eito.

La prueba de concepto (§4.6) y sus criterios de aceptación (§4.7) existen para despejarlos antes de rediseñar nada más.

**Cómo leer este documento:** §1 es la auditoría del estado actual; §2 es el sistema de diseño y el plan por fases (sus valores de piel quedan sustituidos por §4.3); §4 es la comparación, la recomendación, la prueba de concepto y sus criterios. §0 y §3 son la primera ronda, que se guarda como registro.

**Método.** Lectura de `Themes/Theme.xaml`, `MainWindow.xaml` y las vistas. Capturas de todas las páginas con `EITOX.exe --screenshots` sobre `main` (`680042a`) en un sandbox: 38 mods pequeños del Workshop copiados, `EITOX_DATA` y `L4D2_DIR` aparte, nada escrito en el juego real; a 1400×860 y a 1280×672 (1080p al 150 %). Contraste calculado con la fórmula de WCAG 2. Fuentes externas abiertas el 2026-12-06 (§1.6). Las capturas («antes») están fuera del repositorio, en `..\capturas-ui-antes-2026-12-06\` junto al clon, para comparar en la fase de validación.

## 0. Primera ronda: el encargo choca con el plan aprobado

*Registro de la primera ronda. Su recomendación (dirección A tal cual) queda sustituida por §4.*

- [rediseno-refugio-0.7.md](../planes/rediseno-refugio-0.7.md) §4 (DU6, decidió Eito el 2026-11-26): esquinas rectas, borde de 2 px, sombra dura de 4 px, «sin bordes redondeados, sin efecto vidrio y sin degradados en los paneles». El encargo pide lo contrario: superficies translúcidas, desenfoque, sombras suaves e iluminación al estilo HyperOS 4.
- DU5: el rediseño se construye **después de publicar la beta 0.6.0**; #35 (pruebas a mano) sigue abierta.
- DU10: primero la «piel» en `Theme.xaml` y después un PR por pantalla.

**Veredicto: la mitad del encargo es correcta y hace falta; el vidrio es mala idea para EITOX.**

Correcto: la jerarquía Usabilidad → Claridad → Consistencia → Accesibilidad → Estética, la auditoría, los tokens, la accesibilidad y los estados. La app los necesita sea cual sea el estilo (§1.3).

El vidrio no, por cuatro razones:
1. **Ya está decidido por quien decide el diseño.** Cambiarlo es reabrir DU6, y eso lo hace Eito, no un encargo.
2. **El vidrio necesita algo detrás.** HyperOS 4 lo pone sobre fondos de pantalla de colores, y Apple pide usar su vidrio transparente «solo sobre fondos visualmente ricos». El fondo de EITOX es casi negro y liso (`#0A0F1E`): desenfocar un color liso da el mismo color liso. Solo habría contenido detrás en tres sitios: las miniaturas de la biblioteca bajo las barras fijas, el banner de Inicio y las vistas previas de Sprays y Fondos.
3. **WPF no tiene desenfoque de fondo.** `BlurEffect` desenfoca el propio elemento, texto incluido. Imitarlo obliga a pintar lo de detrás con `VisualBrush` y desenfocarlo en cada cambio; con una lista de miniaturas desplazándose sale caro, y el equipo ya lo aprendió (`Theme.xaml:503`: «no blur effects: dozens of them cost CPU»). El material real de Windows (Acrylic o Mica, por DWM) solo existe en Windows 11, y EITOX admite Windows 10 desde la 1809 (`installer/EITOX.iss`, `MinVersion=10.0.17763`): parte de los usuarios no lo vería nunca.
4. **Identidad.** El encargo pide personalidad propia y no parecer una plantilla. En 2026 el vidrio con brillos es la tendencia del año (Liquid Glass de Apple, «soft light glass» de Xiaomi): adoptarlo es parecerse a todo lo demás. El pixel art de L4D2 de «El Refugio» sí es propio.

Mezclar los dos estilos (pixel art con vidrio) sería lo peor de ambos: un refugio de zombis con ventanas de spa.

**Recomendación:** dirección A (§2.1). Se mantiene «El Refugio» y se mete en su piel lo que encuentra esta auditoría: tokens, foco visible, contraste de bordes, movimiento reducido y estados. Lo que el encargo buscaba con el vidrio (profundidad, separación y jerarquía) se consigue con niveles de elevación (§2.3).

## 1. Fase 1 — Auditoría

### 1.1 Contexto
- **Qué es:** gestor de mods de Left 4 Dead 2 para Windows. WPF con .NET 10 y MVVM; una ventana principal (barra lateral de 11 entradas) y 5 ventanas secundarias.
- **Para quién:** jugadores casuales (DU9), en escritorio, a menudo con portátil 1080p al 125–150 %. Uso esporádico: entrar, montar un paquete, jugar. No es una herramienta de horas diarias.
- **Estilo actual:** azul marino casi negro, cian para acciones, violeta para la marca, degradado neón con brillo en el elemento seleccionado y en las acciones principales. Segoe UI Variable con Bahnschrift para títulos. Esquinas redondeadas.
- **Fuente de estilos:** `Themes/Theme.xaml` (764 líneas) existe, pero las vistas la saltan a menudo (§1.4).

### 1.2 Fortalezas que se conservan
- La barra lateral se pliega sola a íconos en ventanas estrechas, con «Jugar» siempre visible.
- La barra inferior fija de la biblioteca (marcados, peso, «Ver conflictos», «Crear paquete») deja la acción principal siempre a mano y el estado a la vista.
- Buscador grande, filtros plegables, vista de lista o cuadrícula y panel de detalle en la biblioteca.
- Textos de estado con pruebas (`ModPresentation`, `PackageGuide`) y diálogos propios con un solo punto de entrada (`IDialogService`).
- Listas virtualizadas y la decisión explícita de no poner desenfoques en las filas.
- Texto principal y secundario muy legibles: `TextDim` da al menos 5,6:1 sobre todas las superficies.
- Nombre accesible (`AutomationProperties.Name`) en la mayoría de botones de solo ícono.
- Escalado por monitor (PerMonitorV2) y barra de título oscura nativa (`Branding.cs`).
- Confirmación y papelera en todo lo destructivo.

### 1.3 Problemas, en el orden de la jerarquía del encargo
Capturas citadas por su nombre de archivo, del juego de 1400×860 salvo que se diga otra cosa.

**Usabilidad**

| Id | Problema | Evidencia | Impacto |
|---|---|---|---|
| U1 | Herramientas muestra cada módulo dos veces, cada vez con su interruptor: en la lista «¿Qué quieres configurar?» y en las tarjetas del centro. No está claro cuál manda. | `6-Tools.png` | Alto |
| U2 | Herramientas se sale de la ventana a 1400×860 con la barra lateral ancha: el panel del autoexec queda cortado (interruptor «Habilitar edición a mano» y botón de carpeta a medias). | `6-Tools.png` | Alto |
| U3 | Tres colores de «acción principal»: cian (`Primary`: Jugar, Analizar), degradado violeta con brillo (`Cta`: Nuevo paquete, Aplicar…) y verde (Crear paquete). Además, el elemento seleccionado del menú usa el mismo degradado que una acción: lo seleccionado llama tanto la atención como lo que hay que pulsar. | `Theme.xaml:165-198, 281` | Medio |
| U4 | Inicio repite el menú: 8 tarjetas que llevan a las mismas páginas que la barra lateral, 2 de ellas «Próximamente», sin salida (E10, ya anotado). | `1-Home.png` | Medio |
| U5 | Botones desactivados sin motivo: solo 6 controles explican por qué están apagados (`ToolTipService.ShowOnDisabled`). «Crear paquete», «Equipar en el juego» o «Guardar en carpeta…» no dicen qué falta. | `grep` | Medio |
| U6 | Sprays: dos acciones primarias compiten («Crear nuevo lienzo», en cian arriba a la izquierda, y «Añade tu imagen» en el centro), y la barra de herramientas ocupa 5 filas sin haber imagen. | `4-SprayCreator.png` | Medio |
| U7 | Los errores llegan como avisos que se cierran solos a los 7 s (`Shell.cs:113`). Si no se lee a tiempo, se pierde. | `Shell.cs` | Medio |
| U8 | Ningún atajo de teclado (`KeyBinding`: 0). Lo mínimo esperable: Ctrl+F para buscar y Esc para cerrar el panel de detalle. | `grep` | Bajo |

**Claridad**

| Id | Problema | Evidencia | Impacto |
|---|---|---|---|
| C1 | Nombres que no coinciden: «ModLoader» (página) frente a «Mis mods» (plan), «Sprites» (Inicio) frente a «Sprays» (menú), «Crosshair» (Inicio) frente a «Mira», «Menú principal» frente a «Fondos» (plan). | capturas | Medio |
| C2 | Plurales con «(s)»: 74 apariciones (`mod(s)` 34, `archivo(s)` 19, `error(es)`…). Se lee como un formulario. | `grep` | Bajo |
| C3 | Textos cortados: «Guardar en carpeta de S…», «…es del juego», «Visión de infecta…», «3 marcado(s) (669 KB) · 1 con…» y la versión «Develo…». | capturas | Medio |
| C4 | Lenguaje técnico en primer plano: Diagnóstico dice «gameinfo.txt carga 'mods'» y Paquetes vacío explica una incoherencia interna («El que crees en ModLoader no se guarda aquí solo»). DU9 ya lo cubre. | `8-Diagnostics.png`, `3-Packages.png` (1280) | Medio |
| C5 | Formatos mezclados: «2,50 GB» con coma y «1.00x» con punto; «0%» y «100 %». | `5-Backgrounds.png`, `2-Library.png` | Bajo |
| C6 | Las cifras de la cabecera de la biblioteca saltan a dos líneas a 1400 px. | `2-Library.png` | Bajo |

**Consistencia**

| Id | Problema | Evidencia | Impacto |
|---|---|---|---|
| K1 | 26 radios de esquina distintos (de 2 a 26 px), 26 tamaños de letra (9; 10; 11; 11,5; 12; 12,5; 13; 13,5…) y 190 márgenes distintos. | `grep` | Alto (mantenimiento) |
| K2 | 181 colores escritos a mano en las vistas (LibraryPage 42, Sprays 31, Tools 30, Home 20, Backgrounds 17…). Cambiar la piel en `Theme.xaml` (DU10) no los alcanza. | `grep` | Alto |
| K3 | Controles con la plantilla de Windows: `Slider` (pulgar blanco cuadrado), `Expander` («Ver detalles» con círculo blanco) y `CheckBox` sin estilo. Se notan en Menú principal. | `5-Backgrounds.png`; `Theme.xaml:320, 645, 718` | Medio |
| K4 | Etiquetas de sección en MAYÚSCULAS en unas páginas («FILTROS», «AJUSTES») y en minúscula en otras. | capturas | Bajo |
| K5 | Cada tarjeta de Inicio tiene su color (violeta, azul, naranja, verde, cian, amarillo, rosa) sin significado, en contra de «colores con significado» (plan §3). | `1-Home.png` | Bajo |

**Accesibilidad** (WCAG 2.2; niveles comprobados en el texto del W3C)

| Id | Problema | Criterio | Impacto |
|---|---|---|---|
| A1 | Foco invisible en dos sitios. En `Primary` el foco pone el borde cian sobre un botón que ya es cian, así que no cambia nada (`Theme.xaml:153, 167`). En `ComboBox` el disparador cambia `BorderBrush` de un `ToggleButton` cuya plantilla no lo usa (`Theme.xaml:636`). En toda la app `FocusVisualStyle={x:Null}`, y el foco depende de un borde de 1 px. | 2.4.7 Focus Visible (AA) | Alto |
| A2 | Los bordes de campos y casillas casi no se ven. Borde `#24325A` sobre panel: 1,41:1; casilla sin marcar `#3A4A7A`: 2,04:1; fondo de campo `Surface2` sobre `Surface`: 1,14:1. | 1.4.11 Non-text Contrast (AA, 3:1) | Alto |
| A3 | Texto violeta `#A855F7` («Cambios pendientes», «Binds todavía no tiene líneas…», píldoras): 4,45:1 sobre `Surface`, 4,06 sobre `Surface2` y 3,55 sobre `Surface3`, a 11–12 px. `TextFaint` sobre `Surface3`: 4,16. | 1.4.3 Contrast (AA, 4,5:1) | Medio |
| A4 | Ninguna animación mira «Efectos de animación» de Windows (`SystemParameters.ClientAreaAnimation`: 0 usos), y hay dos animaciones en bucle infinito en Sprays. El plan 0.7 (DU10) ya lo exige para sus animaciones. | 2.2.2 Pause, Stop, Hide (A); 2.3.3 (AAA) | Medio |
| A5 | Los avisos no tienen `AutomationProperties.LiveSetting`: el lector de pantalla no los anuncia. | 4.1.3 Status Messages (AA) | Medio |
| A6 | En Diagnóstico la gravedad solo se ve por el color de la franja izquierda; no hay ícono ni palabra en cada fila. | 1.4.1 Use of Color (A) | Medio |
| A7 | Letra de 9–10 px en 20 sitios y de 11–11,5 px en 89. WCAG no fija mínimo, pero a 1080p y 100 % los 9 px cuestan. | — | Bajo |
| A8 | La casilla de la lista mide 22×22 px, menos que 24×24 salvo que el espacio alrededor lo compense. El plan 0.7 pide 44 px para botones. | 2.5.8 Target Size (Minimum) (AA) | Bajo |
| A9 | Los diálogos se abren sin oscurecer la ventana de detrás; solo una sombra difusa de 28 px los separa. | — | Bajo |
| A10 | El modo de alto contraste de Windows se ignora: todas las plantillas usan colores fijos (`SystemParameters.HighContrast`: 0 usos). | 1.4.11 / buenas prácticas de Windows | Bajo |

**Estética**

| Id | Problema |
|---|---|
| E1 | Dos acentos compiten (cian y violeta), más un degradado neón con brillo difuso de 14–22 px (`NeonGlow` en el estilo `Cta` y `SoftGlow` en 3 sitios más): el ojo no sabe adónde ir. Es el patrón «generado por IA» que el propio encargo pide evitar. |
| E2 | Tarjetas dentro de tarjetas: módulo > bloque del bind en Herramientas; banner con píldoras dentro de una tarjeta en Inicio. |
| E3 | Barras de color decorativas encima de cada tarjeta de Inicio. |

### 1.4 Métricas (sirven también para validar después)

| Medida | Hoy |
|---|---|
| Radios de esquina distintos | 26 |
| Tamaños de letra distintos | 26 |
| Márgenes distintos | 190 |
| Colores escritos a mano en las vistas | 181, en 9 archivos |
| Animaciones que respetan «Efectos de animación» | 0 |
| Atajos de teclado | 0 |
| Controles que explican por qué están desactivados | 6 |
| Plurales con «(s)» | 74 |

### 1.5 Aplicaciones parecidas
*Conocimiento previo, no revisado en vivo el 2026-12-06. Enlaces oficiales para comprobarlo.*

| App | Qué resuelve bien | Qué se toma | Qué no |
|---|---|---|---|
| [Vortex](https://github.com/Nexus-Mods/Vortex) (Nexus Mods) | Conflictos marcados en la propia fila con su acción; centro de notificaciones que no se borra solo | Errores que se quedan hasta cerrarlos (U7); conflicto visible en la fila | Densidad y jerga para usuarios avanzados |
| [Mod Organizer 2](https://github.com/ModOrganizer2/modorganizer) | Prioridad explícita por orden, con arrastre | Ya está en Conflictos («Mayor / Menor prioridad») | Dos paneles densos: no es para casuales |
| [r2modman](https://github.com/ebkr/r2modmanPlus) | Se elige perfil primero; «con mods» y «sin mods» como dos botones claros | Paquete = perfil; jugar con o sin paquete, a la vista | — |
| [CurseForge](https://www.curseforge.com/download/app) | Una sola acción por tarjeta («Play») | Una acción principal por tarjeta | — |
| [Steam](https://store.steampowered.com/about/) | Un único «Jugar», siempre del mismo color | «Jugar» con el color de marca y ese color en ningún otro sitio (plan §3) | — |

Ninguno usa vidrio: en esta categoría el protagonista es el contenido (miniaturas y listas) sobre superficies opacas.

### 1.6 Referencias consultadas
**Abiertas el 2026-12-06:**
- [Xiaomi HyperOS 4](https://www.mi.com/global/hyperos/) (oficial). Habla de «soft light glass», efectos de luz al tocar y al arrastrar, y transparencia que se adapta al contenido. Su nota 2 avisa de que el efecto del vidrio varía según el hardware. Despliegue global desde principios de noviembre de 2026. Lo que aporta: el vidrio va ligado al fondo de pantalla de detrás y a móviles potentes; se traslada poco a una app de escritorio de fondo liso.
- [GSMArena, 13-08-2026](https://www.gsmarena.com/xiaomi_unveils_hyperos_4_with_a_new_glass_look_ui_customizations_and_more_ai-news-74161.php) (secundaria): anuncio de HyperOS 4 y su aspecto de vidrio con refracción.
- [Microsoft Learn: Acrylic](https://learn.microsoft.com/en-us/windows/apps/design/style/acrylic). Solo en superficies pasajeras (menús, desplegables, paneles que se cierran al hacer clic fuera); nunca en fondos grandes ni en capas superpuestas. Pasa a color sólido con la transparencia de Windows apagada, con ahorro de batería, en equipos modestos y en alto contraste. Desaconseja texto de color de acento sobre acrylic. Lo que aporta: es la versión de Windows del «vidrio sutil» que pide el encargo, y ya trae sus límites.
- [Microsoft Learn: Mica](https://learn.microsoft.com/en-us/windows/apps/design/style/mica). Capa base de ventanas de larga vida, tomada del fondo de escritorio; Windows 11 como mínimo. Lo que aporta: se descarta, porque tiñe los colores de la marca con el fondo de pantalla de cada usuario.
- [Apple HIG: Materials](https://developer.apple.com/design/human-interface-guidelines/materials). El vidrio va en la capa funcional (barras, navegación) sobre el contenido, nunca en el contenido; «con moderación»; el transparente solo sobre fondos ricos; los ajustes de accesibilidad reducen la transparencia. Lo que aporta: lo mismo que Microsoft.
- [WCAG 2.2](https://www.w3.org/TR/WCAG22/) (Recomendación del W3C del 12-12-2024): criterios y niveles de §1.3.
- [Nielsen Norman Group: 10 heurísticas](https://www.nngroup.com/articles/ten-usability-heuristics/). Las que más incumple EITOX hoy: estado del sistema (U5, U7), consistencia y estándares (U3, C1, K1–K5), diseño estético y minimalista (U4, E1–E3), y ayudar a reconocer y recuperarse de errores (U7, C4).

**No revisada hoy (conocimiento previo):** [Material 3, elevación](https://m3.material.io/styles/elevation/overview): en tema oscuro expresa la elevación con superficies de distinto tono más que con sombras.

### 1.7 Limitaciones técnicas
- **Desenfoque:** WPF no desenfoca lo que hay detrás de un elemento (§0, punto 3). Un efecto sobre un elemento con texto le quita además el ClearType.
- **Materiales de Windows:** el fondo de sistema de DWM (`DWMWA_SYSTEMBACKDROP_TYPE`) solo se aplica a ventanas de nivel superior y desde Windows 11 22H2. Los menús, desplegables y tooltips de WPF son ventanas emergentes con `AllowsTransparency`; que DWM no pinte su fondo es una **hipótesis**, a confirmar con una prueba de una hora si alguien quiere seguir por ese camino.
- **Pixel art (dirección A):** solo se ve nítido a escala entera. El plan ya lo cubre para los sprites (§10). Silkscreen es una fuente de rejilla de 8 px: a 125 % su texto saldrá suavizado. Ver riesgos (§2.7).
- **Tema Fluent de .NET:** descartado; sustituiría las plantillas propias.

## 2. Fase 2 — Propuesta

### 2.1 Dirección (primera ronda)
*Superada: Juan eligió A como punto de partida y la segunda ronda recomienda A refinada (§4). La tabla se guarda como registro.*

| | **A. «El Refugio» + sistema** (recomendada) | B. Identidad actual pulida | C. Vidrio HyperOS como pide el encargo |
|---|---|---|---|
| Qué es | El plan 0.7 tal cual, más §2.2–2.5 | Paleta y fuentes de hoy, un solo acento, sin neón; profundidad por niveles; sin desenfoque | Superficies translúcidas, desenfoque, brillos, sombras suaves |
| Decisiones nuevas | Ninguna (DU6 sigue) | Eito reabre DU6 | Eito reabre DU6 |
| Identidad | Propia (L4D2) | La de hoy, más sobria | La tendencia de 2026 |
| Coste | El del plan, más los tokens | Medio | Alto, más la prueba técnica en WPF |
| Riesgo principal | Pixel art y fuente de píxel a escalas no enteras | Bajo | Rendimiento, legibilidad y nada en Windows 10 |

§2.2 a §2.5 valen igual para A y B; solo cambian los valores de la piel.

### 2.2 Sistema de diseño
Proporcional a la app: tokens al principio de `Themes/Theme.xaml`, sin archivo ni librería nuevos. Las vistas solo usan tokens. *La estructura vale tal cual; los valores propios de A (sombra dura, fuentes, 44 px) quedan sustituidos por los de A refinada en §4.2 y §4.3.*

- **Color (nombres por función, no por tono).** Fondo, Panel, Metal (superficie elevada), Superposición; Texto y Texto secundario (se juntan `TextDim` y `TextFaint`: dos niveles bastan); Bien, Aviso, Peligro, Selección; **Acción** (un solo color para la acción primaria); **Marca** (el arcoíris, solo en el logo y en «Jugar»); **Foco**. Dos nuevos que el plan no tiene: **Borde de control**, con 3:1 sobre su fondo (A2), y **Velo** (Fondo al 60 %). En A los valores son los del plan §3. Se quitan `NeonGradient`, `NeonGlow`, `SoftGlow` y los colores sin función (`Orange`, `Blue`, `Pink`…) cuando no queden usos.
- **Tipografía:** 5 tamaños: 12 (pie y etiquetas), 14 (texto), 16 (subtítulo), 20 (sección) y 28 (título de página). Mínimo 12. Pesos: normal y seminegrita. En A, las fuentes del plan §2.
- **Espaciado:** base 4: 4, 8, 12, 16, 24 y 32. Rellenos fijos para los cinco componentes base; los márgenes de las vistas pasan a la escala al rehacer cada pantalla.
- **Radios:** A: 0 en todo (plan §4). B: dos valores (4 en controles, 8 en superficies) y píldora.
- **Elevación (4 niveles):** 0 Fondo; 1 Panel (borde); 2 Flotante: menús, desplegables, tooltips y avisos (borde y sombra dura de 4 px en A, sombra corta en B); 3 Modal (velo y nivel 2).
- **Movimiento:** tres duraciones: 100 ms (pasar el ratón, pulsar), 150 ms (abrir menús y emergentes) y 250 ms (página y diálogo); salida suave, sin rebote (se quita el `BackEase` del logo). Todo a 0 si Windows tiene las animaciones apagadas. Las animaciones de pixel art del plan, a 12 fps.
- **Foco:** un único `FocusVisualStyle`: contorno de 2 px del color Foco, separado 2 px, en todo lo enfocable. Se quita `FocusVisualStyle={x:Null}`.
- **Estados de cada componente:** normal, encima, pulsado (en A se hunde 2 px), foco, desactivado con motivo, cargando, seleccionado y error.
- **Puntos de adaptación:** el que ya pliega la barra lateral, más uno: por debajo de unos 1400 px de ancho, Herramientas pasa de 3 columnas a 2 (U2).

### 2.3 Profundidad sin vidrio (qué queda del glassmorphism)
*Ampliado y medido en §4.3; la barra translúcida que aquí se planteaba se probó y se descartó.*
- **En A:** sin vidrio. La jerarquía la dan los niveles de elevación. La única translucidez es el **velo** detrás de los diálogos: oscurece la app y centra la atención, y en WPF es un rectángulo semitransparente, sin coste. No es vidrio, pero conviene que Eito lo confirme (§3).
- **En B:** lo mismo, más un filo de luz de 1 px en el borde superior de las superficies flotantes (la «luz» de HyperOS, sin desenfoque), con la transparencia de Windows respetada.
- **C, descartada:** ver §0. Si aun así se quisiera probar, el único sitio con algo detrás es la barra inferior de la biblioteca sobre las miniaturas; se haría primero allí, con prueba técnica y medida de fotogramas antes de extenderlo.

### 2.4 Componentes
**Se rehacen, por orden de impacto:**
1. **Botón:** 4 variantes como máximo: Primaria (Acción), Secundaria, Fantasma y Peligro. Desaparece `Cta`; «Jugar» usa Marca. Todos los estados, y el desactivado dice el motivo.
2. **Foco** en toda la app (A1).
3. **Campos de texto y desplegables:** borde con 3:1 y foco arreglado (A1, A2).
4. **Casilla e interruptor:** mínimo 24 px, borde con 3:1 (A2, A8).
5. **`Slider`, `Expander` y `CheckBox`:** plantillas propias (K3).
6. **Elemento seleccionado del menú:** sin degradado; color Selección y un indicador (U3, E1).
7. **Avisos:** se anuncian al lector de pantalla; los de error se quedan hasta cerrarlos; ícono y palabra de gravedad (A5, U7).
8. **Diálogo:** velo y nivel 3 (A9).
9. **Fila de Diagnóstico:** ícono y palabra de gravedad; lo simple primero y lo técnico en «Ver detalles» (A6, C4, DU9).
10. **Tarjeta:** un solo estilo y nunca una dentro de otra (E2).

**Se conservan:** barra lateral plegable, barra inferior de la biblioteca, buscador, panel de detalle, vista de lista o cuadrícula, `IDialogService`, el mecanismo de avisos (con los arreglos de arriba), `ListReorder` y `DropDown`.

### 2.5 Navegación, composición e interacción
El menú de 7 secciones, «Reparar» con pestañas, lo simple primero y la guía de 3 pasos ya están decididos (plan §7–8); no se repiten. Esta auditoría añade:
- **Herramientas (Personalizar):** una sola lista de módulos a la izquierda, el módulo abierto en el centro y el autoexec a la derecha, plegable por debajo de 1400 px. Un interruptor por módulo (U1, U2).
- **Inicio:** fuera la rejilla de 8 tarjetas que repite el menú y las de «Próximamente». Inicio muestra el estado (paquete activo, avisos, «Jugar») y dos o tres accesos (U4).
- **Sprays:** un solo primer paso («Añade tu imagen»); «Crear nuevo lienzo» pasa a secundario; las herramientas aparecen cuando hay imagen (U6).
- **Botones desactivados:** dicen qué falta (U5).
- **Atajos:** Ctrl+F busca y Esc cierra el panel de detalle o el diálogo (U8).
- **Textos:** plurales de verdad con una función en `ModPresentation` y su prueba (C2); números en formato español: coma decimal y «100 %» (C5); los nombres del plan §7 en toda la app (C1).

### 2.6 Prototipos
Hechos en la segunda ronda (§4.4) en HTML, limitados a técnicas que WPF hace barato. La comprobación en la app real es la prueba de concepto (§4.6).

### 2.7 Riesgos
- **Técnicos:** sustituir 181 colores puede mover tonos sin querer; por eso la fase 1 no debe cambiar nada visible, y se comprueba con capturas antes y después. Las plantillas nuevas de `Slider` y `Expander` pueden destapar maquetaciones que dependían de las de Windows.
- **Funcionales:** reordenar Herramientas toca los enlaces de `ToolsViewModel`, no su lógica. Hacerlo antes de la beta invalidaría parte de #35 (DU5).
- **Visuales (A):** Silkscreen en botones con frases largas («Guardar el paquete instalado») en mayúsculas de píxel se lee peor, y a 125 % se suaviza. Propuesta de matiz para Eito: Silkscreen solo en etiquetas de una o dos palabras y en números; Rubik en el resto.
- **Contraste no textual (A):** el plan comprobó el contraste del texto, no el de los bordes. Metal `#1d2638` da 1,25:1 sobre Panel y 1,33:1 sobre Fondo: sirve para separar paneles, no para marcar el borde de un campo o una casilla, que necesita 3:1. El borde de control tiene que ser otro color.
- **Equipo:** `Views/` y `Themes/` van a cambiar mucho; un PR por pantalla y sin PR grandes de interfaz en paralelo (plan §10).

### 2.8 Plan de implementación (tras la aprobación y, salvo la fase 0, tras la beta)
Cada fase con `dotnet test` y capturas antes y después a 1400×860 y 1280×672, comparadas con las de esta auditoría.

| Fase | Qué | Depende de | Cambio visible |
|---|---|---|---|
| 0 | Arreglos de accesibilidad y de corte: foco (A1), bordes de campos (A2), texto violeta (A3), avisos anunciados (A5), Herramientas cortada (U2), textos cortados (C3). Candidata a entrar en la 0.6.0 como arreglos pequeños si Eito lo acepta (DU5). | — | Mínimo |
| 1 | Tokens con los valores actuales; los 181 colores, radios y tamaños de las vistas pasan a tokens. Tras ella, cambiar la piel es tocar un archivo. | — | Ninguno |
| 2 | Componentes base (§2.4) y movimiento reducido. | 1 | Sí |
| 3 | Piel de la dirección elegida; en A, fuentes con sus licencias en `THIRD-PARTY-NOTICES.md` y `CREDITOS.md`. | 2 | Sí |
| 4 | Una pantalla por PR, por impacto: Biblioteca, Personalizar, Inicio, Paquetes, Sprays, Fondos y Reparar. | 3 | Sí |
| 5 | Validación completa e informe final con antes y después. | 4 | — |

### 2.9 Fuera de alcance
Lógica de negocio, el motor y dependencias nuevas (las fuentes son archivos, no paquetes); el tema claro, que hoy no existe; el tema Fluent de .NET.

## 3. Decisiones de la primera ronda: dónde quedaron
1. **Dirección:** Juan eligió A como punto de partida; la segunda ronda recomienda A refinada → DU17.
2. **Fase 0 en la 0.6.0** → DU20.
3. **Velo detrás de los diálogos** → dentro de DU17.
4. **Silkscreen solo en etiquetas cortas y números** → superada: DU17 la limita a títulos de página y logo.
5. **Alto contraste de Windows (A10)** → DU21.

Cuando Eito decida: los cambios van al plan [rediseno-refugio-0.7.md](../planes/rediseno-refugio-0.7.md) en lugar de a un documento nuevo, y se añade a `AGENTS.md` que las vistas solo usan tokens de `Theme.xaml` (hoy no es cierto: K2). La jerarquía de prioridades ya está en `AGENTS.md` (decidió Juan, 2026-12-06).

## 4. Segunda ronda: «El Refugio — Minimalismo temático»

*Petición de Juan (2026-12-06): mantener la identidad de L4D2 sobre una base minimalista y funcional, con unos objetivos del vidrio (ligereza, profundidad, separación, refinamiento) que no dependan del desenfoque. Proporción orientativa: 80 % función y 20 % ambientación.*

### 4.1 Veredicto
**Correcto, con matices.** La preocupación de Juan se confirma con datos: el plan tal como está satura y, además, dos de sus rasgos no funcionan sobre su propia paleta (§4.4). Los matices:
1. **El riesgo de la variante es acabar siendo B con otros íconos**, es decir, una plantilla oscura genérica. El 20 % temático no puede quedarse en decoración: tienen que ser unas pocas **firmas de sistema**, aplicadas siempre igual (§4.2).
2. **El 80/20 se reparte por zonas y funciones, no por porcentaje.** Una regla que cualquiera puede aplicar sin medir: *donde el usuario lee o manipula datos, la interfaz es neutra; donde hay marca, momentos o ausencia de datos, va la ambientación.*
3. **Inicio no es una zona temática entera:** su banner y su ilustración sí; el estado (paquete activo, avisos, «Jugar») es información y va neutro.
4. **Revisa DU6 y DU10**, que son de Eito: se presenta como propuesta de revisión (§4.8), no como hecho.

### 4.2 Reglas de la variante
**Firmas de identidad** (lo que hace que no sea B):
- Geometría recta: sin esquinas redondeadas, como en el plan. Es distintiva, no añade ruido y no cuesta nada.
- Paleta con significado del plan §3: verde, ámbar, rojo y cian significan siempre lo mismo.
- Arcoíris solo en el logo y en «Jugar» (borde de 2 px).
- Íconos de pixel art en la navegación, a escala entera (12×12 dibujados al doble).
- Silkscreen solo en el título de cada página y en el logo.

**Personalidad por ejecución, no por cantidad.** La identidad no se gana añadiendo decoración, sino aplicando estas pocas decisiones sin excepciones:
- Rejilla de 4 px sin excepciones: alineaciones y espaciados exactos.
- Un estilo de ícono por zona: pixel art en la navegación y en los estados vacíos, línea (Segoe Fluent) en la interfaz. Nunca los dos en la misma fila.
- Pixel art siempre a escala entera y con vecino más cercano; nunca a 1,5×.
- Un color, un papel (§4.3), sin excepciones.
- Movimiento con las tres duraciones de siempre.
- Textos con voz propia y cercana: frases cortas, lo técnico en «Ver detalles» (DU9), sin «(s)».
- Estados vacíos con ilustración y una sola acción: es el sitio natural de la ambientación, porque no tapa ningún dato.

Indicador orientativo: si en la prueba de 5 segundos (§4.6) la gente no relaciona la app con L4D2 sin que se le nombre el juego, se revisa la ejecución de estas firmas antes de añadir ningún adorno.

**Zona temática:** logo, banner e ilustración de Inicio, estados vacíos, las dos animaciones del plan §9 (arranque y paquete), íconos de navegación y lo que muestra el juego (vista previa de Glows, de la mira o de los fondos).

**Zona neutra:** biblioteca, listas, filtros, buscador, formularios, Personalizar, Reparar, diálogos, avisos y menús. Rubik en todo el texto y los botones; números en Rubik; íconos de línea (Segoe Fluent, los de hoy).

**Lo que la variante evalúa y deja fuera** (cada elemento tiene que justificar su presencia):

| Elemento | Decisión | Por qué |
|---|---|---|
| Texturas industriales | Fuera de la zona neutra; como mucho en el banner y en ilustraciones | Ruido detrás de datos; no aportan función |
| Bordes gruesos (2 px) | Solo para el foco y la selección | Si todo tiene 2 px, el foco y la selección dejan de destacar |
| Sombra dura | Fuera | No se ve sobre esta paleta (§4.4) |
| Fuente de píxel | Título de página y logo | En botones y etiquetas obliga a mayúsculas, parte más etiquetas y las comillas «» parecen «<<» (§4.4) |
| Ornamentos temáticos | Solo en estados vacíos e ilustraciones | Donde no hay datos que tapar |
| Pintadas (Permanent Marker) | Solo en Inicio y en estados vacíos | En pantallas de datos, decoración sin función |
| Colores de acento | Uno por significado; la acción primaria, neutra (§4.3) | Que un color signifique una sola cosa |
| Animaciones | 100/150/250 ms en la interfaz; las del plan §9 como momentos | Fluidez sin esperas; respetan «Efectos de animación» |
| Contenedores y separadores | Filetes de 1 px, sin tarjeta dentro de tarjeta | Separar sin encajonar |

### 4.3 Los objetivos del vidrio, sin vidrio
Todo con lo que WPF hace barato. Nada de desenfoque ni de efectos sobre listas.

| Objetivo | Técnica | Coste en WPF |
|---|---|---|
| Profundidad y separación de capas | Cuatro tonos de superficie: Fondo `#05070d`, Panel `#0c111b`, Elevado `#121927`, Superpuesto `#182132`. Lo más alto es lo más claro, como hace Material 3 en tema oscuro | Ninguno (colores sólidos) |
| Bordes delicados | Filete de 1 px `#1a2230` para separar paneles; borde de control `#64718a` (≥3:1) solo donde identifica un control | Ninguno |
| Iluminación discreta | Línea de luz de 1 px en el borde superior de lo elevado (blanco al 6 %) | Un `Border` más |
| Elevación de capas superpuestas | Tono Superpuesto, borde algo más claro y sombra corta y suave, **solo** en menús, avisos y diálogos (3 o 4 elementos a la vez como mucho) | `DropShadowEffect` en pocos elementos: bajo. Nunca en filas ni tarjetas |
| Foco en el diálogo | Velo de Fondo al 60 % detrás de los diálogos | Un rectángulo con alfa |
| Jerarquía | La barra lateral un poco más apagada que el contenido (texto `#8593a8`, 5,17:1); la acción primaria es la única superficie clara | Ninguno |
| Acción primaria refinada | Botón claro `#e8edf5` con texto oscuro (17,1:1): el color queda libre para significar estados y selección | Ninguno |
| Fluidez | Hover 100 ms, emergentes 150 ms, página y diálogo 250 ms, solo opacidad, color y desplazamiento; todo a 0 con las animaciones de Windows apagadas | Bajo (opacidad y transformaciones) |

**Vidrio ligero experimental: probado y descartado.** Se probó la barra inferior de la biblioteca al 90 % de opacidad sobre las miniaturas (captura `r-exp.png` del prototipo, fuera del repositorio). El contraste aguanta (13,6:1 en el peor caso, con una miniatura blanca detrás), pero el texto de las tarjetas se transparenta bajo el resumen de la barra: son dos capas de texto superpuestas, justo el ruido que se quiere evitar. Al 94 % ya no se nota la translucidez. La única translucidez que se queda es el velo de los diálogos.

### 4.4 Prototipos
**Qué son.** Una sola página HTML con Biblioteca y Personalizar en las tres variantes, con los mismos datos (11 mods reales del sandbox), la misma maqueta y los mismos componentes. Solo cambia la piel. Usa solo técnicas con equivalente barato en WPF: colores sólidos, alfa, bordes, sombras en pocos elementos y degradado solo en la marca. Las fuentes son las del plan (Silkscreen y Rubik, OFL, descargadas de `google/fonts`). Los íconos de pixel art son **provisionales**, dibujados para la prueba: no representan el arte de Eito.

**Dónde están.** El prototipo y sus capturas originales están fuera del repositorio, en `..\prototipos-ui-2026-12-06\` en el equipo de Juan: llevan miniaturas de mods del Workshop de otros autores, que no se suben a git ni se publican. En el repositorio solo va [ui-2026-12-06/variantes.png](ui-2026-12-06/variantes.png), generada con miniaturas de relleno (un color por categoría). Los títulos y autores que se ven son los nombres públicos de los mods, usados como datos de ejemplo.

**Lo que no prueban.** Cómo renderiza WPF el texto de Silkscreen a 125 % y 150 %, el rendimiento real y el uso con el teclado en la app. Para eso está la prueba de concepto (§4.6).

**Lo que se vio:**
- **A (plan):** acciones, pestañas, etiquetas y números en mayúsculas de píxel; las comillas «» se leen casi como «<<» en el título del diálogo. Silkscreen es más ancha: a 1400 px se parten 3 de los 9 nombres de módulo, frente a 2 con Rubik, y la cuarta pestaña («Armas y objetos») no cabe. La sombra dura de 4 px no se distingue: negro sobre `#05070d`, `#0c111b` y `#121927` da 1,04, 1,11 y 1,19:1.
- **Común a las tres** (fallo de la maqueta, no de la piel): a 1280×672 la lista de módulos necesita desplazarse y el botón de carpeta del autoexec queda cortado. Confirma U2: el autoexec tiene que poder plegarse por debajo de 1400 px.
- **A refinada:** misma información, lectura más rápida. Cada color tiene un único papel (cian: selección y foco; claro: acción; arcoíris: «Jugar»; ámbar, rojo y verde: estados). La identidad se reconoce por la navegación, el título y la geometría.
- **B:** limpia pero genérica. El cian significa a la vez selección, acción primaria y «Jugar» (U3 sigue), y el borde de control da 2,63:1 sobre los menús: habría que aclararlo.

### 4.5 Comparación

| Criterio | A · plan | A refinada | B · actual pulida |
|---|---|---|---|
| Usabilidad | Botones de 44 px en todo: menos sitio y etiquetas partidas | Botones de 36 px (32 en listas, 44 en «Jugar») | Igual que A refinada |
| Claridad | Mayúsculas de píxel en acciones y etiquetas; «» confusas | Un color, un significado | Cian con tres papeles |
| Consistencia | Alta, pero con más excepciones (qué va en píxel y qué no) | Alta; reglas cortas (§4.2) | Alta |
| Accesibilidad | Texto ≥4,97:1 y bordes de control ≥3,28:1, como A refinada; la fuente de píxel en mayúsculas lee peor | Texto ≥4,97:1; bordes de control ≥3,28:1 | Texto ≥5,08:1; borde de control 2,63:1 en menús (falla) |
| Densidad | Controles de 44 px: barras y pestañas más altas; en las listas, parecida | Controles de 36 px | Igual que A refinada |
| Identidad | La más fuerte, a costa de ruido | Reconocible, controlada | Débil (genérica) |
| Carga cognitiva | Alta | La más baja | Media |
| Rendimiento | Bueno si la sombra dura es un rectángulo; malo si se hace con efectos en cada tarjeta | Bueno | Bueno |
| Complejidad técnica | Fuente de píxel a 125 % y 150 %; unos 30 íconos de píxel | Silkscreen solo en títulos grandes; unos 10 íconos de píxel e ilustraciones | La menor (fuente de íconos) |
| Mantenimiento | El más caro (arte para todo) | Medio | El más barato |
| Compatibilidad | Windows 10 y 11 | Windows 10 y 11 | Windows 10 y 11 |
| Calidad estética | Menú de videojuego | Producto | Plantilla oscura |

**Recomendación revisada: A refinada**, como propuesta de revisión de DU6 y DU10 para Eito (§4.8). Mantiene lo mejor de A (identidad, geometría, paleta con significado) y quita lo que no funciona (sombra dura invisible, fuente de píxel en la interfaz, 44 px en todo).

### 4.6 Prueba de concepto en WPF (pendiente de DU19)
**Para qué.** Comprobar en la app real lo que el HTML no puede: la nitidez de Silkscreen según el escalado, el rendimiento con bibliotecas grandes, la accesibilidad y si alguien entiende la pantalla sin que se la expliquen.

**Alcance.** Biblioteca (cuadrícula y lista), con su panel de detalle, los filtros, el menú «Más acciones», un aviso, el diálogo de desinstalar y la barra lateral. Personalizar queda cubierta por los prototipos; su cambio de estructura (U1) es una decisión aparte.

**Dónde y cómo.** Dos ramas que no se fusionan, así que `main` y la beta no cambian (DU5):
- `poc/medicion`: `main` más un registro de tiempos de fotograma que solo se activa con `EITOX_PERF=1` (unas 20 líneas sobre `CompositionTarget.Rendering`). Es la base de comparación, para medir `main` y la prueba exactamente igual.
- `poc/refugio-minimalista`: `poc/medicion` más la piel. Se aplican los tokens de §4.3 a lo que usa Biblioteca y los colores escritos a mano de `LibraryPage.xaml` pasan a tokens. Se incrustan Silkscreen y Rubik con sus licencias, se añade un `FocusVisualStyle` común y los 7 íconos de navegación provisionales (PNG con `BitmapScalingMode=NearestNeighbor`), y las animaciones pasan a 0 si `SystemParameters.ClientAreaAnimation` es falso. **Sin cambios de lógica:** el diff solo toca `Themes/`, `Views/LibraryPage.xaml`, la barra lateral de `MainWindow.xaml`, `Assets/` y los avisos de licencias.

**Datos de prueba**, sin complejidad añadida ni material de terceros:
- Un script en `scripts/pruebas/` genera N addons con el `VpkWriter` del propio proyecto, cargado desde la DLL compilada (sin proyecto ni dependencia nuevos).
- Los addons tienen títulos, autores y categorías variados, títulos de más de 80 caracteres, contenido de varios tipos (texturas, modelos y scripts, para que la clasificación varíe), algunos con advertencias o solo para campaña, y una mezcla de Workshop y locales.
- Miniaturas de relleno generadas (JPEG de color con texto), del tamaño habitual de las del Workshop, que no se usan por ser de terceros.
- Escenarios: biblioteca vacía, 10, 100, 500 y 1 000 addons.

**Rendimiento y escalabilidad.** Cada medida en las dos ramas, con el mismo equipo y el mismo sandbox; tres repeticiones y se toma la mediana.

| Medida | Cómo |
|---|---|
| Tiempo hasta ver la biblioteca y memoria en reposo | `scripts/medicion/medir-arranque.ps1` (ya existe) |
| Fluidez al desplazar rápido, en cuadrícula y en lista | Con `EITOX_PERF=1`: percentil 95 del tiempo de fotograma y porcentaje de fotogramas de más de 33 ms durante 10 s de rueda continua |
| Búsqueda y filtrado | Tiempo desde la última tecla hasta la lista actualizada, con 1 000 addons |
| Selección múltiple | «Seleccionar todos» y 50 marcados a mano: tiempo de respuesta |
| Abrir y cerrar paneles | Detalle, filtros y menú: tiempos de fotograma durante la transición |
| CPU y memoria | Contadores del proceso: CPU media al desplazar y memoria privada en reposo y tras desplazar |

**Adaptabilidad.**
- **Escalado de Windows:** 100, 125, 150 y 175 %, y 200 % si el monitor lo permite.
- **Ventanas:** 1024×600 (el mínimo de la app), 1280×672, 1400×860, 1920×1080 maximizada y 2560×1440.
- **Silkscreen:** nitidez del título en cada escalado, con el renderizado de texto por defecto y con `TextOptions.TextRenderingMode="Aliased"`. Si a 125 % no sale nítida, se aplica la alternativa (título en Rubik, o rótulo en imagen de píxel a escala entera) antes de seguir.
- **Textos largos:** títulos y autores largos, y etiquetas de botón alargadas a propósito: nada se corta ni se solapa, salvo el título de un mod, que se recorta con «…» y muestra el texto completo al pasar el ratón.
- **Estados y densidad:** biblioteca vacía (estado vacío temático), filtro sin resultados y 1 000 addons; tarjetas visibles por pantalla frente a `main` en cada tamaño.

**Accesibilidad.**
- Teclado: recorrido completo con Tab, Mayús+Tab, flechas, Enter, Espacio y Esc. Todo control alcanzable, en orden lógico y con el foco visible siempre.
- Narrador: nombra todos los controles, incluidos los de solo ícono, dice el estado de las casillas y anuncia los avisos.
- Contraste: un script sobre los tokens (texto ≥4,5:1, no textual ≥3:1) y revisión de capturas en reposo, encima, foco y desactivado.
- Tamaños y separación: todo objetivo de al menos 24×24 px o con espacio suficiente alrededor (2.5.8). Se mide con Accessibility Insights for Windows (gratuita, de Microsoft) si se aprueba instalarla; si no, a mano sobre capturas.
- Movimiento reducido: con «Efectos de animación» apagado, ninguna animación.
- Alto contraste (DU21): con un tema de contraste de Windows, se anota qué se lee y qué no. Implementar el soporte depende de DU21.

**Usabilidad, con 3 a 5 jugadores casuales de L4D2.**
- **Protocolo:** las mismas tareas en `main` y en la prueba, la mitad de las personas empezando por cada una para no sesgar por aprendizaje, y con la biblioteca de 100 addons. **Sin explicar la interfaz antes.** Se pide que piensen en voz alta; el observador no ayuda salvo bloqueo de 2 minutos, que cuenta como fallo.
- **Prueba de 5 segundos al empezar:** «¿qué crees que es esto?», «¿qué harías primero?» y «¿qué botón pulsarías para crear tu paquete?».
- **Tareas:**
  1. Buscar «Tank» y añadir ese mod al paquete.
  2. Decir cuál de los marcados tiene advertencias y qué significa.
  3. Crear el paquete.
  4. Encontrar «Abrir carpeta de addons».
  5. Quitar un mod del paquete.
  6. Empezar a desinstalar un mod y cancelar.
  7. Ver solo los marcados.
- **Se observa:**
  - dónde buscan primero, el tiempo y los errores de cada tarea;
  - las dudas en voz alta;
  - si identifican la acción principal;
  - si entienden los estados (marcado, bloqueado, con advertencias);
  - la densidad percibida («¿se ve cargada, vacía o bien?»);
  - qué diferencias notan con la interfaz actual.
- **Resultados:** se escriben como observaciones por persona, sin porcentajes que aparenten una validación estadística.

**Validación de la acción primaria neutra.**

| Pregunta | Cómo se comprueba | Falla si |
|---|---|---|
| ¿Se identifica la acción principal? | Prueba de 5 segundos y tarea 3 | Más de una persona duda o señala otro botón |
| ¿Compiten las acciones secundarias? | Regla: una sola superficie clara por pantalla. Prueba de desenfoque: la captura desenfocada a 8 px debe destacar la acción principal | En la captura desenfocada destaca más otro elemento |
| ¿Se confunde la selección con una acción? | Tareas 1 y 5: si pulsan una tarjeta marcada creyendo que es un botón, o al revés | Le pasa a alguien |
| ¿El minimalismo quita jerarquía? | Prueba de desenfoque frente a `main` y tiempo de la tarea 3 | La tarea 3 es más lenta que en `main` |

Si falla, las alternativas, de la más barata a la más cara:
1. **Mantener la neutra y reforzarla:** ícono, peso y más espacio alrededor. No toca la paleta, pero quizá no baste.
2. **Acción primaria verde:** en la paleta el verde ya significa algo positivo («bien»), y construir o aplicar encaja. Riesgo: confundirla con los puntos de estado verdes.
3. **Acción primaria cian y selección con otro tratamiento** (contorno claro y marca). El cian conserva un único papel, pero cambia de cuál.

**Esfuerzo:** estimación, unos 3 días de trabajo más las sesiones con jugadores; la ampliación de escenarios añade aproximadamente un día a lo que se estimó al principio.

### 4.7 Criterios de aceptación (fijados antes de empezar)
La comparación es siempre contra `poc/medicion`, es decir, `main` medido igual. La dirección se acepta si se cumplen **todos los obligatorios** y la prueba **demuestra las mejoras**. El aspecto es el último criterio, no el único.

**Obligatorios** (si uno falla, no se sigue: se corrige o se replantea con las alternativas de §4.6):
1. **Integridad funcional:** `dotnet test` en verde, el diff no toca lógica, y buscar, filtrar, ordenar, favoritos, marcar, seleccionar todos, conflictos, crear paquete, detalle y menú funcionan igual que en `main`.
2. **Rendimiento:** con 100, 500 y 1 000 addons, el percentil 95 del fotograma, la CPU media y la memoria no empeoran más de un 10 % frente a `main`; la búsqueda y el filtrado no son más lentos.
3. **Accesibilidad:**
   - texto ≥4,5:1 y elementos no textuales ≥3:1 en todos los tokens y estados;
   - foco visible en todo el recorrido con teclado;
   - Narrador nombra todos los controles y anuncia los avisos;
   - objetivos de al menos 24×24 px;
   - ninguna animación con los efectos de Windows apagados.
4. **Adaptabilidad:**
   - ningún texto de interfaz cortado ni solapado a 1024×600, 1280×672 y 1400×860, ni a 100, 125 y 150 %;
   - el título en Silkscreen sale nítido a esos escalados, o se ha aplicado la alternativa.

**Mejoras que la prueba tiene que demostrar frente a `main`:**

| Ámbito | Medida | Hoy en Biblioteca | Objetivo |
|---|---|---|---|
| Consistencia | Colores escritos a mano en `LibraryPage.xaml` | 42 | 0 |
| Consistencia | Radios de esquina distintos | 8 | 1 (0 px), más el del interruptor |
| Consistencia | Tamaños de letra distintos | 12 (de 9 a 40) | Los 5 de la escala, mínimo 12 |
| Consistencia | Variantes de botón | 5 en `Theme.xaml` (base, `Primary`, `Cta`, `Ghost`, `DangerButton`), más las de tarjeta | 4 como máximo |
| Claridad | Plurales con «(s)» en lo que muestra la pantalla | 13 en `LibraryViewModel` | 0 |
| Claridad | Textos de interfaz cortados o saltados de línea sin querer | 2 (cabecera y resumen de la barra) | 0 |
| Claridad | Colores con más de un papel | Cian para acción y selección | Ninguno |
| Accesibilidad | Foco invisible, bordes de control por debajo de 3:1 | A1 y A2 | 0 |
| Usabilidad | Tareas completadas y tiempo mediano | Lo que dé `main` | Igual o mejor en cada tarea; nadie confunde selección y acción. **Objetivo de usabilidad:** al menos 4 de 5 personas identifican la acción principal en 5 s. Si no se alcanza, se analizan las causas y se plantean ajustes (§4.6), sin rechazar la propuesta automáticamente |
| Identidad | Prueba de 5 segundos | Lo que dé `main` | **Indicador orientativo, no criterio de aceptación:** cuántas personas la relacionan con L4D2 o con zombis sin que se les nombre el juego (referencia: 3 de 5) |

Las medidas que salen de las sesiones con 3 a 5 participantes se interpretan de forma cualitativa: no tienen representatividad estadística.

**Al final:** el visto bueno de Eito al aspecto. Si los obligatorios pasan pero alguna mejora no, se documenta y se decide con Eito; no se da por aceptada por defecto.

### 4.8 Propuesta de revisión para Eito (DU17 y DU18)
1. **DU17, revisión de DU6 → «El Refugio — Minimalismo temático»:**
   - pixel art en el logo, la navegación, Inicio (banner e ilustración), los estados vacíos y las animaciones del plan §9;
   - pintadas (Permanent Marker) solo en Inicio y en estados vacíos;
   - Silkscreen solo en títulos de página y en el logo; Rubik en el resto;
   - se mantienen las esquinas rectas y la paleta §3;
   - la sombra dura se sustituye por elevación tonal y una sombra corta solo en capas superpuestas;
   - velo detrás de los diálogos y sin degradados salvo en la marca;
   - acción primaria neutra (`#e8edf5` con texto oscuro), a validar en la prueba de concepto.
2. **DU18, revisión de DU10:** 36 px por defecto, 32 en listas y 44 en «Jugar» y en las acciones principales de cada pantalla. WCAG pide 24 px como mínimo (2.5.8); 44 px es la medida de las pantallas táctiles. El resto de DU10 (contraste, escalado entero del pixel art, piel primero y un PR por pantalla) se mantiene.
3. **DU19, prueba de concepto:** alcance de §4.6 y criterios de §4.7, en ramas sin fusionar hasta publicar la beta (DU5).
4. **Translucidez:** solo el velo; la barra translúcida queda descartada (§4.3).

### 4.9 Referencias de la segunda ronda
**Abiertas el 2026-12-06:**
- [Linear, «A calmer interface for a product in motion»](https://linear.app/blog/behind-the-latest-design-refresh) (12-03-2026): mantienen la densidad, bajan unos puntos el brillo de la barra lateral para que mande el contenido («no compitas por una atención que no te has ganado»), usan menos íconos y quitan los fondos de color de los de equipo. Lo que aporta: barra lateral más apagada y menos color decorativo.
- [Linear, «A Linear spin on Liquid Glass»](https://linear.app/blog/linear-liquid-glass) (21-10-2025): vidrio solo en la navegación de la app móvil; no copian la refracción porque «dificulta la lectura de interfaces profesionales densas»; con «Aumentar contraste» pasan a contornos sólidos. Lo que aporta: incluso quien adopta el vidrio lo deja fuera del contenido denso.
- [Discord, actualización del escritorio](https://discord.com/blog/player-release-q12025) (25-03-2025): cuatro temas y tres densidades (Amplia, Normal, Compacta) para «reducir la sensación de ruido visual»; colores e ilustraciones renovados. Las quejas de la comunidad ([ejemplo](https://support.discord.com/hc/da/community/posts/30925961190679-March-25-2025-Update-Visibility-and-Design-Issues)) fueron por más relleno y letra más pequeña. Lo que aporta: la marca vive en las ilustraciones, y minimalismo no puede significar menos densidad ni letra más pequeña.
- [Playnite](https://github.com/JosefNemec/Playnite): gestor de bibliotecas de juegos de código abierto, en C# con WPF (etiquetas del repositorio) y con temas como extensiones. Lo que aporta: una biblioteca densa y con imágenes, con temas, es viable en WPF.

**No revisada hoy:** el rediseño de escritorio de Spotify (Medium devolvió 403).
