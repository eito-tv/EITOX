using ModLoader.Services.OwnMods;
using ModLoader.Sprays;

namespace ModLoader.Services.Editing;

/// <summary>A place on the canvas, in its pixels (<see cref="LayerEditor.CanvasWidth"/>).</summary>
public readonly record struct Box(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
}

/// <summary>What the player drags of the selection. The corners keep the proportions; the sides stretch it.</summary>
public enum CanvasHandle
{
    TopLeft,
    TopRight,
    BottomRight,
    BottomLeft,
    Top,
    Right,
    Bottom,
    Left,
}

/// <param name="Source">The picture as it came (or as it was cut).</param>
/// <param name="Picture"><paramref name="Source"/> with its changes, as it is painted.</param>
public sealed record EditorLayer(string Id, RgbaImage Source, RgbaImage Picture, DesignLayer Design);

/// <summary>All that can be undone. An editor with more than layers adds the rest.</summary>
/// <param name="Layers">Bottom first.</param>
public record EditorState(IReadOnlyList<EditorLayer> Layers, string? SelectedId);

/// <summary>
/// Pictures, texts and shapes over each other on a canvas («Linterna», «Steam»), with everything that can be undone. It knows
/// nothing of the screen; the places it takes and gives are the ones the player sees.
/// </summary>
/// <param name="start">With nothing on it.</param>
/// <param name="aspect">Width of the canvas for each unit of height.</param>
public class LayerEditor(EditorState start, double aspect = 1)
{
    /// <summary>The canvas is this high; what is saved is in shares of it, also across.</summary>
    public const double CanvasSize = 256;

    /// <summary>What always stays on the canvas of a layer, so it can be caught again.</summary>
    private const double KeepOnCanvas = 24;

    private const double Smallest = 8;

    private readonly History<EditorState> _history = new();

    private EditorState _saved = start;
    private EditorState? _gestureState;
    private Box _gestureBox;
    private Box? _cut;

    public event EventHandler? Changed;

    public EditorState State { get; private set; } = start;

    public double Aspect => aspect;
    public double CanvasWidth => aspect * CanvasSize;

    public bool CanUndo => _history.CanUndo;
    public bool CanRedo => _history.CanRedo;
    public bool IsDirty => !SameDesign(State, _saved);

    /// <summary>The handles cut the picture instead of resizing it.</summary>
    public bool IsCutting { get; set; }

    /// <summary>The guides the selection is stuck to while it moves.</summary>
    public double? GuideX { get; private set; }

    public double? GuideY { get; private set; }

    public EditorLayer? Selected => State.Layers.FirstOrDefault(l => l.Id == State.SelectedId);

    /// <summary>Where the selection is seen; while cutting, what will be left.</summary>
    public Box? SelectedBox => Selected is { } layer ? _cut ?? Seen(layer.Design) : null;

    // ---------- Opening, undoing ----------

    /// <summary>Opens a flashlight: there is nothing to undo nor to save.</summary>
    public void Open(EditorState state)
    {
        State = _saved = state;
        _history.Clear();
        IsCutting = false;
        (_gestureState, _cut, GuideX, GuideY) = (null, null, null, null);
        Notify();
    }

    public void MarkSaved()
    {
        _saved = State;
        Notify();
    }

    public void Undo()
    {
        FinishGesture();
        if (_history.TryUndo(State, out var before))
        {
            Restore(before);
        }
    }

    public void Redo()
    {
        if (_history.TryRedo(State, out var next))
        {
            Restore(next);
        }
    }

    // ---------- Layers ----------

    public void AddPicture(RgbaImage picture, bool isPixelArt = false)
    {
        ArgumentNullException.ThrowIfNull(picture);
        Add(new DesignLayer { File = NewFile(), IsPixelArt = isPixelArt }, picture, FirstPlace(picture));
    }

