using ModLoader.Services.OwnMods;
using ModLoader.Sprays;

namespace ModLoader.Services.Crosshair;

/// <summary>Everything there is on the canvas at a moment; it is never changed, a new one is made.</summary>
/// <param name="Pictures">The ones of the pieces, by their file.</param>
public sealed record CrosshairState(CrosshairLook Look, IReadOnlyDictionary<string, RgbaImage> Pictures, string? SelectedId)
{
    public static readonly CrosshairState Empty = new(new CrosshairLook(), new Dictionary<string, RgbaImage>(), null);

    public CrosshairPiece? Selected => Look.Pieces.FirstOrDefault(p => p.Id == SelectedId);
    public Area Area => CrosshairPainter.AreaOf(Look.Pieces, Pictures);
    public Area AreaOf(CrosshairPiece piece) => CrosshairPainter.AreaOf(piece, piece.File is { } file ? Pictures.GetValueOrDefault(file) : null);
}

/// <summary>The editor of «Mira»: ready-made shapes, pieces and a picture, over the same drawing. What can be seen of it is in the page.</summary>
public sealed class CrosshairEditor
{
    public const int SmallestSize = 4, LargestSize = 160, ThickestLine = 20, WidestGap = 40, WidestOutline = 6, FaintestOpacity = 20;

    private readonly History<CrosshairState> _history = new();
    private CrosshairLook _saved = new();
    private CrosshairState? _beforeMove;
    private int _color = CrosshairLook.FirstColor;

    public event EventHandler? Changed;

    public CrosshairState State { get; private set; } = CrosshairState.Empty;

    public bool CanUndo => _history.CanUndo;
    public bool CanRedo => _history.CanRedo;
    public bool IsDirty => !State.Look.IsLike(_saved);
    public bool IsFull => State.Look.Pieces.Count >= CrosshairLook.MostPieces;

    /// <summary>While it is moved, the piece is stuck to the middle in this direction.</summary>
    public bool IsOnMiddleX { get; private set; }

    public bool IsOnMiddleY { get; private set; }

    /// <summary>The colour of what is selected or, if nothing is, of the first piece that has one: the next one has it too.</summary>
    public int Color => (State.Selected is { Kind: not PieceKind.Picture } one ? one : State.Look.Pieces.FirstOrDefault(p => p.Kind is not PieceKind.Picture))?.Color ?? _color;

    /// <summary>The whole crosshair from end to end, in pixels.</summary>
    public double Size => State.Area is var a ? Math.Max(a.Width, a.Height) : 0;

    /// <summary>Of its lines; null when it has none.</summary>
    public double? Thickness => State.Look.Pieces.FirstOrDefault(HasLines)?.Thickness;

    public static bool HasLines(CrosshairPiece piece)
    {
        ArgumentNullException.ThrowIfNull(piece);
        return piece.Kind is PieceKind.Cross or PieceKind.Line or PieceKind.Square or PieceKind.Circle or PieceKind.Arrow;
    }

    // ---------- Opening, undoing ----------

    /// <summary>Opens a crosshair: there is nothing to undo nor to save.</summary>
    public void Open(CrosshairState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        (State, _saved, _beforeMove, IsOnMiddleX, IsOnMiddleY) = (state, state.Look, null, false, false);
        _history.Clear();
        Notify();
    }

    public void MarkSaved()
    {
        _saved = State.Look;
        Notify();
    }

    public void Undo()
    {
        EndMove();
        if (_history.TryUndo(State, out var before))
        {
            State = before;
            Notify();
        }
    }

    public void Redo()
    {
        EndMove();
        if (_history.TryRedo(State, out var next))
        {
            State = next;
            Notify();
        }
    }

    // ---------- Whole crosshairs ----------

    /// <summary>A shape in the place of what there was. Its colour, its edge and how much it is seen stay.</summary>
    public void Use(CrosshairShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        Set(State with { Look = State.Look with { Pieces = shape.In(Color) }, SelectedId = null });
    }

