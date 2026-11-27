# Fondos del menú de L4D2: imagen o video propio

## Objetivo
Nueva sección «Fondos» en el menú lateral de EITOX, justo debajo de «Sprays». Cualquier jugador arrastra una imagen (y en el PR 2, un video) y EITOX la pone como fondo del menú de L4D2: menú principal y pantallas de selección de partida (Campaña, Versus…). El archivo sale optimizado para que el juego no crashee, y hay un botón para volver al fondo original.

## Contexto
Investigado en el chat el 2026-11-26:
- El fondo del menú es un video Bink: `left4dead2\media\l4d2_background01.bik` a `l4d2_background05.bik`. El juego elige uno al azar al arrancar; para que siempre salga el propio, se copia el mismo archivo con los 5 nombres.
- Va como archivo suelto en `media`. Los mods de fondos del Workshop piden extraer el .bik a mano; un VPK en `addons` no lo reemplaza (deducido de la comunidad, no probado por nosotros).
- «Verificar integridad de los archivos» en Steam devuelve los originales (probablemente también una actualización del juego).
- El juego también busca una imagen estática `materials/console/backgroundNN.vtf`. Fuera del alcance de este encargo.
- ffmpeg no codifica Bink, solo lo decodifica. El codificador es RAD Video Tools (gratis, Windows): `radvideo64.exe binkc` por línea de comandos; sin parámetros muestra todas sus opciones (con nombre: `/DataRate`, `/Scale`, `/Crop`…).
- Descarga oficial: https://www.radgametools.com/bnkdown.htm. Es un 7z cifrado con la contraseña «RAD» y su SHA1 está publicado en esa página. La licencia no da permiso claro para redistribuir el compresor: se descarga, no va dentro del instalador.
- Reportes de la comunidad: los .bik de cientos de MB pueden crashear el juego (un autor sugiere no pasar de unos 350 MB). Otro truco citado es bajar la altura 10 px (1920x1070), aunque su propio autor dice que no siempre funciona.
- Precedente en EITOX: el modelo de «Eliminar fondo» se descarga una vez, con permiso del usuario, y se comprueba su SHA-256 (ver `THIRD-PARTY-NOTICES.md`). Reutiliza ese patrón.
- Piezas existentes: `ModLoader.Backup` (`BackupStore`, `TransactionJournal`) para respaldos, `AtomicFile` para escribir, `GameProcessMonitor` para saber si el juego está abierto, y `GameLocator` / `GameInstallation` para la ruta del juego.
- Eito hace a mano, en paralelo, una prueba: convierte una imagen con RAD, la copia con los 5 nombres y revisa el menú principal y la selección de partida. Su resultado fija los valores por defecto.

## Decisiones
Decidió Eito, 2026-11-26:
1. Entra ya, en la v0.6.0. Según Eito, Juan aprueba de antemano los PR de esta función: se fusionan con los checks en verde, sin esperar revisión.
2. Sección propia «Fondos» en el menú lateral, justo debajo de «Sprays». Anótalo también en el plan del Refugio 0.7 (DU8 lista 6 secciones; Fondos va junto a Sprays).
3. Imágenes y videos. PR 1: imágenes, con todo el flujo (convertir, aplicar, detectar y restaurar). PR 2: videos.
4. RAD Video Tools lo instala EITOX: se descarga la primera vez, con permiso del usuario, se verifica por hash y se guarda en la carpeta de datos de EITOX. Si el video necesita ffmpeg, mismo patrón (build LGPL) y solo en el PR 2.
5. Optimización para no crashear:
   - Imagen: recorte al centro a 16:9 con vista previa, 1920x1080 (sin agrandar de más), bucle corto de pocos segundos, sin audio y con velocidad de datos baja. Meta: menos de 10 MB.
   - Video: máximo 1920x1080 (si es mayor se reduce), máximo 60 s (se recorta, con aviso) y sin audio por defecto, para no encimarse con la música del menú. Tope de 100 MB: si se pasa, baja la calidad y avisa.
   - Los valores exactos de `binkc` los eliges tú probando. Documenta en el PR los que quedan.
6. Aplicar: si el juego está abierto, pide cerrarlo. Respalda una sola vez los 5 originales, y solo si son los de Steam (no un fondo anterior de EITOX). Copia el .bik con los 5 nombres de forma atómica y anota el hash de lo aplicado.
7. Detectar: al abrir la sección y al iniciar EITOX, si los archivos de `media` ya no coinciden con lo aplicado (Steam los restauró), ofrece volver a aplicar el fondo.
8. Restaurar: botón «Volver al fondo original» que devuelve los respaldos. Si no hay respaldo, explica cómo usar «Verificar integridad de los archivos».
9. Interfaz para jugadores casuales (DU9): zona para arrastrar o elegir el archivo, vista previa 16:9 con el recorte, un botón «Aplicar fondo», barra de progreso, y lo técnico en «Ver detalles». Sin tarjeta en Inicio en este encargo (Inicio lo toca `2026-11-26-arreglos-rapidos-inicio.md`).

## Cómo trabajar
- Una rama por PR. No te detengas a preguntar salvo bloqueo real o algo que no se pueda deshacer: las decisiones intermedias las tomas tú y las anotas en el PR.
- Al terminar cada PR, deja EITOX actualizado en el Escritorio (regla de `CLAUDE.local.md`), aunque el PR no esté fusionado, para que Eito lo pruebe de inmediato.
- Si Eito ya tiene el resultado de su prueba manual, úsalo para los valores por defecto. Si no, sigue con 1920x1080 y deja la resolución fácil de cambiar.

## Área que toca
- Servicio nuevo (por ejemplo `src/ModLoader.Backgrounds`): descarga de herramientas, conversión, aplicar, detectar y restaurar, con sus pruebas.
- `src/ModLoader.App`: página y ViewModel nuevos, y la entrada del menú en `MainWindow.xaml` y `Shell.cs`, debajo de Sprays.
- `THIRD-PARTY-NOTICES.md` (RAD Video Tools y ffmpeg como descargas aparte), `CHANGELOG.md`, `ESTADO.md` y `docs/cambios/`.
- En el juego solo escribe `left4dead2\media\l4d2_background01.bik` a `l4d2_background05.bik`.

## Riesgo
Alto: escribe archivos del juego. Se reduce con respaldo de los originales, escritura atómica y tocando solo esos 5 archivos.

## Terminado cuando
- PR 1: con una imagen PNG o JPG, EITOX genera el .bik, lo aplica, y el menú principal y la selección de partida muestran la imagen (Eito lo confirma en el juego). «Volver al fondo original» deja los 5 archivos idénticos a los de Steam (mismo hash). Hay pruebas del recorte 16:9, del respaldo único, del bloqueo con el juego abierto y de la detección tras restaurar con Steam.
- PR 2: lo mismo con un MP4. Un video de más de 60 s o de más de 100 MB se recorta o se comprime, con aviso.
- El peso de los .bik de prueba (imagen y video) queda anotado en el PR.
- `dotnet test` en verde, EITOX actualizado en el Escritorio, `ESTADO.md` y `CHANGELOG.md` al día, y este archivo movido a `hechos/` con el resultado.

Resultado: #57 (PR 1, imagenes) y PR 2 (videos) pendiente de abrir. RAD se instala desde RADTools.exe firmado por Epic Games (no hay 7z ni SHA1) y se usa /Bink1Old.
