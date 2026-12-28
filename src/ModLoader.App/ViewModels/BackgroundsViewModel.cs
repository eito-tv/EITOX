using System.Collections.ObjectModel;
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
/// «Menú del juego»: everything of the game's menu the player can make their own. «Fondo»: up to five pictures or videos of the player's choice as the
/// backgrounds of L4D2's menus (the game picks one when it starts), each adjusted in an editor (frame, light, colour,
/// darkening, blur and, for a video, the exact part to use), with a generic outline of the menu over the preview. They become
/// Bink 1 videos with RAD Video Tools and are written over the game's five background videos; «Volver al fondo original» puts
/// the game's own back. «Íconos»: the mode icons. The other sections are in BackgroundsViewModel.Look.cs.
/// </summary>
public sealed partial class BackgroundsViewModel : PageViewModel
{
    public const string MediaFilter =
        "Imágenes, videos y Bink|*.png;*.jpg;*.jpeg;*.bmp;*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.bik|Imágenes|*.png;*.jpg;*.jpeg;*.bmp|Videos|*.mp4;*.m4v;*.mov;*.wmv;*.avi|Video Bink ya convertido|*.bik";

    private CancellationTokenSource? _applying;
    private bool _restored;

    public BackgroundsViewModel(AppState state)
        : base(state)
    {
        Slots = [.. Enumerable.Range(0, MenuBackgroundService.FileCount).Select(i => new BackgroundSlotViewModel { Index = i })];
        _slot = Slots[0];
        _section = Sections[0];
    }

    public override string Title => "Menú del juego";
    public override string Sprite => "menu/fondos";
    public override string Glyph => ""; // TV monitor (Segoe Fluent / MDL2)

    private const string BackgroundId = "fondo", OpeningId = "abrir", IconsId = "iconos", SongId = "musica", SoundsId = "sonidos";

