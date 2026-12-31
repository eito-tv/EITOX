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
/// backgrounds of L4D2's menus (the game picks one when it starts): a picture is made with layers in <see cref="Art"/>, a video
/// gets its frame, light, colour and the exact part to use, with a generic outline of the menu over the preview. They become
/// Bink 1 videos with RAD Video Tools and are written over the game's five background videos; «Volver al fondo original» puts
/// the game's own back. «Íconos»: the mode icons. The other sections are in BackgroundsViewModel.Look.cs, and
/// what the editor makes for each place in BackgroundsViewModel.Art.cs.
/// </summary>
public sealed partial class BackgroundsViewModel : PageViewModel
{
    public const string MediaFilter =
        "Imágenes y videos|*.png;*.jpg;*.jpeg;*.bmp;*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.bik|Imágenes|*.png;*.jpg;*.jpeg;*.bmp|Videos|*.mp4;*.m4v;*.mov;*.wmv;*.avi";

    private CancellationTokenSource? _applying;
    private bool _restored;

    public BackgroundsViewModel(AppState state)
        : base(state)
    {
        Slots = [.. Enumerable.Range(0, MenuBackgroundService.FileCount).Select(i => new BackgroundSlotViewModel { Index = i })];
        _slot = Slots[0];
        _section = Sections[0];
        Art = NewEditor();
        ShowMark();
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.ShowMark))
            {
                ShowMark();
            }
        };
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsBusy))
            {
                ApplyCommand.NotifyCanExecuteChanged(); // it waits for whatever is being done
            }
        };
    }

    /// <summary>The logo of the corner, on every background the player puts.</summary>
    private void ShowMark()
    {
        foreach (var slot in Slots)
        {
            slot.Mark = State.Mark;
        }
    }

    [RelayCommand]
    private void TakeMarkOff() => State.ShowMark = false;

    public override string Title => Lang.T("Menú del juego");
    public override string Sprite => "menu/fondos";
    public override string Glyph => ""; // TV monitor (Segoe Fluent / MDL2)
    public override SectionLook Look => SectionLooks.Menu;

    private const string BackgroundId = "fondo", OpeningId = "abrir", IconsId = "iconos", SongId = "musica", SoundsId = "sonidos";

    public IReadOnlyList<MenuSection> Sections { get; } =
    [
        new(BackgroundId, Lang.T("Fondo"), Lang.T("Lo que se ve detrás del menú"), "menu/fondos", SectionLooks.Menu),
        new(OpeningId, Lang.T("Al abrir"), Lang.T("La imagen mientras carga el juego"), "menu/abrir", SectionLooks.MenuOpening),
        new(IconsId, Lang.T("Íconos"), Lang.T("Los cuadros de cada modo"), "menu/iconos", SectionLooks.MenuIcons),
        new(SongId, Lang.T("Música"), Lang.T("La canción del menú"), "menu/musica", SectionLooks.MenuSong),
        new(SoundsId, Lang.T("Sonidos"), Lang.T("Lo que suena al moverte y elegir"), "temas/sonido", SectionLooks.MenuSounds),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBackgroundTab), nameof(IsOpeningTab), nameof(IsIconsTab), nameof(IsSongTab), nameof(IsSoundsTab), nameof(HeadTitle), nameof(HeadText), nameof(HeadWarns))]
    private MenuSection _section;

    public bool IsBackgroundTab => Section.Id == BackgroundId;
    public bool IsOpeningTab => Section.Id == OpeningId;
    public bool IsIconsTab => Section.Id == IconsId;
    public bool IsSongTab => Section.Id == SongId;
    public bool IsSoundsTab => Section.Id == SoundsId;

    /// <summary>What is said on top of the section: how it is now, or what it is for.</summary>
    public string HeadTitle => Section.Id switch
    {
        BackgroundId => StateTitle,
        OpeningId => Lang.T("Lo que ves mientras abre el juego"),
        IconsId => Lang.T("Los cuadros para elegir partida"),
        SongId => Lang.T("La canción del menú"),
        _ => Lang.T("Lo que suena en el menú"),
    };

    public string HeadText => Section.Id switch
    {
        BackgroundId => StateText,
        OpeningId => Lang.T("Sale justo antes del menú. Pon la imagen que quieras: EITOX la acomoda."),
        IconsId => IconsStateText,
        SongId => Lang.T("Suena cada vez que estás en el menú, en lugar de las del juego."),
        _ => Lang.T("Elige un sonido corto para cada momento. EITOX lo deja al volumen correcto."),
    };

    public bool HeadWarns => IsBackgroundTab && StateTone is Tone.Warn or Tone.Bad;

    partial void OnSectionChanged(MenuSection value) => _listening?.Stop();

    // ---------------- Íconos ----------------

    public const string ImageFilter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp";

    /// <summary>The mode icons, each with the game's picture and the player's replacement.</summary>
    public ObservableCollection<MenuIconItemViewModel> Icons { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeadText))]
    private string _iconsStateText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RevertAllIconsCommand))]
    private bool _hasCustomIcons;

    private async Task LoadIconsAsync()
    {
        if (Context.GameServices?.MenuIcons is not { } service)
        {
            IconsStateText = Lang.T("No encontramos Left 4 Dead 2. Dinos dónde está en «Ajustes».");
            return;
        }

        var (states, active) = await Task.Run(() => (service.GetIcons(), service.IsAddonActive()));
        Icons.Clear();
        foreach (var s in states.Where(s => s.Original is not null || s.Replacement is not null))
        {
            Icons.Add(new MenuIconItemViewModel(s));
        }

        HasCustomIcons = Icons.Any(i => i.HasReplacement);
        Mark(IconsId, HasCustomIcons);
        IconsStateText = !HasCustomIcons
            ? Lang.T("Son los del juego. Cambia el que quieras por una imagen tuya.")
            : active
                ? Lang.F($"Ya usas {LibraryViewModel.Count(Icons.Count(i => i.HasReplacement), Lang.T("ícono tuyo"), Lang.T("íconos tuyos"))}.")
                : Lang.T("Tus íconos están guardados, pero el juego no los usa ahora. Cambia uno para volver a ponerlos.");
    }

    [RelayCommand]
    private async Task ChangeIcon(MenuIconItemViewModel? item)
    {
        if (item is not null)
        {
            await EditIconAsync(item);
        }
    }

    [RelayCommand]
    private Task RevertIcon(MenuIconItemViewModel? item) => item is null ? Task.CompletedTask : RunAsync($"Volviendo al ícono «{item.Name}» original", async () =>
    {
        var service = Context.RequireGame().MenuIcons;
        await Task.Run(() => service.Revert(item.Icon));
        await LoadIconsAsync();
        Status = Lang.F($"✓ «{item.Name}» vuelve a tener el ícono del juego.");
    });

    [RelayCommand(CanExecute = nameof(HasCustomIcons))]
    private Task RevertAllIcons() => RunAsync("Volviendo a los íconos originales", async () =>
    {
        var service = Context.RequireGame().MenuIcons;
        if (!Dialogs.Confirm(Lang.T("Volver a los del juego"), Lang.T("Todos los íconos vuelven a ser los originales. Tus imágenes no se borran."), confirmText: Lang.T("Volver a los del juego")))
        {
            return;
        }

        await Task.Run(service.RevertAll);
        await LoadIconsAsync();
        Status = Lang.T("✓ El menú vuelve a tener los íconos del juego.");
    });

    /// <summary>The five backgrounds; the game picks one of them each time it starts.</summary>
    public ObservableCollection<BackgroundSlotViewModel> Slots { get; }

    /// <summary>The background being edited.</summary>
    [ObservableProperty]
    private BackgroundSlotViewModel _slot;

    /// <summary>Video quality, for every background (the size each one may reach).</summary>
    public IReadOnlyList<VideoQualityLevel> Qualities { get; } = [.. VideoQualityLevel.All.Select(Named)];

    private static VideoQualityLevel Named(VideoQualityLevel level) => level with { Name = Lang.T(level.Name) };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(QualityText), nameof(IsMaximum))]
    private VideoQualityLevel _quality = Named(VideoQualityLevel.Of(VideoQuality.Balanced));

    public bool IsMaximum => Quality.Quality == VideoQuality.Maximum;

    public string QualityText => Lang.F($"Hasta {Quality.MaxSeconds:0} segundos. Cuanto más corto, mejor se ve.");

    /// <summary>«Fundido en el bucle»: the end of a video fades to black and its start back, so the jump does not show.</summary>
    [ObservableProperty]
    private bool _crossfade = true;

    /// <summary>Shows a generic outline of the game's menu over the preview.</summary>
    [ObservableProperty]
    private bool _showMenuOverlay = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeadTitle))]
    private string _stateTitle = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeadText))]
    private string _stateText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeadWarns))]
    private Tone _stateTone = Tone.Info;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    private bool _canRestore;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReapplyCommand))]
    private bool _canReapply;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelApplyCommand))]
    private bool _isApplying;

    /// <summary>One that was in the menu has been taken away here, and the game does not know yet.</summary>
    private bool _isOneOut;

    private int ChosenCount => Slots.Count(s => !s.IsEmpty);

    /// <summary>There is something to put: a new one, or one less.</summary>
    public bool HasChosen => Slots.Any(s => s.HasSource) || (_isOneOut && ChosenCount > 0);

    public string ChosenText => ChosenCount == 1 ? Lang.T("Saldrá siempre el tuyo. Cierra el juego antes de ponerlo.") : Lang.F($"Saldrán tus {ChosenCount} fondos, uno distinto cada vez. Cierra el juego antes de ponerlos.");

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
    private async Task ClearSlot(BackgroundSlotViewModel? slot)
    {
        slot ??= Slot;
        // Over the one that is in the menu there may be another, still not put: that one goes first.
        var isAnother = slot.HasSource && slot.InMenu is { } old && old.SourceName != slot.SourceName;
        slot.Clear();
        SaveEditor();
        if (slot.InMenu is not null && !isAnother)
        {
            (slot.InMenu, slot.InMenuPicture, _isOneOut) = (null, null, true);
            if (ChosenCount == 0)
            {
                // It was the only one: without it the game's own come back. If the player says no, it stays.
                await RestoreCommand.ExecuteAsync(null);
                await RefreshAsync(offerReapply: false);
            }
        }

        NotifyChosen();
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
            Status = Lang.T("Elige una imagen (PNG, JPG) o un video (MP4).");
            return;
        }

        if (BackgroundSlotViewModel.IsSupportedImage(file))
        {
            await EditBackgroundAsync(Slot, file);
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
            Status = ex is ModLoaderException ? Lang.Show(ex.Message) : Lang.T("No se pudo abrir ese archivo. Prueba con otro (PNG, JPG o MP4).");
        }
    }

    private void NotifyChosen()
    {
        OnPropertyChanged(nameof(HasChosen));
        OnPropertyChanged(nameof(ChosenText));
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
        Quality = Named(VideoQualityLevel.Of(saved.Quality));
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
                await Slots[i].LoadAsync(last.SourcePath, last.Edits, last.TrimStart, last.TrimEnd, last.Name);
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
                Slots = [.. Slots.Select(s => s.Saved)],
            });
        }
        catch (IOException ex)
        {
            Context.Log.Warn("menu-background", $"No se pudieron guardar los ajustes de los fondos: {ex.Message}");
        }
    }

    private bool CanApply() => HasChosen && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private Task Apply() => RunAsync("Poniendo tus fondos", async () =>
    {
        var services = Context.RequireGame();
        var chosen = Slots.Where(s => !s.IsEmpty).ToList();
        if (chosen.Count == 0)
        {
            return;
        }

        if (Context.Monitor.IsGameRunning())
        {
            Dialogs.ShowError(Lang.T("Cierra el juego"), Lang.T("Cierra Left 4 Dead 2 y vuelve a pulsar «Poner en el juego»."));
            return;
        }

        SaveEditor();
        string? rad = null;
        if (chosen.Any(s => s.HasSource && !s.IsBink) && (rad = await EnsureRadAsync()) is null)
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
                var where = chosen.Count > 1 ? Lang.F($"{slot.Label} ({k + 1} de {chosen.Count})") : slot.Label;
                Progress = null;
                if (slot.IsKept)
                {
                    sources.Add(slot.InMenu! with { Place = slot.Index });
                    continue;
                }

                if (slot.IsBink)
                {
                    sources.Add(new MenuBackgroundSource(slot.SourcePath!, slot.SourceName!, Place: slot.Index));
                    continue;
                }

                var output = Path.Combine(Context.Paths.Cache, $"menu-background-{slot.Index + 1}.bik");
                made.Add(output);
                var encoder = new BinkEncoder(rad!, Context.Log);
                if (slot.IsVideo)
                {
                    Status = Lang.F($"{where}: convirtiendo el video (puede tardar unos minutos)…");
                    var plan = slot.PlanVideo(Crossfade);
                    var (_, recompressed) = await encoder.EncodeVideoAsync(slot.SourcePath!, plan, output, cancel.Token);
                    if (recompressed)
                    {
                        notes.Add(Lang.F($"{slot.Label}: el video pesaba demasiado y le bajamos un poco la calidad, para que el juego no se trabe"));
                    }
                }
                else
                {
                    Status = Lang.F($"{where}: preparando la imagen…");
                    var edits = slot.Edits;
                    var source = slot.SourcePath!;
                    var mark = State.Mark;
                    var frame = Path.Combine(Context.Paths.Cache, $"menu-background-frame-{slot.Index + 1}.bmp");
                    made.Add(frame);
                    var plan = await Task.Run(() =>
                    {
                        var image = WicImageLoader.Load(source).Frames[0];
                        var still = StillPlan.For(image.Width, image.Height, edits);
                        BackgroundRenderer.WriteBmp(BackgroundRenderer.Render(image, edits, still.OutputWidth, still.OutputHeight, mark), frame);
                        return StillPlan.Rendered(still.OutputWidth, still.OutputHeight);
                    }, cancel.Token);
                    Status = Lang.F($"{where}: convirtiendo la imagen…");
                    await encoder.EncodeStillAsync(frame, plan, output, cancel.Token);
                }

                var picture = Path.Combine(Context.Paths.Cache, $"menu-background-{slot.Index + 1}.png");
                made.Add(picture);
                sources.Add(new MenuBackgroundSource(output, slot.SourceName!, await new MenuPictures(Context).SaveStillAsync(slot.Saved!, picture), slot.Index));
            }

            cancel.Token.ThrowIfCancellationRequested();
            IsApplying = false;
            Status = Lang.T("Llevándolos al juego…");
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
        var what = sources.Count == 1 ? Lang.T("Fondo puesto") : Lang.F($"{sources.Count} fondos puestos");
        var extra = notes.Count > 0 ? Lang.T(" Aviso: ") + string.Join("; ", notes) + "." : string.Empty;
        Status = Lang.F($"✓ {what}.{extra} Abre Left 4 Dead 2 para verlo.");
        if (notes.Count > 0)
        {
            Dialogs.Info(Lang.T("Fondos puestos"), string.Join("\n", notes));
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
        Status = Lang.T("✓ Tus fondos vuelven a estar en el menú.");
    });

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private Task Restore() => RunAsync("Volviendo al fondo original", async () =>
    {
        var services = Context.RequireGame();
        if (!Dialogs.Confirm(Lang.T("Volver al fondo original"), Lang.T("Vuelven los fondos que trae el juego. Tus imágenes y videos no se borran."), confirmText: Lang.T("Volver al original")))
        {
            return;
        }

        var result = await Task.Run(services.Backgrounds.Restore);
        await RefreshAsync(offerReapply: false);
        if (result == MenuBackgroundRestore.NoBackup)
        {
            Dialogs.Info(Lang.T("Cómo recuperar el original"), NoBackupHelp);
            return;
        }

        Status = Lang.T("✓ El menú vuelve a tener el fondo original del juego.");
    });

    private static string NoBackupHelp => Lang.T(
        "EITOX no tiene copia, porque ya había otro fondo puesto.\n\n" +
        "En Steam: clic derecho en Left 4 Dead 2, «Propiedades», «Archivos instalados» y «Verificar integridad de los archivos». " +
        "Steam los baja otra vez.");

    /// <summary>Finds RAD Video Tools, or installs it with the player's permission. Null when the player says no.</summary>
    private async Task<string?> EnsureRadAsync()
    {
        if (Context.RadTools.FindExecutable() is { } existing)
        {
            return existing;
        }

        if (!Dialogs.Confirm(Lang.T("Falta un programa gratis"),
                Lang.T("Para que el juego entienda tu imagen o tu video hace falta RAD Video Tools, " +
                "un programa gratuito de Epic Games.\n\n" +
                "Se baja una sola vez (1,3 MB) de radgametools.com y EITOX " +
                "comprueba que sea el auténtico."),
                confirmText: Lang.T("Descargar")))
        {
            Status = Lang.T("Sin ese programa no se pueden poner fondos.");
            return null;
        }

        Status = Lang.T("Descargando RAD Video Tools…");
        var progress = new Progress<double>(p => Progress = p);
        var exe = await Context.RadTools.InstallAsync(progress);
        Progress = null;
        return exe;
    }

    private async Task RefreshAsync(bool offerReapply)
    {
        if (Context.GameServices?.Backgrounds is not { } service)
        {
            StateTitle = Lang.T("Juego no encontrado");
            StateText = Lang.T("Dinos dónde está Left 4 Dead 2 en «Ajustes».");
            StateTone = Tone.Warn;
            CanRestore = CanReapply = false;
            return;
        }

        var status = await Task.Run(service.GetStatus);
        var source = BackgroundSlotViewModel.Shown(status.SourceName) ?? Lang.T("tus fondos");
        (StateTitle, StateText, StateTone) = status.State switch
        {
            MenuBackgroundState.Applied => (Lang.T("Tus fondos están puestos"), Lang.F($"El menú muestra «{source}»."), Tone.Good),
            MenuBackgroundState.Replaced => (Lang.T("Steam devolvió el fondo original"),
                Lang.F($"Tus fondos («{source}») ya no están: Steam actualizó el juego y puso los suyos."), Tone.Warn),
            MenuBackgroundState.Foreign => (Lang.T("Hay un fondo de otro mod"),
                Lang.T("No lo puso EITOX. Si lo cambias, no podremos devolverte ese."), Tone.Info),
            MenuBackgroundState.Interrupted => (Lang.T("Un cambio de fondo quedó a medias"),
                Lang.T("Pon tu fondo otra vez, o vuelve al original, y queda arreglado."), Tone.Warn),
            MenuBackgroundState.MissingMediaFolder => (Lang.T("Al juego le faltan archivos"),
                Lang.T("En Steam: clic derecho en Left 4 Dead 2, «Propiedades», «Archivos instalados» y «Verificar»."), Tone.Bad),
            _ => (Lang.T("Fondo original del juego"), Lang.T("Elige abajo una casilla y pon tu imagen o tu video."), Tone.Info),
        };
        CanReapply = status.CanReapply && status.State is MenuBackgroundState.Replaced or MenuBackgroundState.Interrupted;
        Mark(BackgroundId, status.State == MenuBackgroundState.Applied);
        CanRestore = status.State is MenuBackgroundState.Applied or MenuBackgroundState.Replaced or MenuBackgroundState.Interrupted;
        await ShowInMenuAsync(status.State == MenuBackgroundState.Applied ? service.InMenu : []);

        if (offerReapply && status is { State: MenuBackgroundState.Replaced, CanReapply: true })
        {
            var choice = Dialogs.Choose(Lang.T("Fondo del menú"),
                Lang.F($"Steam actualizó el juego y puso sus fondos. ¿Ponemos otra vez los tuyos («{source}»)?"),
                Lang.T("Sí, ponlos"), Lang.T("Ahora no"));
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

    /// <summary>Each square shows what the menu has from it, also when the file it came from is no longer there.</summary>
    private async Task ShowInMenuAsync(IReadOnlyList<MenuBackgroundSource> inMenu)
    {
        var pictures = await Task.Run(() => inMenu.Select(m => Still(m.Still)).ToList());
        foreach (var slot in Slots)
        {
            var at = Enumerable.Range(0, inMenu.Count).FirstOrDefault(i => inMenu[i].Place == slot.Index, -1);
            (slot.InMenu, slot.InMenuPicture, slot.IsOriginalOut) = (at < 0 ? null : inMenu[at], at < 0 ? null : pictures[at], inMenu.Count > 0);
        }

        _isOneOut = false;
        NotifyChosen();
    }

    private System.Windows.Media.Imaging.BitmapSource? Still(string? file)
    {
        try
        {
            return file is null ? null : Bitmap(WicImageLoader.Load(file).Frames[0]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException or ArgumentException or ModLoaderException)
        {
            Context.Log.Warn("menu-background", $"No se pudo ver un fondo puesto: {ex.Message}");
            return null;
        }
    }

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
