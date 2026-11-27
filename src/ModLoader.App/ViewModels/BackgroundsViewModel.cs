using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Backgrounds;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services;

namespace ModLoader.App.ViewModels;

/// <summary>
/// «Menú principal»: the game's menu, with two tabs. «Fondo»: a picture or a video of the player's choice as the background of
/// L4D2's menus (main menu and match selection), adjusted in an editor (frame, light, colour, darkening and blur) whose preview
/// shows a generic outline of the menu on top. It becomes a Bink 1 video with RAD Video Tools and is written over the game's
/// five background videos; «Volver al fondo original» puts the game's own back. «Íconos»: the mode icons (its own task).
/// </summary>
public sealed partial class BackgroundsViewModel(AppState state) : PageViewModel(state)
{
    public const string MediaFilter =
        "Imágenes, videos y Bink|*.png;*.jpg;*.jpeg;*.bmp;*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.bik|Imágenes|*.png;*.jpg;*.jpeg;*.bmp|Videos|*.mp4;*.m4v;*.mov;*.wmv;*.avi|Video Bink ya convertido|*.bik";

    public override string Title => "Menú principal";
    public override string Glyph => ""; // TV monitor (Segoe Fluent / MDL2)

    public IReadOnlyList<string> Tabs { get; } = ["Fondo", "Íconos"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBackgroundTab), nameof(IsIconsTab))]
    private string _selectedTab = "Fondo";

    public bool IsBackgroundTab => SelectedTab == "Fondo";
    public bool IsIconsTab => SelectedTab == "Íconos";

    /// <summary>The background being edited.</summary>
    public BackgroundSlotViewModel Slot { get; } = new();

    /// <summary>Shows a generic outline of the game's menu over the preview.</summary>
    [ObservableProperty]
    private bool _showMenuOverlay = true;

    [ObservableProperty]
    private string _stateTitle = string.Empty;

    [ObservableProperty]
    private string _stateText = string.Empty;

    [ObservableProperty]
    private Tone _stateTone = Tone.Info;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    private bool _canRestore;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReapplyCommand))]
    private bool _canReapply;

    [ObservableProperty]
    private string _details = string.Empty;

    private bool _restored;

    public static bool IsSupported(string path) => BackgroundSlotViewModel.IsSupported(path);

    private BackgroundEditorStore Store => new(Context.Paths, Context.Log);

    public override async Task OnShownAsync()
    {
        await RestoreLastAsync();
        await RefreshAsync(offerReapply: false);
    }

    public override void OnHidden() => SaveEditor();

    /// <summary>At start: when Steam put the game's backgrounds back over the player's one, offer to apply it again.</summary>
    public async Task CheckAtStartupAsync()
    {
        if (Context.GameServices?.Backgrounds is not { } service)
        {
            return;
        }

        var offer = await Task.Run(service.ShouldOfferReapply);
        if (offer)
        {
            await RefreshAsync(offerReapply: true);
        }
    }

    [RelayCommand]
    private async Task PickPicture()
    {
        if (Dialogs.OpenFile(MediaFilter) is { } file)
        {
            await LoadPicture(file);
        }
    }

    [RelayCommand]
    private async Task LoadPicture(string? file)
    {
        if (file is null || !IsSupported(file))
        {
            Status = "Elige una imagen (PNG, JPG o BMP), un video (MP4) o un .bik.";
            return;
        }

        try
        {
            await Slot.LoadAsync(file);
            ApplyCommand.NotifyCanExecuteChanged();
            SaveEditor();
        }
        catch (Exception ex) when (ex is ModLoaderException or NotSupportedException or FileFormatException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            Status = ex is ModLoaderException ? ex.Message : "No se pudo abrir ese archivo. Prueba con otro (PNG, JPG o MP4).";
        }
    }

    /// <summary>The last background in the editor comes back with its adjustments, so it can be retouched.</summary>
    private async Task RestoreLastAsync()
    {
        if (_restored)
        {
            return;
        }

        _restored = true;
        var saved = await Task.Run(Store.Load);
        if (saved.Count > 0 && saved[0] is { } last && File.Exists(last.SourcePath))
        {
            try
            {
                await Slot.LoadAsync(last.SourcePath, last.Edits);
                ApplyCommand.NotifyCanExecuteChanged();
            }
            catch (ModLoaderException ex)
            {
                Context.Log.Warn("menu-background", $"No se pudo volver a abrir el último fondo: {ex.Message}");
            }
        }
    }

    private void SaveEditor()
    {
        try
        {
            Store.Save([Slot.SourcePath is { } path ? new SavedBackground(path, Slot.Edits) : null]);
        }
        catch (IOException ex)
        {
            Context.Log.Warn("menu-background", $"No se pudieron guardar los ajustes del fondo: {ex.Message}");
        }
    }

    private bool CanApply() => Slot.HasSource && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private Task Apply() => RunAsync("Aplicando el fondo", async () =>
    {
        var services = Context.RequireGame();
        if (Slot.SourcePath is not { } source)
        {
            return;
        }

        if (Context.Monitor.IsGameRunning())
        {
            Dialogs.ShowError("Cierra el juego", "Cierra Left 4 Dead 2 para cambiar el fondo del menú y vuelve a pulsar «Aplicar fondo».");
            return;
        }

        SaveEditor();
        Progress = null;
        var output = Path.Combine(Context.Paths.Cache, "menu-background.bik");
        long size;
        var notes = new List<string>();
        if (Slot.IsBink)
        {
            // A ready-made .bik (for example one of the test files): validated and applied as it is.
            output = source;
            size = new FileInfo(source).Length;
        }
        else
        {
            if (await EnsureRadAsync() is not { } rad)
            {
                return;
            }

            var encoder = new BinkEncoder(rad, Context.Log);
            if (Slot.IsVideo)
            {
                Status = "Convirtiendo el video (puede tardar unos minutos)…";
                var video = VideoPlan.For(Slot.SourceWidth, Slot.SourceHeight, Slot.VideoSeconds, Slot.Edits);
                (size, var recompressed) = await encoder.EncodeVideoAsync(source, video, output);
                if (video.Trimmed)
                {
                    notes.Add(string.Create(CultureInfo.CurrentCulture, $"se usaron los primeros {VideoPlan.MaxSeconds} s"));
                }

                var sourceBytes = new FileInfo(source).Length;
                if (recompressed)
                {
                    notes.Add("se comprimió más para no pasar de 100 MB");
                }
                else if (sourceBytes > VideoPlan.MaxBytes)
                {
                    notes.Add($"pesaba {FormatMb(sourceBytes)} y se comprimió a {FormatMb(size)} para no pasar de 100 MB");
                }
            }
            else
            {
                Status = "Preparando la imagen…";
                var edits = Slot.Edits;
                var frame = Path.Combine(Context.Paths.Cache, "menu-background-frame.bmp");
                var plan = await Task.Run(() =>
                {
                    var image = WicImageLoader.Load(source).Frames[0];
                    var still = StillPlan.For(image.Width, image.Height, edits);
                    BackgroundRenderer.WriteBmp(BackgroundRenderer.Render(image, edits, still.OutputWidth, still.OutputHeight), frame);
                    return StillPlan.Rendered(still.OutputWidth, still.OutputHeight);
                });
                Status = "Convirtiendo la imagen…";
                size = await encoder.EncodeStillAsync(frame, plan, output);
                TryDelete(frame);
            }
        }

        Status = "Escribiendo el fondo en el juego…";
        var progress = new Progress<double>(p => Progress = p);
        await Task.Run(() => services.Backgrounds.Apply(output, Path.GetFileName(source), progress));
        if (!Slot.IsBink)
        {
            TryDelete(output);
        }

        Progress = null;
        await RefreshAsync(offerReapply: false);
        var extra = notes.Count > 0 ? " Aviso: " + string.Join("; ", notes) + "." : string.Empty;
        Status = string.Create(CultureInfo.CurrentCulture, $"✓ Fondo aplicado ({FormatMb(size)}).{extra} Abre Left 4 Dead 2 para verlo.");
        if (notes.Count > 0)
        {
            Dialogs.Info("Fondo aplicado", $"Tu video ya es el fondo del menú, con un cambio: {string.Join("; ", notes)}.");
        }
    });

    [RelayCommand(CanExecute = nameof(CanReapply))]
    private Task Reapply() => RunAsync("Volviendo a aplicar el fondo", async () =>
    {
        var services = Context.RequireGame();
        var progress = new Progress<double>(p => Progress = p);
        await Task.Run(() => services.Backgrounds.Reapply(progress));
        Progress = null;
        await RefreshAsync(offerReapply: false);
        Status = "✓ Tu fondo vuelve a estar en el menú.";
    });

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private Task Restore() => RunAsync("Volviendo al fondo original", async () =>
    {
        var services = Context.RequireGame();
        if (!Dialogs.Confirm("Volver al fondo original", "Se pondrán otra vez los fondos del menú que trae el juego. Tu imagen no se borra de tu PC.", confirmText: "Volver al original"))
        {
            return;
        }

        var result = await Task.Run(services.Backgrounds.Restore);
        await RefreshAsync(offerReapply: false);
        if (result == MenuBackgroundRestore.NoBackup)
        {
            Dialogs.Info("Sin copia del fondo original", NoBackupHelp);
            return;
        }

        Status = "✓ El menú vuelve a tener el fondo original del juego.";
    });

    private const string NoBackupHelp =
        "EITOX no tiene una copia de los fondos originales (cuando aplicaste el primero ya había otro fondo puesto).\n\n" +
        "Para recuperarlos: en Steam, clic derecho en Left 4 Dead 2 › Propiedades › Archivos instalados › «Verificar integridad de los archivos». " +
        "Steam descargará los fondos del juego.";

    /// <summary>Finds RAD Video Tools, or installs it with the player's permission. Null when the player says no.</summary>
    private async Task<string?> EnsureRadAsync()
    {
        if (Context.RadTools.FindExecutable() is { } existing)
        {
            return existing;
        }

        if (!Dialogs.Confirm("Hace falta RAD Video Tools",
                "El menú de Left 4 Dead 2 usa videos Bink. Para convertir tu imagen, EITOX usa RAD Video Tools, el programa gratuito " +
                "de Epic Games que los crea.\n\n" +
                "Se descarga una sola vez (unos 1,3 MB) de radgametools.com, EITOX comprueba su firma digital y lo instala en su carpeta " +
                "de datos, sin pedir permisos de administrador.",
                confirmText: "Descargar e instalar"))
        {
            Status = "Sin RAD Video Tools no se puede convertir la imagen.";
            return null;
        }

        Status = "Descargando RAD Video Tools…";
        var progress = new Progress<double>(p => Progress = p);
        var exe = await Context.RadTools.InstallAsync(progress);
        Progress = null;
        return exe;
    }

    private async Task RefreshAsync(bool offerReapply)
    {
        if (Context.GameServices?.Backgrounds is not { } service)
        {
            StateTitle = "Juego no encontrado";
            StateText = "EITOX necesita encontrar Left 4 Dead 2 para cambiar el fondo del menú (página Juego).";
            StateTone = Tone.Warn;
            CanRestore = CanReapply = false;
            return;
        }

        var status = await Task.Run(service.GetStatus);
        var source = status.SourceName ?? "tu imagen";
        (StateTitle, StateText, StateTone) = status.State switch
        {
            MenuBackgroundState.Applied => ("Tu fondo está puesto", $"El menú muestra «{source}».", Tone.Good),
            MenuBackgroundState.Replaced => ("Steam devolvió el fondo original",
                $"Tu fondo «{source}» ya no está: Steam puso los del juego (al verificar los archivos o al actualizarse).", Tone.Warn),
            MenuBackgroundState.Foreign => ("Hay un fondo de otro mod",
                "Los fondos del menú son un mismo video que no puso EITOX. Si aplicas uno, «Volver al fondo original» no podrá recuperar ese.", Tone.Info),
            MenuBackgroundState.Interrupted => ("Un cambio de fondo quedó a medias",
                "Al aplicar o volver al original, EITOX deja primero los archivos como estaban.", Tone.Warn),
            MenuBackgroundState.MissingMediaFolder => ("No se encontró la carpeta de fondos",
                "Falta left4dead2\\media en el juego. Verifica los archivos del juego en Steam.", Tone.Bad),
            _ => ("Fondo original del juego", "El menú muestra los fondos que trae Left 4 Dead 2.", Tone.Info),
        };
        CanReapply = status.CanReapply && status.State is MenuBackgroundState.Replaced or MenuBackgroundState.Interrupted;
        CanRestore = status.State is MenuBackgroundState.Applied or MenuBackgroundState.Replaced or MenuBackgroundState.Interrupted;
        Details = string.Join('\n',
            $"Carpeta: {service.MediaDir}",
            $"Archivos: {string.Join(", ", MenuBackgroundService.FileNames)} (el mismo video con los 5 nombres)",
            status.AppliedBytes is { } bytes ? $"Fondo aplicado: {FormatMb(bytes)}, Bink 1 (BIKi), sin sonido" : "Fondo aplicado: ninguno",
            $"Salida: lados múltiplos de {StillPlan.Block} (1080p sale a 1920x1088) para que el juego no muestre una franja verde abajo",
            $"Imagen: {BinkEncoder.StillSeconds} s a {BinkEncoder.FrameRate} fps; video: hasta {VideoPlan.MaxSeconds} s a 30 fps",
            "Video: encuadre, brillo, saturación y contraste (solo subirlo) se hacen en RAD; oscurecer y desenfoque son solo para imágenes",
            $"Copia de los originales: {(status.HasOriginalBackup ? "sí" : "no")}",
            $"RAD Video Tools: {Context.RadTools.FindExecutable() ?? "sin instalar (se descarga al aplicar el primer fondo)"}");

        if (offerReapply && status is { State: MenuBackgroundState.Replaced, CanReapply: true })
        {
            var choice = Dialogs.Choose("Fondo del menú",
                $"Steam devolvió los fondos originales del menú (al verificar los archivos o al actualizarse el juego). ¿Vuelves a poner «{source}»?",
                "Volver a aplicar", "Ahora no");
            if (choice == true)
            {
                await ReapplyCommand.ExecuteAsync(null);
            }
            else
            {
                await Task.Run(service.DismissReapply);
            }
        }
    }

    private static string FormatMb(long bytes) => string.Create(CultureInfo.CurrentCulture, $"{bytes / 1024d / 1024:0.0} MB");

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // A leftover in the cache folder does no harm.
        }
    }
}
