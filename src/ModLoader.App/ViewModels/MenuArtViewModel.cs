using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.App.Infrastructure.Scenes;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services.Editing;
using ModLoader.Services.MenuArt;
using ModLoader.Services.OwnMods;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>One of the pictures of the menu to make, and what is done with it.</summary>
/// <param name="Now">What the game shows there.</param>
/// <param name="Put">Takes the finished picture to the game; false when it did not get there.</param>
public sealed record MenuArtJob(MenuArtPlace Place, BitmapSource? Now, Func<RgbaImage, Task<bool>> Put)
{
    /// <summary>What to open instead of the saved design.</summary>
    public MenuArtState? Start { get; init; }

    /// <summary>Told where the finished picture is each time it is saved.</summary>
    public Func<string, Task>? Kept { get; init; }
}

/// <summary>The editor of «Menú del juego», the same for a background, the picture of the start and the icons: the canvas of <see cref="LayerTools"/> with how it is now and how it will be.</summary>
/// <param name="host">The way of working of the page: see <see cref="LayerHost"/>.</param>
public sealed partial class MenuArtViewModel : ObservableObject
{
    private const int CanvasTall = 460;

    private readonly LayerHost _host;
    private readonly Dial _darken, _blur;

    /// <summary>Files of the open design that are already on disk.</summary>
    private readonly HashSet<string> _stored = [];

    private MenuArtEditor? _editor;
    private bool _isShowing;