    /// <summary>A text or a shape, already drawn.</summary>
    public void AddStamp(DesignLayer design, RgbaImage drawn)
    {
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(drawn);
        Add(design, drawn, FirstPlace(drawn));
    }

    /// <summary>Other words or another colour: same place, same height.</summary>
    public void ChangeStamp(DesignLayer design, RgbaImage drawn, string kind = "")
    {
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(drawn);
        if (Selected is not { } layer)
        {
            return;
        }

        var old = layer.Design;
        // Stretched before, stretched after.
        var width = old.Width / layer.Source.Width * layer.Source.Height * drawn.Width / drawn.Height;
        Replace(layer, layer with
        {
            Source = drawn,
            Picture = old.Edits.Apply(drawn),
            Design = old with { Text = design.Text, Shape = design.Shape, Color = design.Color, X = old.X + ((old.Width - width) / 2), Width = width },
        }, kind);
    }

    /// <summary>The picture without its background: another file, because undoing needs the one before.</summary>
    public void ReplaceSource(string id, RgbaImage source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (Find(id) is { } layer)
        {
            Replace(layer, layer with { Source = source, Picture = layer.Design.Edits.Apply(source), Design = layer.Design with { File = NewFile() } });
        }
    }

    /// <summary>Another picture where that one was, as it comes.</summary>
    public void ChangePicture(string id, RgbaImage picture)
    {
        ArgumentNullException.ThrowIfNull(picture);
        if (Find(id) is { } layer)
        {
            var place = FirstPlace(picture);
            Replace(layer, new EditorLayer(id, picture, picture, new DesignLayer { File = NewFile(), Visible = true, X = place.X, Y = place.Y, Width = place.Width, Height = place.Height }));
        }
    }

    /// <summary>Turns, flips or changes the colours of the selection, around its middle.</summary>
    public void Edit(Func<ImageEdits, ImageEdits> change, string kind = "")
    {
        ArgumentNullException.ThrowIfNull(change);
        if (Selected is not { } layer || change(layer.Design.Edits) is var edits && edits == layer.Design.Edits)
        {
            return;
        }

        var design = layer.Design with { Edits = edits };
        if ((edits.Rotation - layer.Design.Edits.Rotation) % 2 != 0)
        {
            design = design with
            {
                X = design.X + ((design.Width - design.Height) / 2),
                Y = design.Y + ((design.Height - design.Width) / 2),
                Width = design.Height,
                Height = design.Width,
            };
        }

        Replace(layer, layer with { Picture = edits.Apply(layer.Source), Design = design }, kind);
    }

    public void Select(string? id)
    {
        IsCutting = false;
        State = State with { SelectedId = id };
        Notify();
    }

    /// <summary>The one on top at that point; false when there is nothing there.</summary>
    public bool SelectAt(double x, double y)
    {
        var hit = State.Layers.LastOrDefault(l => l.Design.Visible && Seen(l.Design) is var b && x >= b.X && x <= b.Right && y >= b.Y && y <= b.Bottom);
        // The selected one can be caught even under another: it is the one with the handles.
        if (Selected is { Design.Visible: true } now && Seen(now.Design) is var s && x >= s.X && x <= s.Right && y >= s.Y && y <= s.Bottom)
        {
            return true;
        }

        if (hit?.Id != State.SelectedId)
        {
            Select(hit?.Id);
        }

        return hit is not null;
    }

    public void ToggleVisible(string id)
    {
        if (Find(id) is { } layer)
        {
            Replace(layer, layer with { Design = layer.Design with { Visible = !layer.Design.Visible } });
        }
    }

    public void MoveLayer(string id, bool up)
    {
        var layers = State.Layers.ToList();
        var from = layers.FindIndex(l => l.Id == id);
        var to = from + (up ? 1 : -1);
        if (from >= 0 && to >= 0 && to < layers.Count)
        {
            (layers[from], layers[to]) = (layers[to], layers[from]);
            Apply(State with { Layers = layers });
        }
    }

