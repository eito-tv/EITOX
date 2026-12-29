# Capturas de la portada

Son las que salen en el [README](../../README.md). Las de versiones viejas están en `anteriores/` y se ven en
[Versiones anteriores](../versiones-anteriores.md).

**Cómo renovarlas sin tocar el juego:** con el sandbox (`L4D2_DIR` y `EITOX_DATA` apuntando a copias, ver `scripts/pruebas/`):

1. `EITOX.exe --screenshots <carpeta>` a 1280x800 (`EITOX_SCREENSHOT_SIZE`; con menos alto no sale el adorno del menú). Con `EITOX_SCREENSHOT_TOOLS=1` salen también las de «Personalizar».
2. Una captura de Inicio por fondo (`HomeScene` en los ajustes), con el nombre del fondo.
3. `python scripts/arte/portada.py`, que las aligera y hace las animaciones de `docs/portada/`.

**Antes de subirlas**, mirarlas una por una: sin rutas con el nombre de usuario («Reparar › Historial» y «Ajustes › Carpetas»
las enseñan), sin cuentas ni IDs de Steam y sin sprays personales.
