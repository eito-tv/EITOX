# Actualizaciones desde la aplicación

*2026-12-28. Construido en la rama `feat/actualizaciones`, sobre la 0.6.0.*

## Para qué
Que publicar una release en GitHub baste para que los usuarios reciban la versión nueva dentro de EITOX, sin repartir el
instalador por Discord.

**No es objetivo:** instalar sin preguntar, distribuir compilaciones de desarrollo, descargar solo diferencias ni publicar
de forma automática.

## Opciones estudiadas
| Opción | Resultado |
|---|---|
| **NetSparkle 3.1.0** (MIT) | **Elegida.** Usa el instalador actual, exige firma Ed25519, admite interfaz propia y .NET 10. Dos DLL, unos 400 KB |
| Velopack | Descartada. Sustituye el instalador y obliga a migrar. Con el identificador `EITOX` instalaría en `%LOCALAPPDATA%\EITOX`, la carpeta de datos, y podría borrarla |
| Updatum | Descartada. Archivada; su sucesora, StageKit.Updatum, va por la 0.3 |
| AutoUpdater.NET | Descartada. Arrastra WinForms, WebView2 y FluentFTP |
| Código propio | Descartado. Habría que rehacer firma, descarga y relevo con el instalador |

**Probado el 2026-12-28** con dos versiones de ensayo instaladas de verdad (otra identidad, clave de prueba y servidor
local): aviso, descarga, instalación encima y EITOX abierto otra vez en la versión nueva; «Más tarde»; y un instalador con un
byte cambiado, que se rechaza. La cancelación a media descarga fallaba en ese ensayo: corregida y cubierta con una prueba
automática. Desinstalar en silencio conserva los datos.
**Sin probar:** la descarga desde GitHub (aún no hay ninguna release) y la instalación «para todos los usuarios».

## Qué ve el usuario
1. Al abrir EITOX, después de leer los mods, se consulta la versión publicada. Sin internet o con un error, solo queda en el
   registro.
2. Si hay una nueva: «Tienes la 0.6.0-beta.3. Ya está la 0.6.0-beta.4», con «Actualizar ahora», «Ver novedades» (abre la
   release en GitHub) y «Más tarde».
   «Más tarde» vuelve a preguntar la próxima vez que se abra.
3. Al aceptar: descarga con progreso, comprobación de la firma, EITOX se cierra, se instala y se vuelve a abrir.
4. No empieza con una operación en curso. Si la instalación falla, se abre la versión que había.

Solo se ofrece en la edición Beta instalada con el instalador (existe `unins000.exe` junto a `EITOX.exe`). La edición
Developer y las compilaciones sueltas no preguntan nada.

## Cómo se construye
- `ModLoader.Services/AppUpdater.cs`, nuevo: `SparkleUpdater` sin interfaz, en modo `Strict`, con la clave pública incluida.
- `ModLoader.App/Infrastructure/UpdateOffer.cs`, nuevo: los avisos, con los diálogos de EITOX.
- `App.xaml.cs`: una llamada después de `ShowBetaWelcome()`.
- `ModLoader.Services.csproj`: el paquete. `licenses/` y `THIRD-PARTY-NOTICES.md`: sus licencias.
- `publicar.ps1`, nuevo; el paso a paso, en `docs/beta/DISTRIBUCION.md`.
- `installer/EITOX.iss`: al desinstalar en silencio con los mensajes suprimidos, la respuesta a «¿borrar también tus datos?»
  era «Sí». Ahora es «No». Actualizar no desinstala, así que no depende de este arreglo.
- La ventana del instalador (DU34) reconoce la actualización silenciosa: enseña el avance y no pregunta nada.
- Pruebas: cuándo se ofrece la actualización, y el recorrido real entre dos versiones de prueba.

Dirección consultada: `https://github.com/eito-tv/EITOX/releases/latest/download/appcast.xml`. GitHub no cuenta como
«latest» los borradores ni las «pre-release»: las betas se publican como release normal.

## Cómo se publica
1. Subir la versión y fusionar en `main`, como hasta ahora.
2. `publicar.ps1`: exige `main` limpia y al día, ejecuta `build.ps1` (edición Beta), firma y sube el instalador,
   `appcast.xml` y su firma a una release **en borrador**.
3. Revisar el borrador, probar el instalador y pulsar «Publish release». Hasta ese momento nadie recibe nada.

**La clave privada** no va a git ni a GitHub: vive en el equipo de quien publica, con una copia en un gestor de contraseñas.
Si se pierde, las versiones instaladas no aceptarán más actualizaciones y habrá que repartir un instalador a mano. Con ella
fuera de GitHub, una cuenta robada no basta para distribuir un programa falso.

## Condiciones y límites
- El repositorio tiene que ser público (lo es desde el 2026-12-28). Si vuelve a ser privado, EITOX deja de encontrar versiones nuevas.
- La 0.6.0-beta.3 no sabe actualizarse: la 0.6.0, la primera con este sistema, se reparte a mano.
- Cada actualización descarga el instalador completo (unos 80 MB).
- La firma Ed25519 no es la firma de Windows: SmartScreen puede seguir avisando al instalar a mano.
- «Buscar actualizaciones» en Ajustes espera a que se fusione el PR 94, que cambia esa pantalla.