    public void Remove(string id)
    {
        if (Find(id) is not null)
        {
            Apply(State with { Layers = [.. State.Layers.Where(l => l.Id != id)], SelectedId = State.SelectedId == id ? null : State.SelectedId });
        }
    }

    /// <summary>The selection where a new one would go.</summary>
    public void Fit()
    {
        if (Selected is { } layer)
        {
            var place = FirstPlace(layer.Picture);
            Replace(layer, layer with { Design = layer.Design with { X = place.X, Y = place.Y, Width = place.Width, Height = place.Height } });
        }
    }

    /// <summary>The selection over the whole canvas: cut where it does not fit, whole or stretched.</summary>
    public void Fit(FitMode mode)
    {
        if (Selected is { } layer)
        {
            var (w, h) = (aspect / layer.Picture.Width, 1.0 / layer.Picture.Height);
            var place = mode is FitMode.Stretch ? new Box(0, 0, aspect, 1) : InTheMiddle(layer.Picture, mode is FitMode.Cover ? Math.Max(w, h) : Math.Min(w, h));
            Replace(layer, layer with { Design = layer.Design with { X = place.X, Y = place.Y, Width = place.Width, Height = place.Height } });
        }
    }

    // ---------- Handles ----------

    public void BeginGesture()
    {
        FinishGesture();
        _gestureState = Selected is null ? null : State;
        _gestureBox = SelectedBox ?? default;
    }

    /// <summary>All that was dragged since <see cref="BeginGesture"/>.</summary>
    public void MoveBy(double dx, double dy, bool snap = true)
    {
        if (_gestureState is null || IsCutting)
        {
            return;
        }

        var (x, y) = (_gestureBox.X + dx, _gestureBox.Y + dy);
        (GuideX, GuideY) = (null, null);
        if (snap)
        {
            (x, GuideX) = CanvasSnap.SnapSpan(x, _gestureBox.Width, CanvasWidth);
            (y, GuideY) = CanvasSnap.SnapSpan(y, _gestureBox.Height, CanvasSize);
        }

        Put(_gestureBox with { X = x, Y = y });
    }

    /// <param name="x">Where the pointer is.</param>
    /// <param name="y">Where the pointer is.</param>
    /// <param name="snap">The edge sticks to a guide that is close.</param>
    public void Resize(CanvasHandle handle, double x, double y, bool snap = true)
    {
        if (_gestureState is null)
        {
            return;
        }

        var s = _gestureBox;
        var left = handle is CanvasHandle.TopLeft or CanvasHandle.BottomLeft or CanvasHandle.Left;
        var top = handle is CanvasHandle.TopLeft or CanvasHandle.TopRight or CanvasHandle.Top;
        var wide = handle is not (CanvasHandle.Top or CanvasHandle.Bottom);
        var tall = handle is not (CanvasHandle.Left or CanvasHandle.Right);
        (GuideX, GuideY) = (null, null);
        var width = wide ? left ? s.Right - x : x - s.X : s.Width;
        var height = tall ? top ? s.Bottom - y : y - s.Y : s.Height;
        if (IsCutting)
        {
            width = Math.Clamp(width, Math.Min(Smallest, s.Width), s.Width);
            height = Math.Clamp(height, Math.Min(Smallest, s.Height), s.Height);
            _cut = new Box(left ? s.Right - width : s.X, top ? s.Bottom - height : s.Y, width, height);
            Notify();
            return;
        }

        if (snap && wide && CanvasSnap.SnapEdge(left ? s.Right - width : s.X + width, left ? s.Right : s.X, CanvasWidth) is { } gx)
        {
            (width, GuideX) = (Math.Abs(gx.Guide - (left ? s.Right : s.X)), gx.Guide);
        }

        if (snap && tall && CanvasSnap.SnapEdge(top ? s.Bottom - height : s.Y + height, top ? s.Bottom : s.Y, CanvasSize) is { } gy)
        {
            (height, GuideY) = (Math.Abs(gy.Guide - (top ? s.Bottom : s.Y)), gy.Guide);
        }

        if (wide && tall)
        {
            // The one that grew more says how much, unless only the other is on a guide.
            var factor = GuideX is not null && GuideY is null ? width / s.Width : GuideY is not null && GuideX is null ? height / s.Height : Math.Max(width / s.Width, height / s.Height);
            factor = Limit(s, factor);
            (width, height) = (s.Width * factor, s.Height * factor);
        }
        else
        {
            width = Math.Clamp(width, Math.Min(Smallest, s.Width), Longest);
            height = Math.Clamp(height, Math.Min(Smallest, s.Height), Longest);
        }

        Put(new Box(left ? s.Right - width : s.X, top ? s.Bottom - height : s.Y, width, height));
    }