    /// <summary>A picture alone, in the place of what there was.</summary>
    public void Use(string file, RgbaImage picture) =>
        Set(WithPicture(file, picture) with { Look = State.Look with { Pieces = [CrosshairPiece.New(PieceKind.Picture, Color) with { File = file }] }, SelectedId = null });

    // ---------- Pieces ----------

    public void Add(PieceKind kind) => Add(State, CrosshairPiece.New(kind, Color));

    public void Add(string file, RgbaImage picture) => Add(WithPicture(file, picture), CrosshairPiece.New(PieceKind.Picture, Color) with { File = file });

    private void Add(CrosshairState state, CrosshairPiece piece)
    {
        if (!IsFull)
        {
            Set(state with { Look = state.Look with { Pieces = [.. state.Look.Pieces, piece] }, SelectedId = piece.Id });
        }
    }

    /// <summary>The picture of a piece is another one now (without its background, for example).</summary>
    public void ChangePicture(string id, string file, RgbaImage picture)
    {
        if (State.Look.Pieces.Any(p => p.Id == id))
        {
            Set(With(WithPicture(file, picture), id, p => p with { File = file }));
        }
    }

    private CrosshairState WithPicture(string file, RgbaImage picture) => State with { Pictures = new Dictionary<string, RgbaImage>(State.Pictures) { [file] = picture } };

    public void Remove(string id) => Set(State with { Look = State.Look with { Pieces = [.. State.Look.Pieces.Where(p => p.Id != id)] }, SelectedId = State.SelectedId == id ? null : State.SelectedId });

    /// <param name="steps">1: over the next one; −1: under the one before.</param>
    public void Reorder(string id, int steps)
    {
        var pieces = State.Look.Pieces.ToList();
        var from = pieces.FindIndex(p => p.Id == id);
        if (from >= 0 && from + steps >= 0 && from + steps < pieces.Count)
        {
            var piece = pieces[from];
            pieces.RemoveAt(from);
            pieces.Insert(from + steps, piece);
            Set(State with { Look = State.Look with { Pieces = pieces } });
        }
    }

    public void Select(string? id)
    {
        if (id != State.SelectedId)
        {
            EndMove();
            _history.Pause();
            State = State with { SelectedId = id };
            Notify();
        }
    }

    /// <summary>The piece under a point, the one on top first; a thin one can be caught from a little farther.</summary>
    public CrosshairPiece? PieceAt(double x, double y, double near)
    {
        return State.Look.Pieces.Reverse().FirstOrDefault(p => State.AreaOf(p) is var a && x >= a.Left - near && x <= a.Right + near && y >= a.Top - near && y <= a.Bottom + near);
    }

    /// <summary>Changes the selected piece. Changes in a row of the same <paramref name="kind"/> are undone together; empty, each one by itself.</summary>
    public void Change(string kind, Func<CrosshairPiece, CrosshairPiece> change)
    {
        if (State.SelectedId is { } id && State.Selected is not null)
        {
            Set(With(State, id, change), kind.Length == 0 ? kind : $"{id} {kind}");
        }
    }

    private static CrosshairState With(CrosshairState state, string id, Func<CrosshairPiece, CrosshairPiece> change) =>
        state with { Look = state.Look with { Pieces = [.. state.Look.Pieces.Select(p => p.Id == id ? Fit(state, change(p)) : p)] } };

    // ---------- All of it ----------

    /// <summary>Of the selected piece or, if there is none, of all of them. Pictures keep theirs.</summary>
    public void SetColor(int color)
    {
        _color = color;
        Set(State with { Look = State.Look with { Pieces = [.. State.Look.Pieces.Select(p => State.Selected is null || p.Id == State.SelectedId ? p with { Color = color } : p)] } }, "color");
    }

