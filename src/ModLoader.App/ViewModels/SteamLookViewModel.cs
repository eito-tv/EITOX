using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.App.Infrastructure.Scenes;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services.Editing;
using ModLoader.Services.Sounds;
using ModLoader.Services.SteamLook;
using ModLoader.Sprays;
using ModLoader.Steam;

namespace ModLoader.App.ViewModels;

/// <summary>The four pictures as Steam shows them together; null, not downloaded yet.</summary>
public sealed record SteamPictures(BitmapSource? Cover, BitmapSource? Hero, BitmapSource? Logo, BitmapSource? Wide)
{
    public static readonly SteamPictures None = new(null, null, null, null);

    public SteamPictures With(SteamArtKind kind, BitmapSource? picture) => kind switch
    {
        SteamArtKind.Cover => this with { Cover = picture },
        SteamArtKind.Hero => this with { Hero = picture },
        SteamArtKind.Logo => this with { Logo = picture },
        _ => this with { Wide = picture },
    };
}

/// <summary>One of the pictures that can be changed.</summary>
public sealed partial class SteamCard(SteamArtKind kind, string name, string size, string where) : ObservableObject
{
    public SteamArtKind Kind { get; } = kind;
    public string Name { get; } = name;

    /// <summary>What Valve asks for: «600 × 900».</summary>
    public string Size { get; } = size;

    /// <summary>Where it is seen in Steam.</summary>
    public string Where { get; } = where;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChanged), nameof(CanGoBack), nameof(BackText), nameof(BackHint))]
    private SteamArtPiece? _piece;

    public bool IsChanged => Piece is { Owner: not SteamArtOwner.Game };

    public bool CanGoBack => IsChanged || Piece is { HasPrevious: true };

    public string BackText => !IsChanged && Piece is { HasPrevious: true } ? "La de antes" : "Original";

    public string BackHint => !IsChanged && Piece is { HasPrevious: true } ? "Pone otra vez la que tenías en Steam" : "Vuelve a la que trae Steam";
}

/// <summary>
/// «Tu L4D2 en Steam»: how the game looks in the library of the player. First the four pictures, each on a drawing of the
/// part of Steam it changes; then the editor of the chosen one, with how it is now and how it will be.
/// </summary>
public sealed partial class SteamLookViewModel : PageViewModel
{
    private const int CanvasTall = 460;

    private SteamArtEditor? _editor;

    /// <summary>Files of the open design that are already on disk.</summary>
    private readonly HashSet<string> _stored = [];