    public void EndGesture()
    {
        (GuideX, GuideY) = (null, null);
        if (_cut is { } cut)
        {
            _cut = null;
            Cut(cut);
        }
        else if (_gestureState is { } before && !SameDesign(before, State))
        {
            _history.Remember(before, string.Empty);
        }

        _gestureState = null;
        Notify();
    }

    /// <summary>The wheel: bigger or smaller around the pointer.</summary>
    public void ZoomAt(double x, double y, double factor)
    {
        if (SelectedBox is not { } b || IsCutting)
        {
            return;
        }

        var f = Limit(b, factor);
        FinishGesture();
        _history.Remember(State, "zoom");
        Put(new Box(x - ((x - b.X) * f), y - ((y - b.Y) * f), b.Width * f, b.Height * f));
    }

    // ---------- Inside ----------

    /// <summary>How long a side can get: the canvas is a small part of it.</summary>
    private double Longest => 8 * Math.Max(CanvasWidth, CanvasSize);

    /// <summary>Everything on the canvas, bigger or smaller at once around its middle.</summary>
    protected virtual double Scale => 1;

    private Box Seen(DesignLayer d)
    {
        double At(double v, double middle) => (middle + ((v - middle) * Scale)) * CanvasSize;
        return new Box(At(d.X, aspect / 2), At(d.Y, 0.5), d.Width * Scale * CanvasSize, d.Height * Scale * CanvasSize);
    }

    private DesignLayer Placed(DesignLayer d, Box b)
    {
        double From(double v, double middle) => middle + (((v / CanvasSize) - middle) / Scale);
        return d with { X = From(b.X, aspect / 2), Y = From(b.Y, 0.5), Width = b.Width / CanvasSize / Scale, Height = b.Height / CanvasSize / Scale };
    }

    private EditorLayer? Find(string id) => State.Layers.FirstOrDefault(l => l.Id == id);

    protected static string NewFile() => $"{Guid.NewGuid():N}.png";

    /// <summary>A photo covers the canvas at first; if not, it goes whole as a cut-out does.</summary>
    protected virtual bool PhotosFill => true;

    /// <summary>In shares of the canvas: a cut-out goes whole; a photo fills it.</summary>
    private Box FirstPlace(RgbaImage picture) =>
        InTheMiddle(picture, !PhotosFill || picture.HasTransparency() ? WholeScale(picture.Width, picture.Height) : Math.Max(aspect / picture.Width, 1.0 / picture.Height));

    /// <summary>How big a cut-out is at first, in shares for each of its pixels.</summary>
    protected virtual double WholeScale(double width, double height) => 0.84 * Math.Min(aspect / width, 1 / height);

    private Box InTheMiddle(RgbaImage picture, double scale)
    {
        double w = picture.Width * scale, h = picture.Height * scale;
        return new Box((aspect - w) / 2, (1 - h) / 2, w, h);
    }

