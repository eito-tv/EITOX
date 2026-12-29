# Cómo contribuir a EITOX

Gracias por querer ayudar. EITOX modifica archivos de Left 4 Dead 2, así que lo primero es no romperle el juego a nadie.

## Reportar un fallo
Abre un [issue nuevo](https://github.com/eito-tv/EITOX/issues/new/choose) y elige «Reportar un fallo». Lo que más ayuda es la versión de EITOX y los pasos para repetirlo.

Los issues son públicos. Antes de pegar un registro o una captura, quita tu nombre de usuario de Windows, tu cuenta de Steam y cualquier otro dato personal.

Si el fallo es de seguridad, no abras un issue: sigue [SECURITY.md](SECURITY.md).

## Proponer un cambio
1. **Antes de escribir código, abre un issue** y espera respuesta. La [licencia](LICENSE.txt) actual no es de código abierto y todavía se está decidiendo cómo aceptar código de fuera.
2. Con el visto bueno, haz un fork y una rama propia desde `main`.
3. Un commit por cambio, con un mensaje corto en español que diga qué cambia.
4. Abre el PR hacia `main` y explica qué cambia, cómo lo probaste y qué quedó sin probar.

Los cambios en textos y documentos también pasan por un PR.

## Compilar y probar
Hace falta Windows y el SDK de .NET 10 (la versión exacta está en `global.json`).

```powershell
git config core.hooksPath .githooks
dotnet test
```

El instalador y sus requisitos están en el [README](README.md#compilar).

**No pruebes sobre tu juego real.** Usa una carpeta de datos y una copia del juego aparte: [scripts/pruebas/LEEME.md](scripts/pruebas/LEEME.md) explica cómo prepararlas.

## Reglas que no se saltan
- Antes de cambiar un archivo del juego se guarda una copia verificada, y todo cambio se puede deshacer.
- Nada se borra sin papelera o sin confirmación.
- Nada que dé ventaja sobre otros jugadores, salvo lo que permite el [ADR 0004](docs/adr/0004-vision-de-infectado-y-null-movement.md).
- No subas archivos de Valve, mods, miniaturas ni otros recursos de terceros sin permiso para distribuirlos.
- No subas claves, cuentas ni rutas personales.
- Puedes usar herramientas de IA, pero los commits y los PR no llevan coautoría de Claude o Anthropic: un check lo comprueba.

Las reglas completas del equipo están en [AGENTS.md](AGENTS.md) y [docs/equipo/FLUJO_TRABAJO.md](docs/equipo/FLUJO_TRABAJO.md).