    public SteamLookViewModel(AppState state) : base(state)
    {
        Backdrop = new ColorChoice(SteamArtState.Empty.Color, Swatch.Black, () =>
        {
            if (!_isShowing)
            {
                _editor?.SetColor(Backdrop!.Rgb);
            }
        });
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.GameRunning))
            {
                OnPropertyChanged(nameof(CanRestart));
                OnPropertyChanged(nameof(RestartText));
            }
            else if (e.PropertyName == nameof(AppState.ShowMark) && IsEditing)
            {
                Repaint();
            }
        };
    }

    public override string Title => "Tu L4D2 en Steam";
    public override string NavTitle => "L4D2 en Steam";
    public override string Glyph => "\uE7F4";
    public override SectionLook Look => SectionLooks.Steam;
    public override string Sprite => "menu/steam";

    public IReadOnlyList<SteamCard> Cards { get; } =
    [
        new(SteamArtKind.Cover, "Portada", "600 × 900", "La que ves en tu biblioteca."),
        new(SteamArtKind.Hero, "Fondo", "3840 × 1240", "Lo grande de arriba en la página del juego."),
        new(SteamArtKind.Logo, "Logo", "1280 × 720, sin fondo", "El título que va encima del fondo."),
        new(SteamArtKind.Wide, "Portada amplia", "920 × 430", "Sale en «Jugados recientemente»."),
    ];

    // ---------- What Steam has ----------

    [ObservableProperty]
    private SteamPictures _now = SteamPictures.None;

    /// <summary>There is a Steam with somebody signed in.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCards), nameof(ShowMissing))]
    private bool _isFound;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowMissing))]
    private bool _hasLooked;

    [ObservableProperty]
    private string _accountText = string.Empty;

    public bool ShowMissing => HasLooked && !IsFound;
    public bool ShowCards => IsFound && !IsEditing;

    public override Task OnShownAsync() => RefreshAsync();

    [RelayCommand]
    private async Task RefreshAsync()
    {
        try
        {
            var (look, pictures) = await Task.Run(() =>
            {
                var read = Context.SteamArt.Read();
                return (read, read is null ? SteamPictures.None : read.Pieces.Aggregate(SteamPictures.None, (all, p) => all.With(p.Kind, Load(p.Own, p.Kind) ?? Load(p.Original, p.Kind))));
            });
            foreach (var card in Cards)
            {
                card.Piece = look?.Of(card.Kind);
            }

            Now = pictures;
            IsFound = look is not null;
            AccountText = look?.Account.Name is { Length: > 0 } name ? $"Cambias el Steam de «{name}». Solo lo ves tú, y al juego no se le toca nada." : "Solo lo ves tú, y al juego no se le toca nada.";
            await LookAtSteamAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            Context.Log.Error("steam", "Leer las imágenes de Steam", ex);
        }
        finally
        {
            HasLooked = true;
        }
    }

    /// <summary>At the size it is shown: the background is a very big picture. Null when it cannot be read.</summary>
    private BitmapImage? Load(string? file, SteamArtKind kind)
    {
        if (file is null)
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(File.ReadAllBytes(file)); // the file is not left open: Steam and EITOX change it
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.DecodePixelWidth = kind switch { SteamArtKind.Hero => 1280, SteamArtKind.Cover => 300, _ => 640 };
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FormatException or ArgumentException or InvalidOperationException or OverflowException or System.Runtime.InteropServices.COMException)
        {
            Context.Log.Warn("steam", $"No se pudo leer {Path.GetFileName(file)}: {ex.Message}");
            return null;
        }
    }

    // ---------- Steam has to start again ----------

    /// <summary>The player said «Lo haré después»: not again until the next change.</summary>
    private bool _isLater;

    [ObservableProperty]
    private bool _needsRestart;

    public bool CanRestart => !State.GameRunning;

    public string RestartText => CanRestart ? "Steam se cierra y se vuelve a abrir solo. Si estás bajando algo, sigue después." : "Cierra primero Left 4 Dead 2.";

    private async Task LookAtSteamAsync()
    {
        var changed = Context.Settings.SteamArtChanged;
        var since = changed is null ? null : await Task.Run(() => Context.SteamClient.OpenSince);
        NeedsRestart = !_isLater && changed is { } at && since is { } open && open < at;
    }

    [RelayCommand]
    private void Later()
    {
        _isLater = true;
        NeedsRestart = false;
        Status = "Tus cambios se verán la próxima vez que abras Steam.";
    }

    [RelayCommand]
    private Task Restart() => RunAsync("Reiniciando Steam", async () =>
    {
        if (State.GameRunning)
        {
            Status = "Cierra Left 4 Dead 2 antes de reiniciar Steam.";
            return;
        }

        await Context.SteamClient.RestartAsync();
        Context.Settings.SteamArtChanged = null;
        State.SaveSettings();
        NeedsRestart = false;
        Status = "✓ Steam se está abriendo con tus cambios.";
    });

    private void Remember()
    {
        _isLater = false;
        Context.Settings.SteamArtChanged = DateTimeOffset.Now;
        State.SaveSettings();
    }

    /// <summary>What happens next, for the message of a change.</summary>
    private string Next() => NeedsRestart ? "Reinicia Steam para verlo." : "Lo verás cuando abras Steam.";

    // ---------- Going back ----------

    [RelayCommand]
    private Task GoBack(SteamCard? card) => card?.Piece is not { } piece ? Task.CompletedTask : RunAsync("Cambiando Steam", async () =>
    {
        var previous = piece is { Owner: SteamArtOwner.Game, HasPrevious: true };
        if (piece is { Owner: SteamArtOwner.Mine, HasPrevious: true })
        {
            switch (Dialogs.Choose(card.Name, "Antes de usar EITOX ya habías puesto una imagen en Steam. ¿A cuál quieres volver?", "La que tenía", "La original"))
            {
                case null:
                    return;
                case true:
                    previous = true;
                    break;
            }
        }

        await Task.Run(() =>
        {
            if (previous)
            {
                Context.SteamArt.RestorePrevious(card.Kind);
            }
            else
            {
                Context.SteamArt.Restore(card.Kind);
            }
        });
        Remember();
        await RefreshAsync();
        Status = $"✓ {card.Name}: tienes otra vez la imagen {(previous ? "que habías puesto" : "original")}. {Next()}";
    });

    // ---------- The editor ----------

    /// <summary>The one being made; null while the four are shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditing), nameof(ShowCards), nameof(HasBackdrop), nameof(IsLogo), nameof(EditTitle))]
    private SteamCard? _editing;

    [ObservableProperty]
    private LayerTools? _tools;

    /// <summary>«Así quedará».</summary>
    [ObservableProperty]
    private SteamPictures _soon = SteamPictures.None;

    /// <summary>What the player should know of how it looks.</summary>
    [ObservableProperty]
    private string? _note;

    public bool IsEditing => Editing is not null;
    public bool IsLogo => Editing is { Kind: SteamArtKind.Logo };
    public bool HasBackdrop => IsEditing && !IsLogo;
    public string EditTitle => Editing?.Name ?? string.Empty;

    /// <summary>Behind the picture, where it does not reach.</summary>
    public ColorChoice Backdrop { get; }

    /// <summary>Places drawn by EITOX, to start from.</summary>
    public IReadOnlyList<LivingScene> Places { get; } = LivingScenes.All;

    /// <summary>Nothing on the canvas yet: ways to start, over it.</summary>
    public bool ShowStart => IsEditing && Tools is { HasLayers: false };

    /// <summary>What can be added, beside the canvas; before there is something, over it.</summary>
    public bool ShowRail => IsEditing && !ShowStart;

    /// <summary>The places and the colour, once there is something: before, they are over the canvas.</summary>
    public bool ShowPlaces => HasBackdrop && !ShowStart;

    /// <summary>The model of «Quitar fondo» is being downloaded: the window shows «Cancelar».</summary>
    [ObservableProperty]
    private bool _isDownloadingModel;

    [RelayCommand]
    private static void CancelModelDownload() => SubjectModel.CancelDownload();

    private bool _isShowing;

    [RelayCommand]
    private Task Change(SteamCard? card) => card is null ? Task.CompletedTask : RunAsync("Abriendo el editor", async () =>
    {
        var (design, pictures) = await Task.Run(() =>
        {
            var saved = Context.SteamArts.Of(card.Kind);
            return (saved, (saved?.Layers ?? []).Select(l => DesignPictures.Read(Context.SteamArts, saved!, l.File, Context.Log)).ToList());
        });
        var editor = new SteamArtEditor(card.Kind);
        var textSize = TextSizeOf(card.Kind);
        var layers = (design?.Layers ?? []).Zip(pictures, (l, p) => DesignPictures.Ready(l, p, textSize)).OfType<EditorLayer>().ToList();
        _stored.Clear();
        _stored.UnionWith((design?.Layers ?? []).Select(l => l.File).OfType<string>());
        editor.Open(new SteamArtState(design?.Color ?? SteamArtState.Empty.Color, layers, null));
        _editor = editor;
        Note = null;
        Soon = Now;
        Editing = card;
        Tools = new LayerTools(editor, new LayerHost(Context, Dialogs, "steam", "Aquí no se mueve: usamos un cuadro de tu animación.", () => true, RunAsync, text => Status = text, d => IsDownloadingModel = d))
        {
            MostSide = card.Kind is SteamArtKind.Hero ? SteamArtPainter.SizeOf(card.Kind).Width : PictureFiles.MaxEdge,
            TextSize = textSize,
            HasFits = true,
            WarnsTiny = false,
            DropMark = () => State.ShowMark = false,
        };
        editor.Changed += (_, _) => Show(editor);
        Show(editor);
    });

    /// <summary>Letters are drawn at about the size they will have: the background is very big.</summary>
    private static double TextSizeOf(SteamArtKind kind) => kind is SteamArtKind.Hero or SteamArtKind.Logo ? 300 : 160;

    private void Show(SteamArtEditor editor)
    {
        if (!ReferenceEquals(editor, _editor))
        {
            return;
        }

        _isShowing = true;
        Backdrop.Rgb = editor.State.Color;
        _isShowing = false;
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
            while (_painted != _wanted && _editor is { } editor && Editing is { } card)
            {
                var (version, state, kind) = (_wanted, editor.State, card.Kind);
                var mark = SteamArtPainter.IsEmpty(state) || kind is SteamArtKind.Logo ? null : State.Mark;
                var (canvas, shown, blurry, solid) = await Task.Run(() =>
                {
                    var image = SteamArtPainter.Preview(state, kind, CanvasTall, mark);
                    var seen = kind is SteamArtKind.Logo ? SteamArtPainter.Trimmed(image) : image;
                    return (WicImageLoader.ToBitmap(kind is SteamArtKind.Logo ? ImageOps.Over(Squares(image.Width, image.Height), image) : image), WicImageLoader.ToBitmap(seen), SteamArtPainter.IsBlurry(state, kind), kind is SteamArtKind.Logo && SteamArtPainter.IsSolid(state));
                });
                _painted = version;
                if (!ReferenceEquals(editor, _editor) || Tools is null)
                {
                    continue;
                }

                Tools.Picture = canvas;
                Tools.HasMark = mark is not null;
                Soon = SteamArtPainter.IsEmpty(state) ? Now : Now.With(kind, shown);
                Note = solid ? "Tu logo lleva su fondo: tapará un cuadro de la imagen grande. «Quitar fondo» deja solo la figura."
                    : blurry ? $"Tu imagen es pequeña para este lugar: puede verse borrosa. Lo ideal es {card.Size.Split(',')[0]}." : null;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OutOfMemoryException)
        {
            Context.Log.Error("steam", "Pintar la imagen", ex);
        }
        finally
        {
            _isPainting = false;
        }
    }

    /// <summary>The usual squares behind what has no background.</summary>
    private static RgbaImage Squares(int width, int height)
    {
        var image = new RgbaImage(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var tone = (byte)(((x / 16) + (y / 16)) % 2 == 0 ? 34 : 46);
                image.Set(x, y, tone, tone, (byte)(tone + 10), 255);
            }
        }

        return image;
    }

    /// <summary>«Lugares»: one of the drawings of EITOX as the picture.</summary>
    [RelayCommand]
    private Task PutPlace(LivingScene? scene) => scene is null || _editor is not { } editor || Editing is not { } card ? Task.CompletedTask : RunAsync("Poniendo el dibujo", async () =>
    {
        var (width, height) = SteamArtPainter.SizeOf(card.Kind);
        var times = (int)Math.Ceiling(Math.Max(width / (double)PixelCanvas.Width, height / (double)PixelCanvas.Height));
        var art = await ScenePicture.StillAsync(scene);
        editor.AddPicture(await Task.Run(() => Enlarged(art, times)), isPixelArt: true);
    });

    /// <summary>Each pixel, a square: as it is drawn on the screen.</summary>
    private static RgbaImage Enlarged(uint[] pixels, int times)
    {
        var image = new RgbaImage(PixelCanvas.Width * times, PixelCanvas.Height * times);
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var c = pixels[(y / times * PixelCanvas.Width) + (x / times)];
                image.Set(x, y, (byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
            }
        }

        return image;
    }

    /// <summary>«Volver»: asks about what is not saved.</summary>
    [RelayCommand]
    private Task Leave()
    {
        if (_editor is { IsDirty: true } editor && !SteamArtPainter.IsEmpty(editor.State))
        {
            switch (Dialogs.Choose("No la has usado en Steam", "¿Guardas lo que hiciste para seguir otro día?", "Guardar", "No guardar"))
            {
                case null:
                    return Task.CompletedTask;
                case true:
                    return RunAsync("Guardando", async () =>
                    {
                        await StoreAsync();
                        Close();
                        Status = "✓ Guardada. La encuentras otra vez en «Cambiar».";
                    });
            }
        }

        Close();
        return Task.CompletedTask;
    }

    private void Close()
    {
        _editor = null;
        Editing = null;
        Tools = null;
    }

    [RelayCommand]
    private Task Use() => RunAsync("Poniendo tu imagen en Steam", async () =>
    {
        if (_editor is not { } editor || Editing is not { } card)
        {
            return;
        }

        if (SteamArtPainter.IsEmpty(editor.State))
        {
            Status = "Primero pon una imagen o un texto.";
            return;
        }

        if ((await Task.Run(Context.SteamArt.Read))?.Of(card.Kind) is { Owner: SteamArtOwner.Player }
            && !Dialogs.Confirm("Ya tienes una imagen tuya en Steam", $"{card.Name}: ¿la cambias por esta?\n\nLa tuya no se pierde: con «Original» puedes volver a ella.", confirmText: "Cambiarla"))
        {
            return;
        }

        var png = await StoreAsync();
        await Task.Run(() => Context.SteamArt.Put(card.Kind, png));
        Remember();
        Close();
        await RefreshAsync();
        ResultSound = UiSound.Success;
        Status = $"✓ {card.Name}: tu imagen ya está en tu Steam. {Next()}";
    });

    /// <summary>Keeps the design, to go on with it another day.</summary>
    /// <returns>The finished picture.</returns>
    private async Task<byte[]> StoreAsync()
    {
        var (editor, card) = (_editor!, Editing!);
        var (state, mark) = (editor.State, State.Mark);
        var design = new SteamArtDesign { Id = SteamArtStore.IdOf(card.Kind), Name = card.Name, Color = state.Color, Layers = [.. state.Layers.Select(l => l.Design)] };
        var png = await Task.Run(() =>
        {
            var finished = SteamArtPainter.Finish(state, card.Kind, mark);
            var bytes = PictureFiles.ToPng(finished);
            Context.SteamArts.Save(design, DesignPictures.New(state.Layers.Select(l => (l.Design.File, (RgbaImage?)l.Source)), _stored), bytes, PictureFiles.ToPng(ImageOps.Fit(finished, 256, 256, FitMode.Contain)));
            return bytes;
        });
        _stored.Clear();
        _stored.UnionWith(design.Files.OfType<string>());
        editor.MarkSaved();
        return png;
    }
}