    /// <summary>All of it bigger or smaller, around the middle; the lines are as thick as they were.</summary>
    /// <param name="size">In pixels, from end to end.</param>
    public void SetSize(double size)
    {
        if (Size > 0)
        {
            var by = Math.Clamp(size, SmallestSize, LargestSize) / Size;
            Set(State with { Look = State.Look with { Pieces = [.. State.Look.Pieces.Select(p => Fit(State, p with { Size = p.Size * by, Gap = p.Gap * by, X = p.X * by, Y = p.Y * by }))] } }, "size");
        }
    }

    public void SetThickness(double thickness) =>
        Set(State with { Look = State.Look with { Pieces = [.. State.Look.Pieces.Select(p => HasLines(p) ? p with { Thickness = Math.Clamp(thickness, 1, ThickestLine) } : p)] } }, "thickness");

    public void SetOutline(int pixels) => Set(State with { Look = State.Look with { Outline = Math.Clamp(pixels, 0, WidestOutline) } }, "outline");

    public void SetOpacity(int percent) => Set(State with { Look = State.Look with { Opacity = Math.Clamp(percent, FaintestOpacity, 100) } }, "opacity");

    // ---------- Moving ----------

    /// <summary>From here on, <see cref="MoveBy"/> counts from where the selected piece is now.</summary>
    public void BeginMove()
    {
        EndMove();
        _beforeMove = State.Selected is null ? null : State;
    }

    /// <param name="near">How close to the middle it sticks to it; 0, never.</param>
    public void MoveBy(double x, double y, double near)
    {
        if (_beforeMove is not { SelectedId: { } id } before)
        {
            return;
        }

        State = With(before, id, p =>
        {
            (x, y) = (p.X + x, p.Y + y);
            (IsOnMiddleX, IsOnMiddleY) = (Math.Abs(x) < near, Math.Abs(y) < near);
            return p with { X = IsOnMiddleX ? 0 : x, Y = IsOnMiddleY ? 0 : y };
        });
        Notify();
    }

    /// <summary>The whole move is undone at once. Without a move under way it does nothing.</summary>
    public void EndMove()
    {
        if (_beforeMove is not { } before)
        {
            return;
        }

        (_beforeMove, IsOnMiddleX, IsOnMiddleY) = (null, false, false);
        if (!before.Look.IsLike(State.Look))
        {
            _history.Remember(before);
        }

        Notify();
    }

    /// <summary>With the arrows of the keyboard.</summary>
    public void Nudge(int x, int y) => Change("nudge", p => p with { X = Math.Round(p.X) + x, Y = Math.Round(p.Y) + y });

    /// <summary>It stays where the game can show it.</summary>
    private static CrosshairPiece Fit(CrosshairState state, CrosshairPiece piece)
    {
        const double most = CrosshairPainter.MostReach;
        piece = piece with
        {
            Size = Math.Clamp(piece.Size, 1, LargestSize),
            Thickness = Math.Clamp(piece.Thickness, 1, ThickestLine),
            Gap = Math.Clamp(piece.Gap, 0, WidestGap),
            Arms = Math.Clamp(piece.Arms, 1, 4),
        };
        var area = state.AreaOf(piece with { X = 0, Y = 0 });
        return piece with
        {
            X = Math.Clamp(piece.X, Math.Min(0, -most - area.Left), Math.Max(0, most - area.Right)),
            Y = Math.Clamp(piece.Y, Math.Min(0, -most - area.Top), Math.Max(0, most - area.Bottom)),
        };
    }

    // ---------- The rest ----------

    private void Set(CrosshairState state, string kind = "")
    {
        EndMove();
        if (state.Look.IsLike(State.Look))
        {
            if (state.SelectedId != State.SelectedId)
            {
                State = state;
                Notify();
            }

            return;
        }

        _history.Remember(State, kind);
        State = state;
        Notify();
    }

    private void Notify() => Changed?.Invoke(this, EventArgs.Empty);
}
