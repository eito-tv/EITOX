# EITOX — Historial de versiones

Una entrada por versión, la más nueva arriba. La bitácora de cada sesión de trabajo está en `docs/cambios.md`. Solo se incluyen versiones que existen en git o como ejecutables verificados.

## v0.5.0 (2026-11-01)
Commits `a70a22a`, `3bd4e51`, `e9e63a8`.

- **Paquetes de mods** (sustituye a «Perfiles»):
  - cada paquete guarda portada, descripción, mods, tamaño, fecha y estado;
  - se pueden crear, activar, desactivar, cambiar, editar el contenido (arrastrando para ordenar), renombrar, exportar con portada, crear accesos directos (`--activate-package`) y eliminar;
  - cada paquete creado en el ModLoader se guarda solo, y nunca se sobrescribe otro.
- **Mods locales inteligentes:** pantallas de carga, fondos, música y sonidos del menú, detectados por las rutas que pide el propio juego (H21). Se instalan con respaldo, sin duplicados y sin desuscribir del Workshop, y mientras están así quedan fuera de los paquetes.
- **Avisos propios de EITOX** en lugar de los diálogos de Windows.
- **Conflictos:** solo aparecen los mods implicados, la prioridad se cambia arrastrando y se indica cuál gana («Mayor / Menor prioridad»).
- **Interfaz adaptada a la referencia visual:**
  - cabecera con banner y botón «Guía», y tarjetas de estadísticas que filtran;
  - acentos en violeta neón;
  - filas marcadas en violeta o ámbar;
  - «Qué modifica» como lista;
  - barra del paquete con píldoras;
  - vista en cuadrícula.
- 298 pruebas.

## v0.4.0 (2026-11-01)
Commit `8196609`.

- **Clasificación por funcionamiento técnico**, sin criterios de justicia:
  - la visión de infectado y los cambios en scripts de armas pasan a «con advertencias»;
  - VScript según lo que hace;
  - sonidos silenciados detectados.
- **Conflictos por contenido:** los archivos idénticos no cuentan y se avisa de mezclas de modelos.
- **Mods locales:** número de Workshop, imagen interna, duplicados, y «Sacar del paquete» reversible.
- **Resumen antes de crear el paquete** e interfaz simplificada.
- 279 pruebas.

## v0.3.0 (2026-11-01)
Commit `139f7f0`.

- Nueva identidad **EITOX** (marca Eito): logos, paleta azul marino, cian y violeta, y página de Inicio.
- ModLoader rediseñado; textos de presentación en `ModPresentation`.

## v0.2.0 (2026-11-01)
Commits `40376ce`, `4fced19`.

- **Activar mods en Versus** con la ruta de carga `mods` (`<L4D2>\mods\pak01_dir.vpk` + `Game mods`, H9 y H12).
- **VersusClassifier**: clasificación por contenido real.
- **VersusPlanner**: plan previo con exclusiones, duplicados, prioridad y grupos de conflicto.
- Ventana de conflictos y orden de carga.
- **Paquete verificado:** se construye aparte y se valida (CRC y número de archivos) antes de sustituir al anterior; límite de 4 GB; exportación `.mlpack`.
- `gameinfo.txt`: auditoría y limpieza de restos propios, y registro interno del paquete.
- Diagnóstico de modelos rechazados en servidores seguros (H14) y de la visión de infectado renombrada.
- 236 pruebas.

## v0.1.0 (2026-10-31)
Commit `388ba89`.

Primera versión funcional, un gestor de mods independiente para Left 4 Dead 2:
- detección del juego vía Steam;
- biblioteca de mods locales y del Workshop;
- `addonlist.txt` conservando el formato byte a byte;
- lectura de VPK con CRC;
- Web API de Steam y descarga oficial;
- motor de instalación con diario transaccional, respaldos y papelera;
- perfiles, sprays y CFG;
- CLI, interfaz WPF en español e instalador.
