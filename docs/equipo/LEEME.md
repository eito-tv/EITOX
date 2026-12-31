# LEEME — qué es EITOX y cómo está armado

EITOX (antes «ModLoader») es un gestor de mods para Left 4 Dead 2: biblioteca de addons locales y del Workshop, instalación segura, paquetes de mods para Versus, herramientas (autoexec, mira, sprays) y diagnóstico. La lista de funciones y cómo compilar están en el [README](../../README.md); no se repiten aquí.

## Estructura
```
src/ModLoader.App          Interfaz WPF (MVVM)
src/ModLoader.Cli          eitox-cli (detect, library, diagnose, inspect, download, versus)
src/ModLoader.Services     Fachada única para App y CLI
src/ModLoader.Install      Único motor que escribe en el juego (con Config y Sprays)
src/ModLoader.Library      Escaneo, conflictos, clasificación Versus
src/ModLoader.Modpacks     Paquetes de mods (.mlpack)
src/ModLoader.Backgrounds  Menú del juego: fondos, imagen al abrir, íconos, canción y sonidos
src/ModLoader.Vpk          Lectura, validación y fusión de VPK
src/ModLoader.Backup       Transacciones con diario y respaldos
src/ModLoader.Core         Rutas, escritura atómica, KeyValues, addonlist
src/…                      Config, Sprays, Diagnostics, Steam, Logging
tests/ModLoader.Tests      xUnit
installer/                 Inno Setup con ventana propia (EITOX.iss, ventana.iss, escena.iss)
build.ps1                  Pruebas + publicación + instalador → build/
```
Las capas y su porqué: [docs/adr/0002-interfaz-empaquetado-y-capas.md](../adr/0002-interfaz-empaquetado-y-capas.md).

## Mapa de la interfaz
WPF (.NET 10) con MVVM de CommunityToolkit.Mvvm (`[ObservableProperty]`, `[RelayCommand]`). `App.xaml` une los diccionarios de recursos; cada página es un ViewModel con su `DataTemplate` por tipo, y `MainWindow.xaml` es la barra lateral más un `ContentControl` enlazado a `Current`. Los diálogos pasan siempre por `IDialogService`.

Rutas dentro de `src/ModLoader.App/` salvo que se diga otra cosa:

| Pieza | Archivo |
|---|---|
| Ventana principal | `MainWindow.xaml` (+ `.xaml.cs`) |
| Navegación, estado compartido y base de las páginas | `ViewModels/Shell.cs` (`AppState`, `PageViewModel`, `MainViewModel`) |
| Puerta de entrada | `Views/DoorScreen.cs` |
| Pixel art con movimiento: escenas, objetos y efectos | `Infrastructure/PixelArt.cs`, `PixelScene.cs`, `PixelEffects.cs`, `SectionHeader.cs`; dibujos en `Assets/Pixel/`, generados con `scripts/arte/refugio.py` |
| Íconos | `Assets/Fonts/EitoxIcons.ttf`, generada con `scripts/arte/iconos_pixel.py` |
| Sonidos y música | `Infrastructure/Sfx.cs`, `MusicPlayer.cs`; de qué archivo del juego sale cada uno, en `src/ModLoader.Services/Sounds/` (con pruebas) |
| Colores, estilos, botones, filas y chips | `Themes/Theme.xaml`; unión de diccionarios en `App.xaml` |
| Logo y banner | `Themes/Logo.xaml`, `Assets/` (`banner-eitox.png`: pixel art propio, ver `docs/planes/banner-propuestas/LEEME.md`) |
| Inicio («Tu equipo») | `Views/HomePage.xaml`, `ViewModels/HomeViewModel.cs`; lo que lleva puesto el jugador, en `src/ModLoader.Services/Home/Loadout.cs` (con pruebas) |
| Mis mods (biblioteca) | `Views/LibraryPage.xaml`, `ViewModels/LibraryViewModel.cs` |
| Paquetes | plantilla en `Views/Pages.xaml`; `ViewModels/PackagesViewModel.cs`, `PackageEditorViewModel.cs`, `Views/PackageEditorWindow.xaml` |
| Choques entre mods | `Views/ConflictsWindow.xaml`, `ViewModels/ConflictResolutionViewModel.cs` |
| Resumen antes de crear el paquete | `Views/PackageSummaryWindow.xaml` |
| Sprays | `Views/SprayCreatorPage.xaml`, `ViewModels/SprayCreatorViewModel.cs` |
| Menú del juego (fondo, al abrir, íconos, música y sonidos) | `Views/BackgroundsPage.xaml`, `ViewModels/BackgroundsViewModel.cs` y `BackgroundsViewModel.Look.cs`, `MenuPartViewModel.cs`, `BackgroundSlotViewModel.cs`, `MenuIconItemViewModel.cs` |
| Página de Eito | `Views/EitoPage.xaml`, `EitoViewModel` en `ViewModels/HomeViewModel.cs`; los enlaces, en `Infrastructure/Branding.cs` |
| Fondos de Inicio | orden en `Infrastructure/Scenes/LivingScene.cs` (`LivingScenes`); cuál sigue, en `src/ModLoader.Services/Home/SceneOrder.cs` (con pruebas); los dibujos salen de `scripts/arte/escenarios.py` y las siluetas de infectados, de `scripts/arte/comunes.py` |
| Califica nuestra app | `Views/RatePage.xaml`, `ViewModels/RateViewModel.cs`; la cuenta de estrellas, en `src/ModLoader.Services/ProjectStars.cs` (con pruebas) |
| Personalizar | `Views/ToolsPage.xaml`, `ViewModels/ToolsViewModel.cs`, `ToolModules.cs` |
| Reparar | `Views/Pages.xaml`; `ViewModels/RepairViewModel.cs` (las pestañas), `GameViewModel.cs` (Arreglar y Volver atrás), `Shell.cs` (Historial) |
| Ajustes, Opinar | `Views/Pages.xaml`; `ViewModels/SettingsViewModel.cs`, `FeedbackViewModel.cs` |
| Avisos propios y diálogos | `Views/EitoxDialog.xaml`, `Infrastructure/UiServices.cs` (`IDialogService`) |
| Arrastrar para ordenar, menús desplegables | `Infrastructure/ListReorder.cs`, `Infrastructure/DropDown.cs` |
| Textos de estado y explicaciones (con pruebas) | `src/ModLoader.Services/ModPresentation.cs`, `PackageGuide.cs` |

Regla: la interfaz nunca escribe archivos del juego. Si hace falta una operación nueva, se añade al motor con pruebas y la interfaz la llama por `ModLoader.Services`.

## Textos en dos idiomas
El español se escribe en el código y es la clave; su inglés va en `src/ModLoader.Core/Idioma/ingles.json` (DU47).

- En C#, `Lang.T("Guardar")`; con datos, `Lang.F($"✓ «{nombre}» guardada.")`, que en la lista es `✓ «{0}» guardada.`
- En XAML, `{inf:T 'Guardar'}`.
- Lo que el motor guarda, registra o lanza se queda en español y se enseña con `Lang.Show(texto)`.
- No compares textos visibles: usa el identificador o el nombre sin traducir.

Si falta un inglés, `dotnet test` dice cuál. Las palabras ya elegidas (paquete = pack, mira = crosshair…) están en la misma lista: búscalas antes de inventar otra.

## Qué no va en git
`build/`, `logs/*` (salvo `.gitkeep`), `.vs/`, `TestResults/`, `*.user`, `reference/` y `CLAUDE.local.md`. Tampoco VPK de terceros, respaldos del juego ni registros con rutas personales.
