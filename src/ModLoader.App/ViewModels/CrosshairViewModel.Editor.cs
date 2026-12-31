using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.App.Infrastructure.Scenes;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services.Crosshair;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>A shape of «Formas».</summary>
public sealed partial class CrosshairCard(CrosshairShape shape, BitmapSource thumb, Action<CrosshairShape> use) : ObservableObject
{
    public string Name => Lang.T(Shape.Name);
    public CrosshairShape Shape { get; } = shape;
    public BitmapSource Thumb { get; } = thumb;

    [ObservableProperty]
    private bool _isChosen;

    [RelayCommand]
    private void Choose() => use(Shape);
}

/// <summary>A piece of the list, the one on top first.</summary>
public sealed record CrosshairPieceRow(string Id, string Name, BitmapSource Thumb, bool IsSelected, bool CanMoveUp, bool CanMoveDown);

/// <summary>The editor of «Mira». What each thing does is in <see cref="CrosshairEditor"/>.</summary>
public sealed partial class CrosshairViewModel
{
    /// <summary>Side of the board of the pieces, in its own units.</summary>
    public const double BoardSize = 256;

    private readonly CrosshairEditor _editor = new();

    /// <summary>The controls are being moved by what was undone or opened: they do not write back.</summary>
    private bool _isShowing;

    private Dial _size = null!, _thickness = null!, _outline = null!, _opacity = null!;
    private Dial _pieceSize = null!, _pieceThickness = null!, _pieceGap = null!, _pieceArms = null!, _pieceTurn = null!;

    private static readonly (PieceKind Kind, string Name)[] Kinds =
    [
        (PieceKind.Cross, Lang.T("Cruz")), (PieceKind.Line, Lang.T("Línea")), (PieceKind.Dot, Lang.T("Punto")), (PieceKind.Circle, Lang.T("Círculo")), (PieceKind.Square, Lang.T("Cuadro")), (PieceKind.Arrow, Lang.T("Flecha")),
        (PieceKind.Heart, Lang.T("Corazón")), (PieceKind.Star, Lang.T("Estrella")),
    ];

    private void SetUpEditor()
    {
        _size = new Dial(Lang.T("Tamaño"), CrosshairEditor.SmallestSize, CrosshairEditor.LargestSize, string.Empty, v => _editor.SetSize(v));
        _thickness = new Dial(Lang.T("Grosor"), 1, CrosshairEditor.ThickestLine, string.Empty, v => _editor.SetThickness(v));
        _outline = new Dial(Lang.T("Borde negro"), 0, CrosshairEditor.WidestOutline, string.Empty, _editor.SetOutline);
        _opacity = new Dial(Lang.T("Intensidad"), CrosshairEditor.FaintestOpacity, 100, " %", _editor.SetOpacity);
        _pieceSize = new Dial(Lang.T("Tamaño"), 2, CrosshairEditor.LargestSize, string.Empty, v => _editor.Change("size", p => p with { Size = v }));
        _pieceThickness = new Dial(Lang.T("Grosor"), 1, CrosshairEditor.ThickestLine, string.Empty, v => _editor.Change("thickness", p => p with { Thickness = v }));
        _pieceGap = new Dial(Lang.T("Separación"), 0, CrosshairEditor.WidestGap, string.Empty, v => _editor.Change("gap", p => p with { Gap = v }));
        _pieceArms = new Dial(Lang.T("Líneas"), 1, 4, string.Empty, v => _editor.Change("arms", p => p with { Arms = v }));
        _pieceTurn = new Dial(Lang.T("Giro"), -180, 180, "°", v => _editor.Change("turn", p => p with { Turn = v }));
        Color = new ColorChoice(CrosshairLook.FirstColor, Swatch.Black, () =>
        {
            if (!_isShowing)
            {
                _editor.SetColor(Color!.Rgb);
            }
        });
        Cards = [.. CrosshairShape.All.Select(s => new CrosshairCard(s, ThumbOf(s.In(CrosshairLook.FirstColor), 52), Use))];
        Additions = [.. Kinds.Select(k => new QuickTouch(k.Name, Lang.F($"Agrega: {k.Name.ToLowerInvariant()}"), ThumbOf([CrosshairPiece.New(k.Kind, CrosshairLook.FirstColor)], 40), () => _editor.Add(k.Kind)))];
        _editor.Open(Start());
        _editor.Changed += (_, _) => Show();
        Show();
    }