    public MenuArtViewModel(AppState state, LayerHost host)
    {
        ArgumentNullException.ThrowIfNull(state);
        (State, _host) = (state, host);
        Backdrop = new ColorChoice(MenuArtState.Empty.Color, Swatch.Black, () =>
        {
            if (!_isShowing)
            {
                _editor?.SetColor(Backdrop!.Rgb);
            }
        });
        _darken = new Dial(Lang.T("Oscurecer"), 0, 100, " %", v => _editor?.SetDarken(v));
        _blur = new Dial(Lang.T("Borroso"), 0, 100, " %", v => _editor?.SetBlur(v));
        Reading = [_darken, _blur];
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.ShowMark) && IsEditing)
            {
                Repaint();
            }
        };
    }

    public AppState State { get; }

    /// <summary>The one being made; null while the page is shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditing), nameof(EditTitle), nameof(EditSize), nameof(UseHint), nameof(HasMenu), nameof(HasBackdrop), nameof(ShowPlaces))]
    private MenuArtJob? _job;

    [ObservableProperty]
    private LayerTools? _tools;

    /// <summary>«Así quedará».</summary>
    [ObservableProperty]
    private BitmapSource? _soon;

    [ObservableProperty]
    private string? _note;

    public bool IsEditing => Job is not null;
    public string EditTitle => Lang.Show(Job?.Place.Name) ?? string.Empty;
    public string EditSize => Job is { Place: { } place } ? $"{place.Width} × {place.Height}" : string.Empty;
    public string LeaveHint => Lang.T("Al menú del juego");
    public string UseHint => HasMenu ? Lang.T("Cierra el juego antes de ponerlo. Puedes volver al original cuando quieras.") : Lang.T("Lo ves la próxima vez que abras el juego. Puedes volver al original cuando quieras.");

    /// <summary>It is a background: the menu goes over it and the logo in its corner.</summary>
    public bool HasMenu => Job is { Place.HasMenu: true };

    /// <summary>Behind the picture, where it does not reach.</summary>
    public ColorChoice Backdrop { get; }

    public bool HasBackdrop => IsEditing;

    /// <summary>Only for a logo of Steam.</summary>
    public bool IsLogo => false;

    /// <summary>So that the menu is read over it.</summary>
    public IReadOnlyList<Dial> Reading { get; }

    /// <summary>Places drawn by EITOX, to start from.</summary>
    public IReadOnlyList<LivingScene> Places { get; } = LivingScenes.All;

    public bool ShowStart => IsEditing && Tools is { HasLayers: false };
    public bool ShowRail => IsEditing && !ShowStart;
    public bool ShowPlaces => ShowRail;

    /// <summary>Opens the saved one, or a new one with a picture.</summary>
    /// <param name="file">A picture chosen or dropped: it starts from it.</param>
    public async Task OpenAsync(MenuArtJob job, string? file = null)
    {
        ArgumentNullException.ThrowIfNull(job);
        await _host.Run("Abriendo el editor", async () =>
        {
            var store = _host.Context.MenuArts;
            var place = job.Place;
            var saved = file is null && job.Start is null ? await Task.Run(() => store.Of(place)) : null;
            var pictures = saved is null ? [] : await Task.Run(() => saved.Layers.Select(l => DesignPictures.Read(store, saved, l.File, _host.Context.Log)).ToList());
            var textSize = Math.Max(TextStamp.UsualSize, place.Height * 0.3);
            var layers = (saved?.Layers ?? []).Zip(pictures, (l, p) => DesignPictures.Ready(l, p, textSize)).OfType<EditorLayer>().ToList();
            _stored.Clear();
            _stored.UnionWith((saved?.Layers ?? []).Select(l => l.File).OfType<string>());
            var editor = new MenuArtEditor(place);
            editor.Open(file is null && job.Start is { } start ? start : saved is null ? MenuArtState.Empty : new MenuArtState(saved.Color, saved.Darken, saved.Blur, layers, null));
            _editor = editor;
            Note = null;
            Soon = job.Now;
            Job = job;
            Tools = new LayerTools(editor, _host)
            {
                TextSize = textSize,
                HasFits = true,
                WarnsTiny = false,
                DropMark = () => State.ShowMark = false,
            };
            editor.Changed += (_, _) => Show(editor);
            Show(editor);
        });
        if (file is not null && ReferenceEquals(Job, job))
        {
            await Tools!.LoadFileCommand.ExecuteAsync(file);
        }
    }

    public void Close()
    {
        _editor = null;
        Job = null;
        Tools = null;
    }

    private void Show(MenuArtEditor editor)
    {
        if (!ReferenceEquals(editor, _editor))
        {
            return;
        }

        _isShowing = true;
        Backdrop.Rgb = editor.State.Color;
        _isShowing = false;
        _darken.Show(editor.State.Darken);
        _blur.Show(editor.State.Blur);
        OnPropertyChanged(nameof(ShowStart));
        OnPropertyChanged(nameof(ShowPlaces));
        OnPropertyChanged(nameof(ShowRail));
        Repaint();
    }

    private int _wanted, _painted;
    private bool _isPainting;

    /// <summary>Paints outside the interface; what changes meanwhile is painted once, at the end.</summary>
    private async void Repaint()
    {
        _wanted++;
        if (_isPainting)
        {
            return;
        }

        _isPainting = true;
        try
        {
            while (_painted != _wanted && _editor is { } editor && Job is { } job)
            {
                var (version, state, place) = (_wanted, editor.State, job.Place);
                var isEmpty = LayerPainter.IsEmpty(state);
                var mark = isEmpty || !place.HasMenu ? null : State.Mark;
                var (canvas, blurry) = await Task.Run(() => (WicImageLoader.ToBitmap(MenuArtPainter.Preview(state, place, CanvasTall, mark)), LayerPainter.IsBlurry(state, place.Height)));
                _painted = version;
                if (!ReferenceEquals(editor, _editor) || Tools is null)
                {
                    continue;
                }

                Tools.Picture = canvas;
                Tools.HasMark = mark is not null;
                Soon = isEmpty ? job.Now : canvas;
                Note = blurry ? Lang.F($"Tu imagen es pequeña para este lugar: puede verse borrosa. Lo ideal es {EditSize}.") : null;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OutOfMemoryException)
        {
            _host.Context.Log.Error(_host.Noun, "Pintar la imagen", ex);
        }
        finally
        {
            _isPainting = false;
        }
    }

    /// <summary>«Lugares»: one of the drawings of EITOX as the picture.</summary>
    [RelayCommand]
    private Task PutPlace(LivingScene? scene) => scene is null || _editor is not { } editor ? Task.CompletedTask : _host.Run("Poniendo el dibujo", async () =>
        editor.AddPicture(await ScenePicture.EnlargedAsync(scene, editor.Place.Width, editor.Place.Height), isPixelArt: true));

    /// <summary>«Volver»: asks about what is not saved.</summary>
    [RelayCommand]
    private Task Leave()
    {
        if (_editor is { IsDirty: true } editor && !LayerPainter.IsEmpty(editor.State))
        {
            switch (_host.Dialogs.Choose(Lang.T("No la has puesto en el juego"), Lang.T("¿Guardas lo que hiciste para seguir otro día?"), Lang.T("Guardar"), Lang.T("No guardar")))
            {
                case null:
                    return Task.CompletedTask;
                case true:
                    return Keep();
            }
        }

        Close();
        return Task.CompletedTask;
    }

    /// <summary>«Solo guardar»: the game stays as it is.</summary>
    [RelayCommand]
    private Task Keep() => _host.Run("Guardando", async () =>
    {
        var isBackground = HasMenu;
        if (await StoreAsync() is not null)
        {
            Close();
            _host.Say(isBackground ? Lang.T("✓ Guardado. Cuando quieras, pulsa «Poner en el juego».") : Lang.T("✓ Guardada sin tocar el juego. La encuentras al volver a entrar aquí."));
        }
    });

    [RelayCommand]
    private async Task Use()
    {
        RgbaImage? picture = null;
        await _host.Run("Preparando tu imagen", async () => picture = await StoreAsync());
        if (picture is not null && Job is { } job && await job.Put(picture) && ReferenceEquals(Job, job))
        {
            Close();
        }
    }

    /// <summary>Keeps the design, to go on with it another day.</summary>
    /// <returns>The finished picture; null when there is nothing on the canvas.</returns>
    private async Task<RgbaImage?> StoreAsync()
    {
        if (_editor is not { } editor || Job is not { } job)
        {
            return null;
        }

        if (LayerPainter.IsEmpty(editor.State))
        {
            _host.Say(Lang.T("Primero pon una imagen o un texto."));
            return null;
        }

        var (state, place, store) = (editor.State, job.Place, _host.Context.MenuArts);
        var design = new MenuArtDesign { Id = place.Id, Name = place.Name, Color = state.Color, Darken = state.Darken, Blur = state.Blur, Layers = [.. state.Layers.Select(l => l.Design)] };
        var finished = await Task.Run(() =>
        {
            var image = MenuArtPainter.Finish(state, place);
            store.Save(design, DesignPictures.New(state.Layers.Select(l => (l.Design.File, (RgbaImage?)l.Source)), _stored), PictureFiles.ToPng(image), PictureFiles.ToPng(ImageOps.Fit(image, 256, 256, FitMode.Contain)));
            return image;
        });
        _stored.Clear();
        _stored.UnionWith(design.Files.OfType<string>());
        editor.MarkSaved();
        if (job.Kept is { } kept)
        {
            await kept(store.FinishedPath(design));
        }

        return finished;
    }
}
