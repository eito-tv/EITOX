# EITOX

EITOX (antes «ModLoader») es un gestor de mods para **Left 4 Dead 2** en Windows. Es una implementación independiente, escrita desde cero en C# / .NET 10 (WPF).

## Qué hace
- **Biblioteca:** detecta tus addons locales y del Workshop y lee los VPK (metadatos, contenido y validez). Incluye búsqueda sin acentos, categorías, favoritos, vistas previas, conflictos y duplicados.
- **Instalación segura:** valida cada VPK con CRC, avisa de conflictos, nunca sobrescribe y desinstala a una papelera recuperable.
- **Paquetes de mods** (antes «Perfiles»): combinaciones con nombre, portada, descripción, orden de prioridad, tamaño, fecha y estado. Se activan, desactivan y cambian con un clic usando el mismo motor Versus; el paquete creado en «Mis mods» se guarda en Paquetes con «Guardarlo» y nunca sobrescribe otro. Exportación `.mlpack` (con portada), dependencias y accesos directos de escritorio.
- **Mods locales inteligentes:** detecta por sus archivos los mods que solo cambian pantallas de carga, fondos, música o sonidos del menú y ofrece «Ponerlo suelto» (copia verificada en `addons`, con respaldo); mientras están así no entran en paquetes.
- **Workshop oficial:** metadatos de la Web API de Steam y descarga directa por HTTPS con verificación de tamaño, estructura y CRC.
- **Juego:** detección por Steam, copias de seguridad automáticas, «estado original» que nunca se borra, restauración y recuperación de operaciones interrumpidas.
- **Personalizar** (antes «Herramientas»): gestor de `autoexec.cfg` por bloques, mira, cámara en tercera persona y ajustes visuales.
- **Sprays:** creador con lienzo de 256×256 (mover y escalar), quitar fondo, recorte de márgenes, GIF animados y conversión propia a VTF (DXT1/DXT5, tamaño automático hasta 510 KB). Instala en el formato del menú del juego y gestiona la carpeta `left4dead2\sprays` («Mis Sprays»).
- **Menú del juego** (antes «Fondos»): hasta 5 fondos propios (imagen o video), la imagen que sale al abrir el juego, los íconos de los modos, la canción del menú y sus sonidos. Enseña los originales y todo se puede devolver a como lo trae el juego.
- **Al jugar:** EITOX se cierra solo (se puede dejar abierto o minimizado en «Ajustes») y puede saltar la intro del juego.
- **Reparar** (antes «Diagnóstico», «Juego» y «Actividad»): rutas de carga rotas, huérfanos, VPK dañados, permisos, espacio en disco y cierres del juego, cada uno con su reparación reversible; copias para volver atrás, papelera e historial.
- **Sonido y música:** EITOX usa los sonidos y la música (la del refugio y las del menú) de tu propio Left 4 Dead 2; no incluye ningún archivo de Valve. Se apagan en «Ajustes» y se callan solos mientras juegas.

## Principios de seguridad
1. Antes de modificar un archivo del juego se crea una copia verificada por SHA-256.
2. Cada operación es una transacción con diario. Si algo falla o se corta, se revierte.
3. EITOX solo modifica lo que creó (registro de propiedad). Las líneas ajenas de `gameinfo.txt` no se tocan sin confirmación.
4. Nada se borra definitivamente sin confirmación.
5. No incluye funciones que den ventaja sobre otros jugadores. Excepción decidida por el equipo: Visión de infectado y el null movement se permiten, con un aviso de que algunos servidores o ligas pueden no permitirlos ([ADR 0004](docs/adr/0004-vision-de-infectado-y-null-movement.md)).

## Estructura
```
src/        Código fuente (un proyecto por componente; ver docs/adr/0002)
tests/      Pruebas unitarias y de integración (xUnit)
assets/     Recursos propios de EITOX (icono generado desde el logotipo vectorial)
docs/       Decisiones (ADR), hallazgos verificados y matriz de paridad
installer/  Script de Inno Setup
logs/       Registros y capturas de verificación
build/      Compilaciones, publicación e instalador
```

## Después de clonar
Activa el hook que rechaza commits con coautoría de Claude o Anthropic (regla en `AGENTS.md`, «Commits y autoría»):
```
git config core.hooksPath .githooks
```

## Compilar
Requisitos: SDK de .NET 10 (la versión exacta está en `global.json`) e Inno Setup 6.
```
powershell -ExecutionPolicy Bypass -File build.ps1
```
Ejecuta las pruebas (`-SkipTests` las omite) y genera:
- `build/publish/EITOX/EITOX.exe` (app autónoma, sin dependencias);
- `build/publish/EITOX/eitox-cli.exe` (CLI);
- `build/installer/EITOX-Setup-<versión>.exe` (instalador por usuario).

No deja copias fuera de `build/`. Si quieres una en `Escritorio\EITOX_Builds\EITOX-<versión>`, compila con `dotnet build -c Release -p:EitoxCopyBuild=true`.

La versión se cambia en un solo sitio: `<Version>` en `Directory.Build.props`. El instalador y el User-Agent la toman de ahí.

## CLI
```
eitox-cli     detect                 Detecta Steam y L4D2 (solo lectura)
eitox-cli     library                Lista la biblioteca (solo lectura)
eitox-cli     diagnose               Diagnóstico (solo lectura)
eitox-cli     inspect <vpk> --crc    Metadatos y validación de un VPK
eitox-cli     download <id|enlace>   Descarga y verifica un elemento del Workshop (no lo instala)
eitox-cli     versus                 Compatibilidad Versus y estado de la ruta de carga (solo lectura)
eitox-cli     versus --activate-enabled     Carga en Versus los mods activados
eitox-cli     versus --activate-compatible  Carga en Versus todos los mods compatibles
eitox-cli     versus --deactivate           Quita la ruta de carga Versus
```
La variable `EITOX_DATA` (o la antigua `MODLOADER_DATA`) redirige los datos de EITOX a otra carpeta (útil para pruebas).

## Documentación
- `AGENTS.md` y `docs/equipo/FLUJO_TRABAJO.md`: cómo trabajamos en equipo (con agentes de IA). Estado en `ESTADO.md`, decisiones en `DUDAS.md`, bitácora en `docs/cambios.md`.
- `docs/adr/0001-stack-y-decisiones-base.md`: tecnología, modo de carga, Workshop y exclusiones.
- `docs/adr/0002-interfaz-empaquetado-y-capas.md`: capas, interfaz y empaquetado.
- `docs/hallazgos.md`: formatos y comportamientos verificados, y desconocidos abiertos.
- `docs/paridad.md`: qué cubre EITOX respecto al programa analizado.