    private static BitmapSource ThumbOf(IReadOnlyList<CrosshairPiece> pieces, double span) =>
        WicImageLoader.ToBitmap(CrosshairPainter.Paint(new CrosshairLook { Pieces = pieces, Outline = 0 }, new Dictionary<string, RgbaImage>(), 96, span));

    // ---------- What the controls show ----------

    public IReadOnlyList<CrosshairCard> Cards { get; private set; } = [];

    /// <summary>«Agregar» of «Piezas».</summary>
    public IReadOnlyList<QuickTouch> Additions { get; private set; } = [];

    public ColorChoice Color { get; private set; } = null!;

    /// <summary>Of the selected piece in «Piezas» or, if there is none, of the whole crosshair.</summary>
    [ObservableProperty]
    private IReadOnlyList<Dial> _dials = [];

    public ObservableCollection<CrosshairPieceRow> Pieces { get; } = [];

    private bool IsOfAPiece => IsPieces && _editor.State.Selected is not null;

    public string DialsTitle => IsOfAPiece ? NameOf(_editor.State.Selected!) : Lang.T("Color y tamaño");
    public bool HasSelection => IsOfAPiece;
    public bool CanAdd => !_editor.IsFull;

    /// <summary>A picture has its own colours.</summary>
    public bool HasColor => IsOfAPiece ? _editor.State.Selected!.Kind is not PieceKind.Picture : _editor.State.Look.Pieces.Any(p => p.Kind is not PieceKind.Picture);

    /// <summary>The one the tools of «Tu imagen» work with.</summary>
    private CrosshairPiece? Picture => _editor.State.Selected is { Kind: PieceKind.Picture } one ? one : _editor.State.Look.Pieces.FirstOrDefault(p => p.Kind is PieceKind.Picture);

    public bool HasPicture => Picture is not null;

    /// <summary>What the player should know of how it looks, at most one thing.</summary>
    public string? LookNote => IsLocked ? null
        : _editor.State.Look.Pieces.Count == 0 ? Lang.T("Tu mira está vacía: agrega una pieza o elige una forma.")
        : _editor.Size > 90 ? Lang.T("Es muy grande: puede taparte a quien le apuntas.")
        : _editor.State.Look.Opacity < 40 ? Lang.T("Casi no se ve: súbele la intensidad.")
        : _editor.Size < 5 ? Lang.T("Es muy pequeña: quizá no la veas.")
        : null;

    private static string NameOf(CrosshairPiece piece) => piece.Kind is PieceKind.Picture ? Lang.T("Imagen") : Kinds.First(k => k.Kind == piece.Kind).Name;

    private void Show()
    {
        _isShowing = true;
        try
        {
            var (state, look) = (_editor.State, _editor.State.Look);
            _size.Show((int)Math.Round(_editor.Size));
            _thickness.Show((int)Math.Round(_editor.Thickness ?? 1));
            _outline.Show(look.Outline);
            _opacity.Show(look.Opacity);
            Color.Rgb = _editor.Color;
            if (IsOfAPiece && state.Selected is { } piece)
            {
                _pieceSize.Show((int)Math.Round(piece.Size));
                _pieceThickness.Show((int)Math.Round(piece.Thickness));
                _pieceGap.Show((int)Math.Round(piece.Gap));
                _pieceArms.Show(piece.Arms);
                _pieceTurn.Show(piece.Turn);
            }

            List<Dial> dials = IsOfAPiece ? DialsOf(state.Selected!) : [_size, .. _editor.Thickness is null ? (Dial[])[] : [_thickness], _outline, _opacity];
            if (!dials.SequenceEqual(Dials))
            {
                Dials = dials;
            }

            foreach (var card in Cards)
            {
                card.IsChosen = IsEditing && IsLike(card.Shape, look.Pieces);
            }
        }
        finally
        {
            _isShowing = false;
        }

        if (!_isMoving)
        {
            ShowPieces();
            BoardSpan = SpanFor(_editor.State);
        }

        OnPropertyChanged(string.Empty); // every place and every switch depends on the same state
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
        SaveAndUseCommand.NotifyCanExecuteChanged();
        ShowPlace();
        Repaint();
    }

    private List<Dial> DialsOf(CrosshairPiece piece) => piece.Kind switch
    {
        PieceKind.Dot => [_pieceSize],
        PieceKind.Cross => [_pieceSize, _pieceThickness, _pieceGap, _pieceArms, _pieceTurn],
        PieceKind.Heart or PieceKind.Star or PieceKind.Picture => [_pieceSize, _pieceTurn],
        _ => [_pieceSize, _pieceThickness, _pieceGap, _pieceTurn],
    };