    private void Add(DesignLayer design, RgbaImage picture, Box place)
    {
        var layer = new EditorLayer(Guid.NewGuid().ToString("N"), picture, design.Edits.Apply(picture),
            design with { X = place.X, Y = place.Y, Width = place.Width, Height = place.Height });
        IsCutting = false;
        Apply(State with { Layers = [.. State.Layers, layer], SelectedId = layer.Id });
    }

    /// <summary>Moves the selection without writing it down: the gesture is undone whole.</summary>
    private void Put(Box b)
    {
        if (Selected is { } layer)
        {
            b = b with
            {
                X = Math.Clamp(b.X, KeepOnCanvas - b.Width, CanvasWidth - KeepOnCanvas),
                Y = Math.Clamp(b.Y, KeepOnCanvas - b.Height, CanvasSize - KeepOnCanvas),
            };
            State = State with { Layers = [.. State.Layers.Select(l => l.Id == layer.Id ? layer with { Design = Placed(layer.Design, b) } : l)] };
            Notify();
        }
    }

    private double Limit(Box b, double factor)
    {
        var small = Math.Min(b.Width, b.Height);
        return Math.Clamp(factor, Math.Min(1, Smallest / small), Math.Max(1, Longest / Math.Max(b.Width, b.Height)));
    }

    private void Cut(Box cut)
    {
        if (Selected is not { } layer)
        {
            return;
        }

        // The picture as it is seen but with its own colours: what was turned stays turned.
        var turned = layer.Design.Edits.WithoutColor().Apply(layer.Source);
        var (sx, sy) = (turned.Width / _gestureBox.Width, turned.Height / _gestureBox.Height);
        var x = Math.Clamp((int)Math.Round((cut.X - _gestureBox.X) * sx), 0, turned.Width - 1);
        var y = Math.Clamp((int)Math.Round((cut.Y - _gestureBox.Y) * sy), 0, turned.Height - 1);
        var (width, height) = (Math.Clamp((int)Math.Round(cut.Width * sx), 1, turned.Width - x), Math.Clamp((int)Math.Round(cut.Height * sy), 1, turned.Height - y));
        if (width == turned.Width && height == turned.Height)
        {
            return; // nothing was taken off
        }

        var source = ImageOps.Crop(turned, x, y, width, height);
        var edits = layer.Design.Edits with { Rotation = 0, FlipHorizontal = false, FlipVertical = false };
        Replace(layer, layer with
        {
            Source = source,
            Picture = edits.Apply(source),
            Design = Placed(layer.Design, cut) with { Edits = edits, File = layer.Design.File is null ? null : NewFile() },
        });
    }

    private void Replace(EditorLayer old, EditorLayer layer, string kind = "") =>
        Apply(State with { Layers = [.. State.Layers.Select(l => l.Id == old.Id ? layer : l)] }, kind.Length > 0 ? $"{kind}:{old.Id}" : kind);

    protected void Apply(EditorState next, string kind = "")
    {
        FinishGesture();
        _history.Remember(State, kind);
        State = next;
        Notify();
    }

    /// <summary>A drag whose release never came (another window took the mouse) counts as finished: it is undone by itself.</summary>
    private void FinishGesture()
    {
        if (_gestureState is not null)
        {
            EndGesture();
        }
    }

    private void Restore(EditorState state)
    {
        IsCutting = false;
        // The selection goes along when it is still there.
        State = state.Layers.Any(l => l.Id == state.SelectedId) ? state : state with { SelectedId = null };
        Notify();
    }

    /// <summary>Which one is selected is not part of what is made.</summary>
    protected virtual bool SameDesign(EditorState a, EditorState b) =>
        a.Layers.Count == b.Layers.Count
        && a.Layers.Zip(b.Layers).All(p => p.First.Id == p.Second.Id && p.First.Design == p.Second.Design && ReferenceEquals(p.First.Source, p.Second.Source));

    private void Notify() => Changed?.Invoke(this, EventArgs.Empty);
}