    public IReadOnlyList<MenuSection> Sections { get; } =
    [
        new(BackgroundId, "Fondo", "Lo que se ve detrás del menú", "menu/fondos"),
        new(OpeningId, "Al abrir", "La imagen mientras carga el juego", "menu/abrir"),
        new(IconsId, "Íconos", "Los cuadros de cada modo", "menu/iconos"),
        new(SongId, "Música", "La canción del menú", "menu/musica"),
        new(SoundsId, "Sonidos", "Lo que suena al moverte y elegir", "temas/sonido"),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBackgroundTab), nameof(IsOpeningTab), nameof(IsIconsTab), nameof(IsSongTab), nameof(IsSoundsTab))]
    private MenuSection _section;

    public bool IsBackgroundTab => Section.Id == BackgroundId;
    public bool IsOpeningTab => Section.Id == OpeningId;
    public bool IsIconsTab => Section.Id == IconsId;
    public bool IsSongTab => Section.Id == SongId;
    public bool IsSoundsTab => Section.Id == SoundsId;

    partial void OnSectionChanged(MenuSection value) => _listening?.Stop();

    // ---------------- Íconos ----------------

    public const string ImageFilter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp";

    /// <summary>The mode icons, each with the game's picture and the player's replacement.</summary>
    public ObservableCollection<MenuIconItemViewModel> Icons { get; } = [];

    [ObservableProperty]
    private string _iconsStateText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RevertAllIconsCommand))]
    private bool _hasCustomIcons;

    private async Task LoadIconsAsync()
    {
        if (Context.GameServices?.MenuIcons is not { } service)
        {
            IconsStateText = "No encontramos Left 4 Dead 2. Dinos dónde está en «Ajustes».";
            return;
        }

        var (states, active) = await Task.Run(() => (service.GetIcons(), service.IsAddonActive()));
        Icons.Clear();
        foreach (var s in states)
        {
            Icons.Add(new MenuIconItemViewModel(s));
        }

        HasCustomIcons = Icons.Any(i => i.HasReplacement);
        Mark(IconsId, HasCustomIcons);
        IconsStateText = !HasCustomIcons
            ? "Son los del juego. Cambia el que quieras por una imagen tuya."
            : active
                ? $"Ya usas {LibraryViewModel.Count(Icons.Count(i => i.HasReplacement), "ícono tuyo", "íconos tuyos")}."
                : "Tus íconos están guardados, pero el juego no los usa ahora. Cambia uno para volver a ponerlos.";
    }

    [RelayCommand]
    private async Task ChangeIcon(MenuIconItemViewModel? item)
    {
        if (item is not null && Dialogs.OpenFile(ImageFilter) is { } file)
        {
            await SetIconFromFile(item, file);
        }
    }

    /// <summary>A picture chosen or dropped on an icon: it is cropped from its centre to the icon's shape and size.</summary>
    public Task SetIconFromFile(MenuIconItemViewModel item, string file) => RunAsync($"Cambiando el ícono «{item.Name}»", async () =>
    {
        var service = Context.RequireGame().MenuIcons;
        if (!item.HasOriginal)
        {
            Dialogs.ShowError("Ícono no disponible", $"Esta versión del juego no tiene el ícono «{item.Name}».");
            return;
        }

        var picture = await Task.Run(() => WicImageLoader.Load(file).Frames[0]);
        await Task.Run(() => service.SetIcon(item.Icon, picture));
        await LoadIconsAsync();
        Status = $"✓ Ícono «{item.Name}» cambiado. Abre Left 4 Dead 2 para verlo.";
    });

    [RelayCommand]
    private Task RevertIcon(MenuIconItemViewModel? item) => item is null ? Task.CompletedTask : RunAsync($"Volviendo al ícono «{item.Name}» original", async () =>
    {
        var service = Context.RequireGame().MenuIcons;
        await Task.Run(() => service.Revert(item.Icon));
        await LoadIconsAsync();
        Status = $"✓ «{item.Name}» vuelve a tener el ícono del juego.";
    });

    [RelayCommand(CanExecute = nameof(HasCustomIcons))]
    private Task RevertAllIcons() => RunAsync("Volviendo a los íconos originales", async () =>
    {
        var service = Context.RequireGame().MenuIcons;
        if (!Dialogs.Confirm("Volver a los del juego", "Todos los íconos vuelven a ser los originales. Tus imágenes no se borran.", confirmText: "Volver a los del juego"))
        {
            return;
        }

        await Task.Run(service.RevertAll);
        await LoadIconsAsync();
        Status = "✓ El menú vuelve a tener los íconos del juego.";
    });

    /// <summary>The five backgrounds; the game picks one of them each time it starts.</summary>
    public ObservableCollection<BackgroundSlotViewModel> Slots { get; }

    /// <summary>The background being edited.</summary>
    [ObservableProperty]
    private BackgroundSlotViewModel _slot;

    /// <summary>Video quality, for every background (the size each one may reach).</summary>
    public IReadOnlyList<VideoQualityLevel> Qualities => VideoQualityLevel.All;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(QualityText), nameof(IsMaximum))]
    private VideoQualityLevel _quality = VideoQualityLevel.Of(VideoQuality.Balanced);

    public bool IsMaximum => Quality.Quality == VideoQuality.Maximum;

    public string QualityText => string.Create(CultureInfo.CurrentCulture,
        $"Hasta {Quality.MaxSeconds:0} segundos. Cuanto más corto, mejor se ve.");

    /// <summary>«Fundido en el bucle»: the end of a video fades to black and its start back, so the jump does not show.</summary>
    [ObservableProperty]
    private bool _crossfade = true;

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

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelApplyCommand))]
    private bool _isApplying;

    public int ChosenCount => Slots.Count(s => s.HasSource);

    public static bool IsSupported(string path) => BackgroundSlotViewModel.IsSupported(path);

    private BackgroundEditorStore Store => new(Context.Paths, Context.Log);

    partial void OnQualityChanged(VideoQualityLevel value)
    {
        foreach (var s in Slots)
        {
            s.Quality = value.Quality;
        }

        SaveEditor();
    }

    partial void OnCrossfadeChanged(bool value) => SaveEditor();

    public override async Task OnShownAsync()
    {
        await LoadOriginalsAsync();
        await RestoreLastAsync();
        await RefreshAsync(offerReapply: false);
        await LoadLookAsync();
        if (Icons.Count == 0)
        {
            await LoadIconsAsync();
        }
    }

    public override void OnHidden()
    {
        _listening?.Stop();
        SaveEditor();
    }

    /// <summary>At start: when Steam put the game's backgrounds back over the player's ones, offer to apply them again.</summary>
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
    private void SelectSlot(BackgroundSlotViewModel? slot)
    {
        if (slot is not null)
        {
            Slot = slot;
        }
    }

    [RelayCommand]
    private void ClearSlot(BackgroundSlotViewModel? slot)
    {
        (slot ?? Slot).Clear();
        NotifyChosen();
        SaveEditor();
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
            Status = "Elige una imagen (PNG, JPG) o un video (MP4).";
            return;
        }

        try
        {
            Slot.Quality = Quality.Quality;
            await Slot.LoadAsync(file);
            NotifyChosen();
            SaveEditor();
        }
        catch (Exception ex) when (ex is ModLoaderException or NotSupportedException or FileFormatException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            Status = ex is ModLoaderException ? ex.Message : "No se pudo abrir ese archivo. Prueba con otro (PNG, JPG o MP4).";
        }
    }

    private void NotifyChosen()
    {
        OnPropertyChanged(nameof(ChosenCount));
        ApplyCommand.NotifyCanExecuteChanged();
    }

    /// <summary>The backgrounds left in the editor come back with their adjustments and parts, so they can be retouched.</summary>
    private async Task RestoreLastAsync()
    {
        if (_restored)
        {
            return;
        }

        _restored = true;
        var saved = await Task.Run(Store.Load);
        Quality = VideoQualityLevel.Of(saved.Quality);
        Crossfade = saved.Crossfade;
        for (var i = 0; i < Math.Min(Slots.Count, saved.Slots.Count); i++)
        {
            if (saved.Slots[i] is not { } last || !File.Exists(last.SourcePath))
            {
                continue;
            }

            try
            {
                Slots[i].Quality = Quality.Quality;
                await Slots[i].LoadAsync(last.SourcePath, last.Edits, last.TrimStart, last.TrimEnd);
            }
            catch (ModLoaderException ex)
            {
                Context.Log.Warn("menu-background", $"No se pudo volver a abrir el fondo {i + 1}: {ex.Message}");
            }
        }

        NotifyChosen();
    }

    private void SaveEditor()
    {
        if (!_restored)
        {
            return;
        }

        try
        {
            Store.Save(new SavedBackgroundEditor
            {
                Quality = Quality.Quality,
                Crossfade = Crossfade,
                Slots = [.. Slots.Select(s => s.SourcePath is { } path ? new SavedBackground(path, s.Edits, s.IsVideo ? s.TrimStart : null, s.IsVideo ? s.TrimEnd : null) : null)],
            });
        }
        catch (IOException ex)
        {
            Context.Log.Warn("menu-background", $"No se pudieron guardar los ajustes de los fondos: {ex.Message}");
        }
    }

    private bool CanApply() => Slots.Any(s => s.HasSource) && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private Task Apply() => RunAsync("Poniendo tus fondos", async () =>
    {
        var services = Context.RequireGame();
        var chosen = Slots.Where(s => s.HasSource).ToList();
        if (chosen.Count == 0)
        {
            return;
        }

        if (Context.Monitor.IsGameRunning())
        {
            Dialogs.ShowError("Cierra el juego", "Cierra Left 4 Dead 2 y vuelve a pulsar «Poner en el juego».");
            return;
        }

        SaveEditor();
        string? rad = null;
        if (chosen.Any(s => !s.IsBink) && (rad = await EnsureRadAsync()) is null)
        {
            return;
        }

        using var cancel = new CancellationTokenSource();
        _applying = cancel;
        IsApplying = true;
        var made = new List<string>();
        var sources = new List<MenuBackgroundSource>();
        var notes = new List<string>();
        try
        {
            for (var k = 0; k < chosen.Count; k++)
            {
                var slot = chosen[k];
                var where = chosen.Count > 1 ? $"{slot.Label} ({k + 1} de {chosen.Count})" : slot.Label;
                Progress = null;
                if (slot.IsBink)
                {
                    sources.Add(new MenuBackgroundSource(slot.SourcePath!, Path.GetFileName(slot.SourcePath!)));
                    continue;
                }

                var output = Path.Combine(Context.Paths.Cache, $"menu-background-{slot.Index + 1}.bik");
                made.Add(output);
                var encoder = new BinkEncoder(rad!, Context.Log);
                if (slot.IsVideo)
                {
                    Status = $"{where}: convirtiendo el video (puede tardar unos minutos)…";
                    var plan = slot.PlanVideo(Crossfade);
                    var (size, recompressed) = await encoder.EncodeVideoAsync(slot.SourcePath!, plan, output, cancel.Token);
                    if (recompressed)
                    {
                        notes.Add($"{slot.Label}: se comprimió más para no pasar de {plan.Level.MaxBytes / 1024 / 1024} MB ({FormatMb(size)})");
                    }
                }
                else
                {
                    Status = $"{where}: preparando la imagen…";
                    var edits = slot.Edits;
                    var source = slot.SourcePath!;
                    var frame = Path.Combine(Context.Paths.Cache, $"menu-background-frame-{slot.Index + 1}.bmp");
                    made.Add(frame);
                    var plan = await Task.Run(() =>
                    {
                        var image = WicImageLoader.Load(source).Frames[0];
                        var still = StillPlan.For(image.Width, image.Height, edits);
                        BackgroundRenderer.WriteBmp(BackgroundRenderer.Render(image, edits, still.OutputWidth, still.OutputHeight), frame);
                        return StillPlan.Rendered(still.OutputWidth, still.OutputHeight);
                    }, cancel.Token);
                    Status = $"{where}: convirtiendo la imagen…";
                    await encoder.EncodeStillAsync(frame, plan, output, cancel.Token);
                }

                sources.Add(new MenuBackgroundSource(output, Path.GetFileName(slot.SourcePath!)));
            }

            cancel.Token.ThrowIfCancellationRequested();
            IsApplying = false;
            Status = "Llevándolos al juego…";
            var progress = new Progress<double>(p => Progress = p);
            await Task.Run(() => services.Backgrounds.Apply(sources, progress));
        }
        catch (OperationCanceledException)
        {
            throw new ModLoaderException(ErrorCode.Cancelled, "Cancelado: el juego no cambió.");
        }
        finally
        {
            IsApplying = false;
            _applying = null;
            foreach (var f in made)
            {
                TryDelete(f);
            }
        }

        Progress = null;
        await RefreshAsync(offerReapply: false);
        var what = sources.Count == 1 ? "Fondo puesto" : $"{sources.Count} fondos puestos";
        var extra = notes.Count > 0 ? " Aviso: " + string.Join("; ", notes) + "." : string.Empty;
        Status = $"✓ {what}.{extra} Abre Left 4 Dead 2 para verlo.";
        if (notes.Count > 0)
        {
            Dialogs.Info("Fondos puestos", string.Join("\n", notes));
        }
    });

    private bool CanCancelApply() => IsApplying;

    [RelayCommand(CanExecute = nameof(CanCancelApply))]
    private void CancelApply() => _applying?.Cancel();

    [RelayCommand(CanExecute = nameof(CanReapply))]
    private Task Reapply() => RunAsync("Poniendo otra vez tus fondos", async () =>
    {
        var services = Context.RequireGame();
        var progress = new Progress<double>(p => Progress = p);
        await Task.Run(() => services.Backgrounds.Reapply(progress));
        Progress = null;
        await RefreshAsync(offerReapply: false);
        Status = "✓ Tus fondos vuelven a estar en el menú.";
    });

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private Task Restore() => RunAsync("Volviendo al fondo original", async () =>
    {
        var services = Context.RequireGame();
        if (!Dialogs.Confirm("Volver al fondo original", "Vuelven los fondos que trae el juego. Tus imágenes y videos no se borran.", confirmText: "Volver al original"))
        {
            return;
        }

        var result = await Task.Run(services.Backgrounds.Restore);
        await RefreshAsync(offerReapply: false);
        if (result == MenuBackgroundRestore.NoBackup)
        {
            Dialogs.Info("Cómo recuperar el original", NoBackupHelp);
            return;
        }

        Status = "✓ El menú vuelve a tener el fondo original del juego.";
    });

    private const string NoBackupHelp =
        "EITOX no tiene copia, porque ya había otro fondo puesto.\n\n" +
        "En Steam: clic derecho en Left 4 Dead 2, «Propiedades», «Archivos instalados» y «Verificar integridad de los archivos». " +
        "Steam los baja otra vez.";

    /// <summary>Finds RAD Video Tools, or installs it with the player's permission. Null when the player says no.</summary>
    private async Task<string?> EnsureRadAsync()
    {
        if (Context.RadTools.FindExecutable() is { } existing)
        {
            return existing;
        }

        if (!Dialogs.Confirm("Falta un programa gratis",
                "Para que el juego entienda tu imagen o tu video hace falta RAD Video Tools, " +
                "un programa gratuito de Epic Games.\n\n" +
                "Se baja una sola vez (1,3 MB) de radgametools.com y EITOX " +
                "comprueba que sea el auténtico.",
                confirmText: "Descargar"))
        {
            Status = "Sin ese programa no se pueden poner fondos.";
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
            StateText = "Dinos dónde está Left 4 Dead 2 en «Ajustes».";
            StateTone = Tone.Warn;
            CanRestore = CanReapply = false;
            return;
        }

        var status = await Task.Run(service.GetStatus);
        var source = status.SourceName ?? "tus fondos";
        (StateTitle, StateText, StateTone) = status.State switch
        {
            MenuBackgroundState.Applied => ("Tus fondos están puestos", $"El menú muestra «{source}».", Tone.Good),
            MenuBackgroundState.Replaced => ("Steam devolvió el fondo original",
                $"Tus fondos («{source}») ya no están: Steam actualizó el juego y puso los suyos.", Tone.Warn),
            MenuBackgroundState.Foreign => ("Hay un fondo de otro mod",
                "No lo puso EITOX. Si lo cambias, no podremos devolverte ese.", Tone.Info),
            MenuBackgroundState.Interrupted => ("Un cambio de fondo quedó a medias",
                "Pon tu fondo otra vez, o vuelve al original, y queda arreglado.", Tone.Warn),
            MenuBackgroundState.MissingMediaFolder => ("Al juego le faltan archivos",
                "En Steam: clic derecho en Left 4 Dead 2, «Propiedades», «Archivos instalados» y «Verificar».", Tone.Bad),
            _ => ("Fondo original del juego", "Elige abajo una casilla y pon tu imagen o tu video.", Tone.Info),
        };
        CanReapply = status.CanReapply && status.State is MenuBackgroundState.Replaced or MenuBackgroundState.Interrupted;
        Mark(BackgroundId, status.State == MenuBackgroundState.Applied);
        CanRestore = status.State is MenuBackgroundState.Applied or MenuBackgroundState.Replaced or MenuBackgroundState.Interrupted;
        Details = string.Join('\n',
            $"Carpeta: {service.MediaDir}",
            $"Archivos: {string.Join(", ", MenuBackgroundService.FileNames)} (el juego elige uno al abrirse; con menos de 5 fondos se repiten)",
            status.AppliedBytes is { } bytes ? $"Fondo más grande aplicado: {FormatMb(bytes)}, Bink 1 (BIKi), sin sonido" : "Fondos aplicados: ninguno",
            $"Salida: lados múltiplos de {StillPlan.Block} (1080p sale a 1920x1088) para que el juego no muestre una franja verde abajo",
            $"Imagen: {BinkEncoder.StillSeconds} s a {BinkEncoder.FrameRate} fps; video: siempre a 30 fps, el tramo elegido, sin sonido",
            string.Join("; ", VideoQualityLevel.All.Select(l => string.Create(CultureInfo.CurrentCulture,
                $"{l.Name}: hasta {l.MaxBytes / 1024 / 1024} MB, {l.MinRate / 1000}–{l.MaxRate / 1000} KB/s, tramo de hasta {l.MaxSeconds:0} s"))),
            "Fundido en el bucle: el final funde a negro y el inicio vuelve desde negro (¼ s cada uno)",
            "Video: encuadre, brillo, saturación y contraste (solo subirlo) se hacen en RAD; oscurecer y desenfoque son solo para imágenes",
            $"Copia de los originales: {(status.HasOriginalBackup ? "sí" : "no")}",
            $"RAD Video Tools: {Context.RadTools.FindExecutable() ?? "sin instalar (se descarga al aplicar el primer fondo)"}");

        if (offerReapply && status is { State: MenuBackgroundState.Replaced, CanReapply: true })
        {
            var choice = Dialogs.Choose("Fondo del menú",
                $"Steam actualizó el juego y puso sus fondos. ¿Ponemos otra vez los tuyos («{source}»)?",
                "Sí, ponlos", "Ahora no");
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