    /// <summary>The same pieces in the same place, whatever their size and colour: that card is the lit one.</summary>
    private static bool IsLike(CrosshairShape shape, IReadOnlyList<CrosshairPiece> pieces) => shape.Pieces.Count == pieces.Count
        && shape.Pieces.Zip(pieces).All(p => (p.First.Kind, p.First.Arms, p.First.Turn, p.First.Gap > 0) == (p.Second.Kind, p.Second.Arms, p.Second.Turn, p.Second.Gap > 0) && Math.Abs(p.Second.X) + Math.Abs(p.Second.Y) < 0.5);

    private void ShowPieces()
    {
        var state = _editor.State;
        var pieces = state.Look.Pieces;
        List<CrosshairPieceRow> rows = [.. pieces.Select((p, i) =>
        {
            var area = state.AreaOf(p with { X = 0, Y = 0 });
            var known = Pieces.FirstOrDefault(r => r.Id == p.Id && _drawn.GetValueOrDefault(p.Id) == (p with { X = 0, Y = 0 }))?.Thumb;
            _drawn[p.Id] = p with { X = 0, Y = 0 };
            return new CrosshairPieceRow(p.Id, NameOf(p), known ?? WicImageLoader.ToBitmap(CrosshairPainter.Paint(new CrosshairLook { Pieces = [p with { X = 0, Y = 0 }], Outline = 0 }, state.Pictures, 48, Math.Max(12, area.Reach * 2.3))),
                IsPieces && p.Id == state.SelectedId, i < pieces.Count - 1, i > 0);
        }).Reverse()];
        if (!rows.SequenceEqual(Pieces))
        {
            Pieces.Clear();
            rows.ForEach(Pieces.Add);
        }
    }

    /// <summary>How each piece was when its little picture was made.</summary>
    private readonly Dictionary<string, CrosshairPiece> _drawn = [];

    // ---------- How it is seen ----------

    /// <summary>A pixel of a screen of 1080 lines, on the one of this PC: the preview is as big as in the game.</summary>
    private static double Real => SystemParameters.PrimaryScreenHeight / CrosshairPainter.ScreenLines;

    [ObservableProperty]
    private BitmapSource? _sight;

    [ObservableProperty]
    private double _sightWidth;

    [ObservableProperty]
    private double _sightHeight;

    [ObservableProperty]
    private BitmapSource? _board;

    /// <summary>«De día»: a crosshair that is seen well at night can be lost in the light.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Scene), nameof(IsNight))]
    private bool _isDay;

    public bool IsNight
    {
        get => !IsDay;
        set => IsDay = !value;
    }

    public LivingScene Scene => LivingScenes.Get(IsDay ? "the_parish" : "no_mercy");

