EITOX 0.6.0-beta.3 — Guía rápida para probar la beta
=====================================================

EITOX es una suite de herramientas para Left 4 Dead 2: mods para Versus, sprays y configuración del juego.
Esta versión está en pruebas y puede contener errores. Gracias por probarla.

Antes de empezar
----------------
- Windows 10 (1809 o posterior) u 11, de 64 bits. No hace falta instalar .NET ni nada más.
- Left 4 Dead 2 instalado (Steam lo encuentra solo). Si no aparece, en «Ajustes» → «Juego» → «Elegir carpeta…» elige
  la que contiene «left4dead2».
- Windows puede mostrar «Windows protegió su PC» (SmartScreen) porque el instalador todavía no está firmado
  digitalmente. Si lo descargaste del enlace oficial de la beta, pulsa «Más información» → «Ejecutar de todas formas».
- Cierra Left 4 Dead 2 antes de instalar mods o restaurar archivos.

Qué probar
----------
1. Sprays: crea un spray con una imagen (arrastrar, pegar o hacer clic), prueba «Quitar fondo», texto y marco;
   pulsa «Guardar y usar» y ya es tu spray al abrir el juego. La primera vez que uses «Quitar fondo», EITOX te pedirá
   descargar un modelo de IA de 176 MB (una sola vez; tus imágenes nunca salen de tu PC).
2. Mis mods: marca los que quieras y pulsa «Poner en el juego». Los que sirven en Versus lo dicen.
3. Personalizar: cambia la mira, los contornos o las teclas y pulsa «Guardar y usar».
4. Reparar: pulsa «Revisar ahora» para saber si tu juego tiene algún problema.
5. Música y sonidos: salen de tu propio juego. Se apagan abajo a la izquierda y el volumen está en «Ajustes» → «Sonido».

Si algo sale mal
----------------
- «Reparar» → «Copias y papelera» → «Empezar de cero…» deja el juego como estaba antes de EITOX. Tus mods no se borran.
- EITOX guarda una copia de cada archivo del juego antes de cambiarlo.

Enviar feedback
---------------
Abre «Opinar» (el botón de la radio, abajo a la izquierda), elige qué quieres contar, escríbelo y pulsa «Copiar». Pégalo
en el canal de la beta en Discord o envíaselo a Eito. Si algo falló, manda también lo que hay en «Abrir historial».

Dónde guarda EITOX sus datos
----------------------------
%LOCALAPPDATA%\EITOX (ajustes, copias de seguridad, registros y el modelo de IA si lo descargas).
Si usaste una versión anterior llamada «ModLoader», sus datos se trasladan aquí automáticamente la primera vez.

Al desinstalar
--------------
El desinstalador pregunta si quieres borrar también tus datos de EITOX. Si los borras, se pierden las copias de
seguridad: si quieres dejar el juego como estaba, usa antes «Reparar» → «Copias y papelera» → «Empezar de cero…».

Para usuarios avanzados
-----------------------
Junto a EITOX se instala «eitox-cli.exe», una herramienta de consola para detectar el juego, diagnosticar y
activar/desactivar el paquete Versus (eitox-cli detect | diagnose | library | versus). No hace falta usarla.

EITOX es un proyecto independiente: no es un producto oficial de Valve ni de Turtle Rock Studios.
El código fuente es privado durante el desarrollo; se publicará cuando el proyecto esté terminado.
