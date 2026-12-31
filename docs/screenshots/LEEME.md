# Capturas de la portada

Son las que salen en el [README](../../README.md). Las de versiones viejas están en `anteriores/` y se ven en
[Versiones anteriores](../versiones-anteriores.md).

**Cómo renovarlas sin tocar el juego:** con el sandbox (`L4D2_DIR` y `EITOX_DATA` apuntando a copias, ver `scripts/pruebas/`):

1. `EITOX.exe --screenshots <carpeta>` a 1280x850 (`EITOX_SCREENSHOT_SIZE`; con menos alto el menú no cabe entero), en la edición pública (`-p:EitoxEdition=Beta`) y con `EITOX_SCREENSHOT_SPRAY` apuntando a una imagen propia de 500 píxeles o más. Con `EITOX_SCREENSHOT_TOOLS=1` salen también las de «Autoexec».
2. Una captura de Inicio por fondo (`HomeScene` en los ajustes), con el nombre del fondo.
3. `python scripts/arte/portada.py`, que las aligera y hace las animaciones de `docs/portada/`.

Los botones, los separadores, el dibujo del aviso azul, el instalador animado y el pie no necesitan capturas: salen de los
dibujos de la aplicación con `python scripts/arte/adornos.py [foto del instalador]`. La foto es la ventana de instalar sin su
barra de título (900x540); hay que renovarla cuando cambie la versión que se lee en ella.

**Antes de subirlas**, mirarlas una por una: sin rutas con el nombre de usuario («Reparar › Historial» y «Ajustes › Carpetas»
las enseñan), sin cuentas ni IDs de Steam y sin sprays personales.