    public TargetGuest Target { get; } = new();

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
            while (_painted != _wanted)
            {
                var version = _wanted;
                var (state, locked, isLocked, span) = (_editor.State, _lockedPicture, IsLocked, IsPieces ? BoardSpan : 0);
                var (sight, width, height, board) = await Task.Run(() =>
                {
                    var table = span > 0 ? WicImageLoader.ToBitmap(CrosshairPainter.Paint(state.Look, state.Pictures, 512, span)) : null;
                    if (isLocked)
                    {
                        return (locked is { } own ? WicImageLoader.ToBitmap(own.Image) : null, locked?.Width ?? 0, locked?.Height ?? 0, table);
                    }

                    var (image, side) = CrosshairPainter.ForGame(state.Look, state.Pictures);
                    var pixels = CrosshairPainter.SpanOf(side);
                    return (WicImageLoader.ToBitmap(image), pixels, pixels, table);
                });
                _painted = version;
                (Sight, SightWidth, SightHeight, Board) = (sight, width * Real, height * Real, board ?? Board);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OutOfMemoryException)
        {
            Context.Log.Error("mira", "Pintar la mira", ex);
        }
        finally
        {
            _isPainting = false;
        }
    }

    // ---------- The board of «Piezas» ----------

    /// <summary>What the board covers of the screen, in its pixels: closer for a small crosshair.</summary>
    [ObservableProperty]
    private double _boardSpan = 64;

    private static double SpanFor(CrosshairState state) => new[] { 32.0, 64, 128 }.FirstOrDefault(s => s >= (state.Area.Reach + state.Look.Outline) * 2.3, 256);

    private double OnBoard(double pixels) => (pixels * BoardSize / BoardSpan) + (BoardSize / 2);

    private Area? SelectedArea => IsOfAPiece ? _editor.State.AreaOf(_editor.State.Selected!) : null;

    public double SelLeft => SelectedArea is { } a ? OnBoard(a.Left) - 3 : 0;
    public double SelTop => SelectedArea is { } a ? OnBoard(a.Top) - 3 : 0;
    public double SelWidth => SelectedArea is { } a ? (a.Width * BoardSize / BoardSpan) + 6 : 0;
    public double SelHeight => SelectedArea is { } a ? (a.Height * BoardSize / BoardSpan) + 6 : 0;
    public bool IsOnMiddleX => _editor.IsOnMiddleX;
    public bool IsOnMiddleY => _editor.IsOnMiddleY;

    private bool _isMoving;

    /// <summary>Selects what is under the pointer; false when there is nothing.</summary>
    public bool SelectAt(Point at)
    {
        var scale = BoardSpan / BoardSize;
        var piece = _editor.PieceAt((at.X - (BoardSize / 2)) * scale, (at.Y - (BoardSize / 2)) * scale, 5 * scale);
        _editor.Select(piece?.Id);
        return piece is not null;
    }

    public void BeginMove()
    {
        _isMoving = true;
        _editor.BeginMove();
    }

    public void MoveBy(double x, double y, bool snap)
    {
        var scale = BoardSpan / BoardSize;
        _editor.MoveBy(x * scale, y * scale, snap ? 6 * scale : 0);
    }

    public void EndMove()
    {
        _isMoving = false;
        _editor.EndMove();
        Show();
    }

    public void Nudge(int x, int y) => _editor.Nudge(x, y);

    /// <summary>The wheel: the selected piece or, without one, all of it.</summary>
    public void Zoom(bool bigger)
    {
        var by = bigger ? 1.1 : 1 / 1.1;
        if (IsOfAPiece)
        {
            _editor.Change("size", p => p with { Size = Math.Max(2, p.Size * by), Gap = p.Gap * by });
        }
        else
        {
            _editor.SetSize(_editor.Size * by);
        }
    }

    // ---------- Tools ----------

    private void Use(CrosshairShape shape)
    {
        _editor.Use(shape);
        StartOver(Lang.T(shape.Name));
    }

    /// <summary>With another shape or picture it is another crosshair: the one that was saved stays in the list as it was.</summary>
    private void StartOver(string name)
    {
        if (_design is not null)
        {
            Mark(null);
            _design = null;
            _stored.Clear();
        }
        else if (DesignName.Trim() != _suggested)
        {
            return;
        }

        DesignName = _suggested = name;
    }

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => _editor.Undo();

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => _editor.Redo();

    private bool CanUndo => IsEditing && _editor.CanUndo;
    private bool CanRedo => IsEditing && _editor.CanRedo;

    [RelayCommand]
    private void SelectPiece(CrosshairPieceRow row) => _editor.Select(row.IsSelected ? null : row.Id);

    /// <summary>«Toda la mira»: the controls are for all of it.</summary>
    [RelayCommand]
    private void SelectAll() => _editor.Select(null);

    [RelayCommand]
    private void PieceUp(CrosshairPieceRow row) => _editor.Reorder(row.Id, 1);

    [RelayCommand]
    private void PieceDown(CrosshairPieceRow row) => _editor.Reorder(row.Id, -1);

    [RelayCommand]
    private void DeletePiece(CrosshairPieceRow? row)
    {
        if (IsEditing && (row?.Id ?? _editor.State.SelectedId) is { } id)
        {
            _editor.Remove(id);
        }
    }

    [RelayCommand]
    private void Centre() => _editor.Change(string.Empty, p => p with { X = 0, Y = 0 });

    // ---------- Pictures ----------

    private static string NewPictureFile() => $"imagen-{CrosshairPiece.NewId()}.png";

    /// <summary>«Tu imagen»: the crosshair is the picture. In «Piezas» it is one more piece.</summary>
    [RelayCommand]
    private Task PickImage() => Dialogs.OpenFile(PictureFiles.Filter) is { } file ? LoadFile(file) : Task.CompletedTask;

    [RelayCommand]
    private Task LoadFile(string file) => IsLocked ? Task.CompletedTask : RunAsync("Cargando la imagen", async () =>
    {
        if (!PictureFiles.IsSupported(file))
        {
            throw new ModLoaderException(ErrorCode.Unsupported, "Ese archivo no sirve. Usa PNG, JPG, GIF, BMP o WEBP.");
        }

        var frames = (VideoFrameLoader.IsVideo(file) ? await VideoFrameLoader.LoadAsync(file, 2, 5, 512) : await Task.Run(() => PictureFiles.Decode(file, 24))).Frames;
        Put(frames[frames.Count / 2]);
        if (frames.Count > 1)
        {
            Status = Lang.T("La mira no se mueve: usamos un cuadro de tu animación.");
        }
    });

    private void Put(RgbaImage picture)
    {
        // What is around the drawing would make it smaller than what it says.
        picture = ImageOps.TrimTransparent([picture])[0];
        if (IsPieces)
        {
            if (_editor.IsFull)
            {
                Status = Lang.F($"Caben {CrosshairLook.MostPieces} piezas: quita una para agregar otra.");
                return;
            }

            _editor.Add(NewPictureFile(), picture);
        }
        else
        {
            _editor.Use(NewPictureFile(), picture);
            StartOver(Lang.T("Mi imagen"));
            Tab = CrosshairTab.Picture;
        }

        if (!HasTransparency(picture))
        {
            Status = Lang.T("Tu imagen tiene fondo: con «Sin fondo» queda solo la figura.");
        }
    }

    private static bool HasTransparency(RgbaImage image) => Enumerable.Range(0, image.Width * image.Height).Any(i => image.Pixels[(i * 4) + 3] < 128);

    [RelayCommand]
    private void Paste()
    {
        if (IsLocked)
        {
            return;
        }

        try
        {
            if (Clipboard.ContainsFileDropList() && Clipboard.GetFileDropList().Cast<string>().FirstOrDefault(PictureFiles.IsSupported) is { } file)
            {
                _ = LoadFile(file);
                return;
            }

            if (PictureFiles.FromClipboard() is { } image)
            {
                Put(PictureFiles.LimitSize([image])[0]);
                return;
            }
        }
        catch (Exception ex) when (ex is ModLoaderException or FormatException or NotSupportedException or ArgumentException)
        {
            Context.Log.Error("mira", "Pegar imagen", ex);
            Dialogs.ShowError(Lang.T("Pegar imagen"), ex is ModLoaderException ? Lang.Show(ex.Message) : Lang.F($"No se pudo pegar la imagen ({ex.Message})."));
            return;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException or InvalidOperationException)
        {
            // The clipboard is busy with another program: nothing to paste this time.
        }

        Status = Lang.T("No has copiado ninguna imagen.");
    }

    /// <summary>The model is being downloaded: the window shows «Cancelar».</summary>
    [ObservableProperty]
    private bool _isDownloadingModel;

    [RelayCommand]
    private static void CancelModelDownload() => SubjectModel.CancelDownload();

    [RelayCommand]
    private Task RemoveBackground() => RunAsync("Quitando el fondo", async () =>
    {
        if (Picture is not { File: { } file } piece || !_editor.State.Pictures.TryGetValue(file, out var picture))
        {
            return;
        }

        var segmenter = await SubjectModel.EnsureAsync(Context.Paths, Dialogs, s => Status = s, d => IsDownloadingModel = d);
        var clean = await Task.Run(() => BackgroundRemover.Remove([picture], segmenter is null ? null : segmenter.Mask)[0]);
        if (await Task.Run(() => Enumerable.Range(0, clean.Width * clean.Height).Count(i => clean.Pixels[(i * 4) + 3] > 32)) < clean.Width * clean.Height * 0.005)
        {
            Status = Lang.T("No pudimos quitar el fondo sin dañar la imagen. Prueba con una de fondo liso.");
            return;
        }

        _editor.ChangePicture(piece.Id, NewPictureFile(), ImageOps.TrimTransparent([clean])[0]);
        Status = Lang.T("Fondo quitado. «Deshacer» lo devuelve.");
    });

    [RelayCommand]
    private void TurnPicture()
    {
        if (Picture is { } piece)
        {
            var selected = _editor.State.SelectedId;
            _editor.Select(piece.Id);
            _editor.Change(string.Empty, p => p with { Turn = p.Turn >= 90 ? p.Turn - 270 : p.Turn + 90 });
            _editor.Select(selected);
        }
    }
}
