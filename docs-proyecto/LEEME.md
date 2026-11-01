# LEEME — qué es EITOX y cómo está armado

EITOX (antes «ModLoader») es un gestor de mods para Left 4 Dead 2: biblioteca de addons locales y del Workshop, instalación segura, paquetes de mods para Versus, herramientas (autoexec, mira, sprays) y diagnóstico. La lista de funciones y cómo compilar están en el [README](../README.md); no se repiten aquí.

## Estructura
```
src/ModLoader.App          Interfaz WPF (MVVM)
src/ModLoader.Cli          modloader-cli (detect, library, diagnose, inspect, download)
src/ModLoader.Services     Fachada única para App y CLI
src/ModLoader.Install      Único motor que escribe en el juego (con Config y Sprays)
src/ModLoader.Library      Escaneo, conflictos, clasificación Versus
src/ModLoader.Modpacks     Paquetes de mods (.mlpack)
src/ModLoader.Vpk          Lectura, validación y fusión de VPK
src/ModLoader.Backup       Transacciones con diario y respaldos
src/ModLoader.Core         Rutas, escritura atómica, KeyValues, addonlist
src/…                      Config, Sprays, Diagnostics, Steam, Logging
tests/ModLoader.Tests      xUnit
installer/ModLoader.iss    Inno Setup
build.ps1                  Pruebas + publicación + instalador → build/
```
Las capas y su porqué: [docs/adr/0002-interfaz-empaquetado-y-capas.md](../docs/adr/0002-interfaz-empaquetado-y-capas.md).

## Qué no va en git
`build/`, `logs/*` (salvo `.gitkeep`), `.vs/`, `TestResults/`, `*.user`. Tampoco VPK de terceros, respaldos del juego ni registros con rutas personales.
