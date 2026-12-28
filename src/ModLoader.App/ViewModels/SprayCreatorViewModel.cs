using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>A spray of «Mis Sprays» (<c>left4dead2\sprays</c>); the thumbnail and details are read in the background.</summary>
public sealed partial class SprayEntry(SprayFile file) : ObservableObject
{
    public SprayFile File { get; } = file;

    /// <summary>Unsaved work kept while the user looked at another spray («Borrador»); null for a spray on disk.</summary>
    public SprayDraft? Draft { get; init; }

    public bool IsDraft => Draft is not null;
    public string FileName => IsDraft ? (File.Name.Length > 0 ? File.Name : "Sin nombre") + " · borrador" : File.Name + ".vtf";
    public bool IsOverLimit => File.Bytes > SprayBuilder.GameLimitBytes;

    [ObservableProperty]
    private string _details = "Leyendo…";

    [ObservableProperty]
    private BitmapSource? _thumbnail;

    /// <summary>The spray the game uses now (<c>cl_logofile</c>).</summary>
    [ObservableProperty]
    private bool _isEquipped;

    /// <summary>True for a moment after the spray is saved, so the list makes it blink.</summary>
    [ObservableProperty]
    private bool _isFlashing;
}

/// <summary>Kinds of spray the creator makes.</summary>
public enum SprayMode
{
    /// <summary>One picture.</summary>
    Static,

    /// <summary>Up to 5 pictures played in turn at 5 frames per second.</summary>
    Animated,

    /// <summary>A different picture up close and from far away (the game's mipmaps).</summary>
    Lenticular,
}

/// <summary>
/// One canvas of the spray: the only one in «Estático», a frame in «GIF / Animado», a distance in «Lenticular».
/// Frames taken from the same GIF share a <see cref="Group"/> and are moved, cleaned and trimmed together.
/// </summary>
public sealed partial class CanvasSlot : ObservableObject
{
    public CanvasSlot(string label) => _label = label;

    [ObservableProperty]
    private string _label;

    /// <summary>Resolution this canvas gets in the file (e.g. «512 × 512»), once built.</summary>
    [ObservableProperty]
    private string _sizeLabel = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Thumbnail))]
    private BitmapSource? _source;

    /// <summary>The canvas as the game will show it: decoded from the compressed file.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Thumbnail))]
    private BitmapSource? _result;

    [ObservableProperty]
    private bool _canRemove;

    public BitmapSource? Thumbnail => Result ?? Source;

    /// <summary>The picture as it was loaded («Restaurar» goes back to it).</summary>
    public RgbaImage? Original { get; set; }

    /// <summary>The picture before <see cref="Edits"/>: the original, or the original without its background or margins.</summary>
    public RgbaImage? Base { get; private set; }

    /// <summary>Turns, mirror, colour and text, applied to <see cref="Base"/>.</summary>
    public ImageEdits Edits { get; private set; } = ImageEdits.None;

    /// <summary>What goes on the canvas: <see cref="Base"/> with its <see cref="Edits"/>.</summary>
    public RgbaImage? Working { get; private set; }

    public Rect Placement { get; set; }
    public int Group { get; set; }
    public bool HasImage => Working is not null;

    /// <summary>
    /// A new base picture with the given edits; <paramref name="working"/> is the result when it was already worked out
    /// (in the background), otherwise the edits are applied here.
    /// </summary>
    public void SetBase(RgbaImage? image, ImageEdits edits, RgbaImage? working = null)
    {
        Base = image;
        Edits = edits;
        Working = image is null ? null : working ?? edits.Apply(image);
        Source = Working is null ? null : WicImageLoader.ToBitmap(Working);
        Result = null;
        SizeLabel = string.Empty;
    }

    /// <summary>A new base picture keeping the current edits.</summary>
    public void SetBase(RgbaImage? image) => SetBase(image, Edits);

    public void Clear()
    {
        Original = null;
        Group = 0;
        SetBase(null, ImageEdits.None);
    }
}

/// <summary>A frame of the GIF timeline; the frames inside the chosen range are highlighted.</summary>
public sealed partial class TimelineFrame(int index, BitmapSource thumb) : ObservableObject
{
    public int Index { get; } = index;
    public BitmapSource Thumb { get; } = thumb;

    /// <summary>The frame is used (its checkbox is ticked).</summary>
    [ObservableProperty]
    private bool _inRange;

    /// <summary>Called when the user ticks or unticks the frame (not when the view model sets it).</summary>
    public Action<TimelineFrame>? Toggled { get; set; }

    public bool Silent { get; set; }

    partial void OnInRangeChanged(bool value)
    {
        if (!Silent)
        {
            Toggled?.Invoke(this);
        }
    }
}

/// <summary>The layers of a spray, from the bottom up: the picture, then the frame, then the text.</summary>
public enum LayerKind
{
    Image,
    Frame,
    Text,
}

/// <summary>
/// A frame or a text over the picture: its own picture laid out on the canvas (256 px units), moved and scaled on its own.
/// The picture underneath never changes because of it.
/// </summary>
/// <param name="Color">Text: colour of the letters (#RRGGBB).</param>
/// <param name="Visible">Hidden layers stay in the list but are neither shown nor saved.</param>
public sealed record SprayOverlay(LayerKind Kind, RgbaImage Image, Rect Placement, string Text = "", string FrameId = "", string Color = "#FFFFFF", bool Visible = true);

/// <summary>A colour of the text panel.</summary>
public sealed record TextColorChoice(string Name, string Hex);

/// <summary>A row of the «Capas» panel.</summary>
public sealed partial class LayerItem(LayerKind kind, string name, string glyph) : ObservableObject
{
    public LayerKind Kind { get; } = kind;
    public string Name { get; } = name;
    public string Glyph { get; } = glyph;

    /// <summary>The frame and the text can be removed; the picture stays.</summary>
    public bool CanDelete => Kind != LayerKind.Image;

    /// <summary>The text can be rewritten.</summary>
    public bool CanEditText => Kind == LayerKind.Text;

    [ObservableProperty]
    private bool _isSelected;

    /// <summary>Shown on the canvas and in the spray (the picture always is).</summary>
    public bool IsVisible { get; init; } = true;

    /// <summary>The text and the frame can swap places (the picture is always at the bottom).</summary>
    public bool CanMoveUp { get; init; }

    public bool CanMoveDown { get; init; }
}

/// <summary>A frame of the «Agregar marco» panel, with its small preview.</summary>
public sealed record FrameChoice(FrameStyle Style, BitmapSource Thumb);

/// <summary>
/// Unsaved work set aside when the user opens another spray: everything needed to bring it back exactly as it was.
/// Kept in memory only (gone when EITOX closes). <c>Version</c> is the build version of the canvas when it was set aside.
/// </summary>
public sealed record SprayDraft(
    string Key, string Name, string? EditingName, SprayMode Mode, object State,
    IReadOnlyList<RgbaImage> Gif, IReadOnlyList<BitmapSource> GifThumbs, int GifFramesInFile, BitmapSource? Thumbnail, int Version);

/// <summary>
/// «Creador de Sprays». Three kinds: «Estático» (one canvas), «GIF / Animado» (up to 10 canvases played at the game's
/// 5 FPS; a GIF fills them from its timeline) and «Lenticular» (close / medium / far, written as the file's mipmaps).
/// Every canvas is laid out on a 256×256 board (drag to move with guides and snapping, corners or wheel to scale; «Ajustar»
/// fits what the picture shows) and drawn at the largest size whose file fits in 510 KB, up to 1024 px and never above
/// the detail its source has. After each change the spray is rebuilt in the background and each canvas shows the
/// compressed result, exactly what the game will show.
/// Installing and removing go through <see cref="SprayInstaller"/>.
/// </summary>
public sealed partial class SprayCreatorViewModel : PageViewModel
{
    public const double CanvasSize = SprayBuilder.CanvasSize;
    public const string ImageFilter = "Imágenes y vídeos|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp;*.tif;*.tiff;*.mp4;*.webm";

    /// <summary>Videos are cut to their first 10 seconds (50 frames at the game's 5 FPS).</summary>
    public const double MaxVideoSeconds = 10;
    /// <summary>Canvases of a hand-made animation (one picture each). A GIF has no such limit: its timeline picks the frames.</summary>
    public const int MaxFrames = 10;

    /// <summary>Larger pictures are scaled down on load: the 1024 px output never needs more (even zoomed 2×) and editing stays fast.</summary>
    private const int MaxSourceEdge = 2048;

    /// <summary>Side of the frames taken from a video (they become an animation, which never needs more).</summary>
    private const int VideoFrameEdge = 512;

    /// <summary>Most GIF frames loaded (a 10-second GIF at 50 FPS); a longer one is cut there and the user is told.</summary>
    private const int MaxGifFrames = 500;

    /// <summary>Pixels all loaded GIF frames may hold together (~190 MB); frames of big GIFs are reduced to fit it.</summary>
    private const long GifPixelBudget = 48_000_000;

    /// <summary><see cref="CanvasSlot.Group"/> of the canvas that shows the GIF.</summary>
    private const int GifGroup = 1;

    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".mp4", ".webm"];

    private readonly DispatcherTimer _player = new() { Interval = TimeSpan.FromSeconds(1.0 / SprayBuilder.AnimationFps) };
    private readonly Dictionary<string, (DateTime Stamp, BitmapSource? Thumb, string Details)> _thumbs = new(StringComparer.OrdinalIgnoreCase);
    private Rect _gestureStart;
    private int _buildVersion;
    private int _previewFrame;
    private bool _changingMode;

    // GIF: every frame of the file, the background-free copies made so far, the clean-ups and edits to apply to the chosen
    // frames, and those frames ready to convert (cleaned, trimmed and edited), with whether they have transparency.
    private IReadOnlyList<RgbaImage> _gif = [];
    private readonly Dictionary<int, RgbaImage> _cleaned = [];
    private bool _gifBackgroundRemoved;
    private bool _gifTrimmed;
    private ImageEdits _gifEdits = ImageEdits.None;
    private IReadOnlyList<RgbaImage> _rangeFrames = [];
    private bool _rangeHasAlpha;
    private int _rangeVersion;
    private int _gifFramesInFile;

    /// <summary>What the animation preview plays: the decoded frames of the last build (or a quick preview before it).</summary>
    private IReadOnlyList<BitmapSource> _previewFrames = [];

    /// <summary>Name of the spray of «Mis Sprays» open on the canvas (null for a new one): saving under it replaces that spray.</summary>
    private string? EditingName
    {
        get => _editing;
        set
        {
            _editing = value;
            OnPropertyChanged(nameof(SaveButtonText));
        }
    }

    private string? _editing;

    /// <summary>Set while the selection is changed by code (after saving or clearing), so the canvas is not reloaded.</summary>
    private bool _selectingByCode;

    public SprayCreatorViewModel(AppState state)
        : base(state)
    {
        Slots.Add(new CanvasSlot("Lienzo"));
        _selectedSlot = Slots[0];
        _player.Tick += (_, _) => AdvancePreview();
    }

    public override string Title => "Sprays";
    public override string Glyph => "\uE8B9"; // picture icon (Segoe Fluent / MDL2), written as an escape
    public ObservableCollection<SprayEntry> Library { get; } = [];
    public ObservableCollection<CanvasSlot> Slots { get; } = [];
    public ObservableCollection<TimelineFrame> Timeline { get; } = [];

    // ---------- Mode ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStaticMode), nameof(IsAnimatedMode), nameof(IsLenticularMode), nameof(ShowSlots))]
    private SprayMode _mode;

    public bool IsStaticMode
    {
        get => Mode == SprayMode.Static;
        set { if (value) { Mode = SprayMode.Static; } }
    }

    public bool IsAnimatedMode
    {
        get => Mode == SprayMode.Animated;
        set { if (value) { Mode = SprayMode.Animated; } }
    }

    public bool IsLenticularMode
    {
        get => Mode == SprayMode.Lenticular;
        set { if (value) { Mode = SprayMode.Lenticular; } }
    }

    /// <summary>The row of small canvases: hand-made animations and lenticular sprays (a GIF uses its timeline instead).</summary>
    public bool ShowSlots => Mode != SprayMode.Static && !HasTimeline;

    private int MaxSlots => Mode switch { SprayMode.Animated => MaxFrames, SprayMode.Lenticular => 3, _ => 1 };

    public bool CanAddSlot => ShowSlots && Slots.Count < MaxSlots && !IsReadOnly;

    private bool IsGifSlot(CanvasSlot slot) => HasTimeline && slot.Group == GifGroup;

    // ---------- Canvas being edited (the selected slot) ----------

    [ObservableProperty]
    private CanvasSlot _selectedSlot;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand), nameof(InstallAndEquipCommand))]
    private string _sprayName = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand), nameof(InstallAndEquipCommand))]
    [NotifyPropertyChangedFor(nameof(ShowHandles), nameof(CanEdit), nameof(ShowAddPrompt))]
    private bool _hasImage;

    /// <summary>Any canvas has an image: the spray can be saved.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand), nameof(InstallAndEquipCommand))]
    private bool _anyImage;

    [ObservableProperty]
    private BitmapSource? _canvasImage;

    /// <summary>The selected canvas as the game will show it; shown instead of <see cref="CanvasImage"/> when up to date.</summary>
    [ObservableProperty]
    private BitmapSource? _resultImage;

    [ObservableProperty]
    private bool _showResultImage;

    // Image rectangle in canvas pixels (0–256); it may stick out of the canvas, the overflow is cut.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ImageRight))]
    private double _imageLeft;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ImageBottom))]
    private double _imageTop;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ImageRight))]
    private double _imageWidth;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ImageBottom))]
    private double _imageHeight;

    public double ImageRight => ImageLeft + ImageWidth;
    public double ImageBottom => ImageTop + ImageHeight;

    /// <summary>Reading an image or spray: a spinner covers the canvas.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand), nameof(InstallAndEquipCommand))]
    [NotifyPropertyChangedFor(nameof(ShowAddPrompt))]
    private bool _isLoading;

    /// <summary>
    /// The canvas being edited has no picture: the big «add» card covers it (click, drop or paste). In «Lenticular» and in a
    /// hand-made animation it fills the selected canvas, keeping the others.
    /// </summary>
    public bool ShowAddPrompt => !HasImage && !IsLoading && !IsReadOnly && !HasTimeline;

    /// <summary>Title of the «add» card: which picture is missing on this canvas.</summary>
    public string AddPromptTitle => Mode switch
    {
        SprayMode.Lenticular => $"{SelectedSlot.Label}: añadir imagen",
        SprayMode.Animated => $"{SelectedSlot.Label}: añadir imagen",
        _ => "Añade tu imagen",
    };

    [ObservableProperty]
    private bool _isBuilding;

    /// <summary>The chosen GIF frames are being prepared: saving waits for them.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand), nameof(InstallAndEquipCommand))]
    private bool _isPreparing;

    /// <summary>The canvases changed since the last build: the compressed result is not shown until the next one.</summary>
    private bool _isStale;

    /// <summary>The technical details of the last build (resolution, compression, size), for «Detalles técnicos».</summary>
    [ObservableProperty]
    private string _resultText = "Sin imagen";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand), nameof(InstallAndEquipCommand))]
    private bool _isOverLimit;

    /// <summary>«Optimizado · Listo para Left 4 Dead 2» once the spray is built and nothing is missing.</summary>
    [ObservableProperty]
    private string _readyText = string.Empty;

    /// <summary>What is missing to save the spray (a lenticular one needs both pictures); saving waits for it.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand), nameof(InstallAndEquipCommand))]
    private string _missingText = string.Empty;

    [ObservableProperty]
    private string _resultHint = string.Empty;

    /// <summary>«GIF / Animado»: the spray playing at 5 FPS, as in the game.</summary>
    [ObservableProperty]
    private BitmapSource? _previewImage;

    /// <summary>Quality of the spray in words, e.g. «Calidad alta (85 %)»: the resolution it gets against the detail its pictures have.</summary>
    [ObservableProperty]
    private string _qualityText = string.Empty;

    /// <summary>Quality from 0 to 1, for the bar.</summary>
    [ObservableProperty]
    private double _qualityRatio;

    /// <summary>The spray will look blurry: the quality line turns amber.</summary>
    [ObservableProperty]
    private bool _isLowQuality;

    // «Lenticular»: the close and far images, cross-faded in a loop by the view.
    [ObservableProperty]
    private BitmapSource? _lenticularNear;

    [ObservableProperty]
    private BitmapSource? _lenticularFar;

    // ---------- GIF timeline ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSlots), nameof(CanAddSlot), nameof(ShowAddPrompt))]
    private bool _hasTimeline;

    /// <summary>First frame of the GIF used (index in <see cref="Timeline"/>).</summary>
    [ObservableProperty]
    private int _timelineStart;

    /// <summary>Last frame of the GIF used (inclusive).</summary>
    [ObservableProperty]
    private int _timelineEnd;

    /// <summary>Frames of the GIF loaded.</summary>
    [ObservableProperty]
    private int _timelineCount;

    [ObservableProperty]
    private string _timelineText = string.Empty;

    // ---------- Mis Sprays ----------

    [ObservableProperty]
    private string _libraryCount = string.Empty;

    [ObservableProperty]
    private string _libraryHint = string.Empty;

    /// <summary>The spray picked in «Mis Sprays»; picking one opens it on the canvas.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EquipCommand))]
    private SprayEntry? _selectedEntry;

    // Guides shown while the image is moved or scaled, and the guide lines it is snapped to (canvas pixels).
    [ObservableProperty]
    private bool _isGesturing;

    [ObservableProperty]
    private double _snapX;

    [ObservableProperty]
    private bool _showSnapX;

    [ObservableProperty]
    private double _snapY;

    [ObservableProperty]
    private bool _showSnapY;

    /// <summary>A spray is being saved: neither of the two save buttons may start another one.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand), nameof(InstallAndEquipCommand))]
    private bool _isSaving;

    /// <summary>«Guardar y equipar» needs an image, an unlocked canvas and nothing missing (both pictures of a lenticular spray).</summary>
    private bool CanInstallAndEquip => AnyImage && !IsLoading && !IsPreparing && !IsSaving && !IsReadOnly && MissingText.Length == 0;

    /// <summary>Saving alone also needs a name typed by the user.</summary>
    private bool CanInstall => CanInstallAndEquip && !string.IsNullOrWhiteSpace(SprayName);

    /// <summary>Weight of the file against the 510 KB limit, e.g. «250 KB / 510 KB».</summary>
    [ObservableProperty]
    private string _weightText = EmptyWeight;

    private const string EmptyWeight = "— / 510 KB";

    /// <summary>Fill of the weight bar (0–1; above 1 it is over the limit).</summary>
    [ObservableProperty]
    private double _weightRatio;

    // ---------- Undo / redo, selection, read-only, light ----------

    private sealed record SlotState(RgbaImage? Original, RgbaImage? Base, ImageEdits Edits, RgbaImage? Working, Rect Placement, int Group);

    /// <summary>Everything an edit can change: each canvas (image, edits and position/size), the selected one and, for a GIF, its frames, clean-ups and edits.</summary>
    private sealed record EditorState(IReadOnlyList<SlotState> Slots, int Selected, IReadOnlyList<int> Checked, bool GifClean, bool GifTrim, ImageEdits GifEdits,
        SprayOverlay? Frame = null, SprayOverlay? Text = null, bool TextOnTop = true, string? Background = null);

    private readonly Stack<EditorState> _undo = new();
    private readonly Stack<EditorState> _redo = new();
    private EditorState? _gestureState;
    private DateTime _lastRemember;
    private string _lastRememberKind = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand))]
    private bool _canUndo;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RedoCommand))]
    private bool _canRedo;

    /// <summary>The image is selected: its outline and corner handles show. A click outside it on the canvas deselects it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHandles))]
    private bool _isImageSelected = true;

    /// <summary>A spray opened from the list is locked until «Habilitar Edición».</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHandles), nameof(CanEdit), nameof(ShowAddPrompt), nameof(CanChooseBackground))]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand), nameof(InstallAndEquipCommand), nameof(AddSlotCommand), nameof(PickForSlotCommand))]
    private bool _isReadOnly;

    private bool CanPickForSlot => !IsReadOnly;

    /// <summary>Changed since it was opened or saved: a spray of the list is then «Actualizar Spray».</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SaveButtonText))]
    private bool _isDirty;

    // ---------- Simple edits of the selected canvas (the whole GIF when it is one) ----------

    /// <summary>Set while the sliders are filled from the canvas, so that is not taken as a change.</summary>
    private bool _syncingEdits;
    private int _editsVersion;

    [ObservableProperty]
    private int _brightness;

    [ObservableProperty]
    private int _contrast;

    [ObservableProperty]
    private int _saturation;

    [ObservableProperty]
    private int _exposure;

    [ObservableProperty]
    private int _sharpness;

    partial void OnBrightnessChanged(int value) => SliderChanged();
    partial void OnContrastChanged(int value) => SliderChanged();
    partial void OnSaturationChanged(int value) => SliderChanged();
    partial void OnExposureChanged(int value) => SliderChanged();
    partial void OnSharpnessChanged(int value) => SliderChanged();

    public bool ShowHandles => HasImage && IsImageSelected && !IsReadOnly;

    public bool CanEdit => HasImage && !IsReadOnly;

    public string SaveButtonText => EditingName is not null && IsDirty ? "Actualizar Spray" : "Guardar en carpeta de Sprays";

    private EditorState SaveState() => new(
        [.. Slots.Select(s => new SlotState(s.Original, s.Base, s.Edits, s.Working, s.Placement, s.Group))],
        Math.Max(0, Slots.IndexOf(SelectedSlot)), [.. _checked], _gifBackgroundRemoved, _gifTrimmed, _gifEdits, _frameLayer, _textLayer, _textOnTop, _background);

    /// <summary>
    /// Saves the state before an edit so «Deshacer» can return to it. Repeats of the same kind within a moment (wheel zoom,
    /// dragging the range) count as one step.
    /// </summary>
    private void Remember(string kind = "")
    {
        var now = DateTime.UtcNow;
        if (kind.Length > 0 && kind == _lastRememberKind && now - _lastRemember < TimeSpan.FromMilliseconds(700))
        {
            _lastRemember = now;
            return;
        }

        _undo.Push(SaveState());
        _redo.Clear();
        _lastRemember = now;
        _lastRememberKind = kind;
        IsDirty = true;
        UpdateHistory();
    }

    private void UpdateHistory()
    {
        CanUndo = _undo.Count > 0;
        CanRedo = _redo.Count > 0;
    }

    private void ClearHistory()
    {
        _undo.Clear();
        _redo.Clear();
        _lastRememberKind = string.Empty;
        UpdateHistory();
    }

    /// <summary>«Deshacer» (Ctrl+Z).</summary>
    [RelayCommand(CanExecute = nameof(CanUndo))]
    private Task Undo()
    {
        if (_undo.Count == 0 || IsReadOnly)
        {
            return Task.CompletedTask;
        }

        _redo.Push(SaveState());
        var state = _undo.Pop();
        UpdateHistory();
        return RestoreStateAsync(state);
    }

    /// <summary>«Rehacer» (Ctrl+Y): only after «Deshacer»; a new edit forgets it.</summary>
    [RelayCommand(CanExecute = nameof(CanRedo))]
    private Task Redo()
    {
        if (_redo.Count == 0 || IsReadOnly)
        {
            return Task.CompletedTask;
        }

        _undo.Push(SaveState());
        var state = _redo.Pop();
        UpdateHistory();
        return RestoreStateAsync(state);
    }

    private async Task RestoreStateAsync(EditorState state)
    {
        _lastRememberKind = string.Empty;
        EndGesture();
        Slots.Clear();
        foreach (var saved in state.Slots)
        {
            var slot = new CanvasSlot(string.Empty) { Original = saved.Original, Group = saved.Group };
            slot.SetBase(saved.Base, saved.Edits, saved.Working);
            slot.Placement = saved.Placement;
            Slots.Add(slot);
        }

        SelectedSlot = Slots[Math.Min(state.Selected, Slots.Count - 1)];
        _frameLayer = state.Frame;
        _textLayer = state.Text;
        _textOnTop = state.TextOnTop;
        _background = state.Background;
        BackgroundChanged(rebuild: false);
        if (ActiveLayer != LayerKind.Image && Overlay(ActiveLayer) is null)
        {
            ActiveLayer = LayerKind.Image;
        }

        OverlaysChanged(rebuild: false);
        IsDirty = true;
        if (HasTimeline)
        {
            _gifBackgroundRemoved = state.GifClean;
            _gifTrimmed = state.GifTrim;
            _gifEdits = state.GifEdits;
            SetChecked(state.Checked);
            UpdateQuality();
            await ApplyRangeAsync(fit: false);
        }
        else
        {
            SlotsChanged();
        }
    }

    /// <summary>
    /// A press on the canvas at <paramref name="point"/> (canvas pixels) selects the layer under it, the top one first: the
    /// text, then the band of the frame (its empty middle belongs to the picture), then the picture. False when it hit nothing.
    /// </summary>
    public bool SelectAt(Point point)
    {
        if (!HasImage)
        {
            return false;
        }

        LayerKind? hit = null;
        foreach (var overlay in Overlays.Reverse())
        {
            if (overlay.Kind == LayerKind.Text ? overlay.Placement.Contains(point)
                : overlay.Placement.Contains(point) && !InnerOfFrame(overlay.Placement).Contains(point))
            {
                hit = overlay.Kind;
                break;
            }
        }

        if (hit is null && new Rect(ImageLeft, ImageTop, ImageWidth, ImageHeight).Contains(point))
        {
            hit = LayerKind.Image;
        }

        if (hit is { } kind)
        {
            ActiveLayer = kind;
        }

        return hit is not null;
    }

    /// <summary>The empty middle of a frame (a few pixels of margin inside its band, so the band is easy to grab).</summary>
    private static Rect InnerOfFrame(Rect r)
    {
        var band = r.Width * (SprayFrames.Inset + SprayFrames.Thickness) + 6;
        return r.Width > band * 2 && r.Height > band * 2 ? new Rect(r.X + band, r.Y + band, r.Width - (band * 2), r.Height - (band * 2)) : Rect.Empty;
    }

    [RelayCommand]
    private void EnableEditing()
    {
        IsReadOnly = false;
        IsImageSelected = true;
        Status = "Edición habilitada: mueve, escala o limpia la imagen y pulsa «Actualizar Spray».";
    }

    /// <summary>«Nuevo spray»: a clean «Estático» canvas with no name, whatever kind was being made before.</summary>
    [RelayCommand]
    private void NewSpray()
    {
        StartNewSpray(string.Empty, SprayMode.Static);
        IsOverLimit = false;
        ResultHint = string.Empty;
        ResultText = "Sin imagen";
        Status = "Creando un spray nuevo: elige, suelta o pega una imagen y escribe su nombre.";
    }

    /// <summary>The big «Crear nuevo spray aquí» area: starts a new spray and offers to pick its image.</summary>
    [RelayCommand]
    private Task CreateNew()
    {
        NewSpray();
        return PickImage();
    }

    /// <summary>Ctrl+V: a picture copied anywhere (or a copied image file) goes on the canvas without saving it first.</summary>
    [RelayCommand]
    private Task Paste()
    {
        try
        {
            if (Clipboard.ContainsFileDropList() && Clipboard.GetFileDropList().Cast<string>().FirstOrDefault(IsSupportedImage) is { } file)
            {
                return LoadFile(file);
            }

            if (ReadClipboardImage() is { } image)
            {
                return LoadingAsync("Pegando imagen", () => ApplyLoadedAsync(new LoadedImage(LimitSize([image]), null), null));
            }
        }
        catch (Exception ex) when (ex is ModLoaderException or FormatException or NotSupportedException or ArgumentException)
        {
            // Too big, or the copied data is not a picture WPF can decode: say so instead of failing silently (E-14).
            var message = ex is ModLoaderException ? ex.Message : $"No se pudo leer la imagen del portapapeles ({ex.Message}).";
            Status = message;
            Context.Log.Error("sprays", "Pegar imagen", ex);
            Dialogs.ShowError("Pegar imagen", message);
            return Task.CompletedTask;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException or InvalidOperationException)
        {
            // The clipboard is busy with another program: nothing to paste this time.
        }

        Status = "El portapapeles no tiene ninguna imagen.";
        return Task.CompletedTask;
    }

    /// <summary>
    /// The PNG copy keeps transparency (browsers and editors provide it); otherwise the plain bitmap. Pictures over
    /// <see cref="GifPixelBudget"/> pixels are refused before they are converted, like big GIFs from a file.
    /// </summary>
    private static RgbaImage? ReadClipboardImage()
    {
        BitmapSource? source = null;
        if (Clipboard.GetData("PNG") is MemoryStream png)
        {
            source = BitmapDecoder.Create(png, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand).Frames[0];
        }
        else if (Clipboard.ContainsImage())
        {
            source = Clipboard.GetImage();
        }

        if (source is null)
        {
            return null;
        }

        if ((long)source.PixelWidth * source.PixelHeight > GifPixelBudget)
        {
            throw new ModLoaderException(ErrorCode.Unsupported,
                $"La imagen pegada es demasiado grande ({source.PixelWidth} × {source.PixelHeight} px). El máximo es {GifPixelBudget / 1_000_000} megapíxeles: redúcela antes de pegarla.");
        }

        return WicImageLoader.ToRgba(source);
    }

    private static List<BitmapSource> MakeThumbs(IReadOnlyList<RgbaImage> frames) =>
        [.. frames.Select(f => WicImageLoader.ToBitmap(ImageOps.Fit(f, 40, 40, FitMode.Contain)))];

    public static bool IsSupportedImage(string path) => ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public override Task OnShownAsync() => RefreshLibraryAsync();

    partial void OnSprayNameChanged(string value)
    {
        IsDirty = true;
        ScheduleBuild();
    }

    partial void OnSelectedSlotChanged(CanvasSlot value) => ShowSlot();

    partial void OnIsGesturingChanged(bool value) => UpdateResultVisibility();

    /// <summary>Loads the selected canvas on the board.</summary>
    private void ShowSlot()
    {
        var slot = SelectedSlot;
        CanvasImage = slot?.Source;
        ResultImage = slot?.Result;
        HasImage = slot?.HasImage == true;
        var r = slot?.Placement ?? Rect.Empty;
        ImageLeft = r.IsEmpty ? 0 : r.X;
        ImageTop = r.IsEmpty ? 0 : r.Y;
        ImageWidth = r.IsEmpty ? 0 : r.Width;
        ImageHeight = r.IsEmpty ? 0 : r.Height;
        OnPropertyChanged(nameof(AddPromptTitle));
        SyncSliders();
        UpdateResultVisibility();
    }

    private void UpdateResultVisibility() => ShowResultImage = HasImage && ResultImage is not null && !IsGesturing && !_isStale;

    /// <summary>Refreshes everything that depends on which canvases hold an image, then rebuilds.</summary>
    private void SlotsChanged(bool keepResult = false)
    {
        for (var i = 0; i < Slots.Count; i++)
        {
            Slots[i].Label = SlotLabel(i);
            Slots[i].CanRemove = Mode switch
            {
                SprayMode.Animated => Slots.Count > 2,
                SprayMode.Lenticular => Slots.Count == 3 && i == 1,
                _ => false,
            };
        }

        AnyImage = Slots.Any(s => s.HasImage);
        OnPropertyChanged(nameof(CanChooseBackground));
        MissingText = Mode == SprayMode.Lenticular && AnyImage
            ? !Slots[0].HasImage ? $"Falta «{Slots[0].Label}». Añádela para poder guardar el spray lenticular."
            : !Slots[^1].HasImage ? $"Falta «{Slots[^1].Label}». Añádela para poder guardar el spray lenticular."
            : string.Empty
            : string.Empty;
        OnPropertyChanged(nameof(CanAddSlot));
        AddSlotCommand.NotifyCanExecuteChanged();
        ShowSlot();
        if (!keepResult)
        {
            _previewFrames = [];
        }

        UpdatePreviews();
        UpdateQuality();
        ScheduleBuild(keepResult);
    }

    private string SlotLabel(int index) => Mode switch
    {
        SprayMode.Animated when HasTimeline => "GIF",
        SprayMode.Animated => $"Fotograma {index + 1}",
        SprayMode.Lenticular => index == 0 ? "Imagen 1 · de cerca" : index == Slots.Count - 1 ? $"Imagen {Slots.Count} · de lejos" : "Imagen 2 · media distancia",
        _ => "Lienzo",
    };

    /// <summary>Starts or stops the 5 FPS animation preview and refreshes the lenticular close / far pair.</summary>
    private void UpdatePreviews()
    {
        _previewFrame = 0;
        if (Mode == SprayMode.Animated && AnyImage)
        {
            _player.Start();
            AdvancePreview();
        }
        else
        {
            _player.Stop();
            PreviewImage = null;
        }

        var lenticular = Mode == SprayMode.Lenticular;
        LenticularNear = lenticular ? Slots[0].Thumbnail : null;
        LenticularFar = lenticular ? Slots[^1].Thumbnail ?? Slots[0].Thumbnail : null;
    }

    private void AdvancePreview()
    {
        IReadOnlyList<BitmapSource> frames = _previewFrames.Count > 0
            ? _previewFrames
            : [.. Slots.Where(s => s.HasImage).Select(s => s.Thumbnail!)];
        if (frames.Count == 0)
        {
            PreviewImage = null;
            return;
        }

        _previewFrame = (_previewFrame + 1) % frames.Count;
        PreviewImage = frames[_previewFrame];
    }

    /// <summary>Frames the animation will have: the chosen range of a GIF, or the canvases with a picture.</summary>
    private int AnimationFrames => HasTimeline ? _checked.Count : Slots.Count(s => s.HasImage);

    /// <summary>
    /// Nothing in the spray is transparent: DXT1 then (half the size of DXT5, so a larger, sharper spray). A flat background
    /// colour makes it opaque whatever the picture is.
    /// </summary>
    private bool IsOpaque() => _background is not null || PictureIsOpaque();

    /// <summary>The picture alone covers the whole canvas and has no transparency (nothing for a background to show through).</summary>
    private bool PictureIsOpaque()
    {
        var covers = Slots.Where(s => s.HasImage).All(s => s.Placement.Left <= 0 && s.Placement.Top <= 0 && s.Placement.Right >= CanvasSize && s.Placement.Bottom >= CanvasSize);
        var solid = HasTimeline ? !_rangeHasAlpha : Slots.Where(s => s.HasImage).All(s => !s.Working!.HasTransparency());
        return covers && solid;
    }

    /// <summary>Quality in words from the resolution the spray gets against the detail its pictures have (0–1).</summary>
    public static string QualityLabel(double ratio) => ratio switch
    {
        >= 0.95 => "Máxima",
        >= 0.7 => "Alta",
        >= 0.45 => "Buena",
        >= 0.25 => "Baja, se verá algo borroso",
        _ => "Muy baja, se verá borroso",
    };

    /// <summary>Side at which every pixel of <paramref name="image"/> placed at <paramref name="placement"/> keeps its detail
    /// (a multiple of 4, between <see cref="SprayBuilder.MinDetailSize"/> and <see cref="SprayBuilder.MaxSize"/>).</summary>
    private static int DetailSize(RgbaImage image, Rect placement)
    {
        var needed = placement.Width > 0 ? CanvasSize * image.Width / placement.Width : SprayBuilder.MaxSize;
        return Math.Clamp((int)Math.Ceiling(needed / 4) * 4, SprayBuilder.MinDetailSize, SprayBuilder.MaxSize);
    }

    /// <summary>The quality line, worked out before (and without) converting, or from the size a build got.</summary>
    private void UpdateQuality(int? builtSize = null, int? builtFrames = null, int? detail = null)
    {
        var frames = AnimationFrames;
        if (!AnyImage || frames == 0)
        {
            QualityText = string.Empty;
            QualityRatio = 0;
            IsLowQuality = false;
            return;
        }

        var wanted = detail ?? Slots.Where(s => s.HasImage).Select(s => DetailSize(s.Working!, s.Placement)).DefaultIfEmpty(SprayBuilder.MinDetailSize).Max();
        var size = builtSize ?? (Mode == SprayMode.Lenticular ? SprayBuilder.LenticularSize
            : SprayBuilder.PlanForGame(frames, IsOpaque() ? VtfFormat.Dxt1 : VtfFormat.Dxt5, wanted).Size);
        var ratio = Math.Min(1, size / (double)Math.Min(wanted, Mode == SprayMode.Lenticular ? SprayBuilder.LenticularSize : wanted));
        var kept = builtFrames ?? frames;
        QualityRatio = ratio;
        IsLowQuality = ratio < 0.45;
        QualityText = string.Format(CultureInfo.CurrentCulture, "Calidad: {0} ({1:0} %){2}", QualityLabel(ratio), ratio * 100,
            Mode == SprayMode.Animated ? $" · {kept} fotogramas a 5 FPS" + (kept < frames ? $" (solo caben {kept} de {frames})" : string.Empty) : string.Empty);
    }

    /// <summary>Changing the kind of spray starts from clean canvases, so pictures of different kinds never mix.</summary>
    partial void OnModeChanged(SprayMode oldValue, SprayMode newValue)
    {
        if (_changingMode)
        {
            return;
        }

        StartNewSpray(string.Empty, newValue);
        IsOverLimit = false;
        ResultHint = string.Empty;
        ResultText = "Sin imagen";
        Status = newValue switch
        {
            SprayMode.Animated => "Modo animado: suelta un GIF o pon una imagen en cada lienzo. El juego lo reproduce a 5 FPS.",
            SprayMode.Lenticular => "Modo lenticular: añade la Imagen 1 (se ve de cerca) y la Imagen 2 (se ve de lejos).",
            _ => "Modo estático: una sola imagen.",
        };
    }

    [RelayCommand(CanExecute = nameof(CanAddSlot))]
    private void AddSlot()
    {
        if (!CanAddSlot)
        {
            return;
        }

        Remember();
        if (Mode == SprayMode.Lenticular)
        {
            Slots.Insert(1, new CanvasSlot(string.Empty));
            SelectedSlot = Slots[1];
        }
        else
        {
            Slots.Add(new CanvasSlot(string.Empty));
            SelectedSlot = Slots[^1];
        }

        SlotsChanged();
    }

    [RelayCommand]
    private void RemoveSlot(CanvasSlot? slot)
    {
        if (slot is null || !slot.CanRemove)
        {
            return;
        }

        Remember();
        var index = Slots.IndexOf(slot);
        Slots.Remove(slot);
        SelectedSlot = Slots[Math.Min(index, Slots.Count - 1)];
        SlotsChanged();
    }

    // ---------- Loading ----------

    [RelayCommand]
    private Task PickImage()
    {
        var file = Dialogs.OpenFile(ImageFilter);
        return file is null ? Task.CompletedTask : LoadFile(file);
    }

    /// <summary>Left drop zone («Crear nuevo spray aquí»): a GIF starts an animated spray; a picture goes to the selected canvas.</summary>
    [RelayCommand]
    private Task LoadFile(string path) => LoadIntoAsync(path, null);

    /// <summary>«Elegir imagen para este lienzo»: a file for the selected canvas of an animated or lenticular spray, keeping the others.</summary>
    [RelayCommand(CanExecute = nameof(CanPickForSlot))]
    private Task PickForSlot()
    {
        var file = Dialogs.OpenFile(ImageFilter);
        return file is null ? Task.CompletedTask : LoadIntoAsync(file, SelectedSlot);
    }

    /// <summary>The «+ Añadir imagen» of an empty small canvas: selects it and asks for its picture.</summary>
    [RelayCommand]
    private Task AddImageTo(CanvasSlot? slot)
    {
        if (slot is null || IsReadOnly || !Slots.Contains(slot))
        {
            return Task.CompletedTask;
        }

        SelectedSlot = slot;
        return PickForSlot();
    }

    /// <summary>A file dropped on one of the small canvases.</summary>
    public Task LoadIntoSlot(string path, CanvasSlot slot) => LoadIntoAsync(path, slot);

    private Task LoadIntoAsync(string path, CanvasSlot? target) => LoadingAsync("Cargando imagen", async () =>
    {
        if (!IsSupportedImage(path))
        {
            throw new ModLoaderException(ErrorCode.Unsupported, "Ese archivo no es una imagen compatible (PNG, JPG, GIF, BMP o WEBP).");
        }

        var loaded = VideoFrameLoader.IsVideo(path)
            ? await VideoFrameLoader.LoadAsync(path, MaxVideoSeconds, SprayBuilder.AnimationFps, VideoFrameEdge)
            : await Task.Run(() => Decode(path));
        await ApplyLoadedAsync(loaded, target);
    });

    /// <summary>
    /// Puts a decoded file (or a pasted picture) on the canvas: an animation starts a new animated spray. A new spray starts
    /// without a name: the user always types it (saving waits for it), never the file's name.
    /// </summary>
    private async Task ApplyLoadedAsync(LoadedImage loaded, CanvasSlot? target)
    {
        if (loaded.Frames.Count > 1)
        {
            var (thumbs, picked) = await Task.Run(() => (MakeThumbs(loaded.Frames), FrameSelector.Representative(loaded.Frames)));
            StartNewSpray(string.Empty, SprayMode.Animated);
            _gifFramesInFile = loaded.TotalFrames;
            await SetTimelineAsync(loaded.Frames, thumbs, picked);
            ReleaseMemory();
            var cut = loaded.TotalFrames > loaded.Frames.Count ? $" (el archivo tiene {loaded.TotalFrames}; se cargaron {loaded.Frames.Count})" : string.Empty;
            Status = picked.Count < loaded.Frames.Count
                ? $"Animación cargada: {loaded.Frames.Count} fotogramas{cut}. Se eligieron {picked.Count} representativos; marca más en la línea de tiempo si quieres."
                : $"Animación cargada: {loaded.Frames.Count} fotogramas{cut}, todos en uso.";
            return;
        }

        if (Mode == SprayMode.Static || HasTimeline || IsReadOnly)
        {
            // A picture replaces a GIF, the only canvas or a locked spray: a new spray of the same kind.
            StartNewSpray(string.Empty, Mode);
        }
        else
        {
            Remember();
        }

        var slot = target is not null && Slots.Contains(target) ? target : SelectedSlot;
        var image = loaded.Frames[0];
        slot.Group = 0;
        slot.Original = image;
        slot.SetBase(image, ImageEdits.None);
        slot.Placement = Fit(image);
        SelectedSlot = slot;
        SlotsChanged();
        Status = image.HasTransparency()
            ? "Imagen ajustada al lienzo por lo que se ve (la transparencia se conserva). Muévela o escálala si quieres."
            : "Imagen ajustada al lienzo sin deformarla. Muévela o escálala si quieres.";
    }

    /// <summary>Clears every canvas (and any GIF) for a new spray of <paramref name="mode"/>.</summary>
    private readonly Dictionary<string, SprayDraft> _drafts = [];
    private string _draftKey = Guid.NewGuid().ToString("N");
    private bool _restoringDraft;

    /// <summary>Unsaved work (a new spray with an image, or a changed spray of the list) about to be replaced: kept as a draft.</summary>
    private void StashDraft()
    {
        if (_restoringDraft || !AnyImage || (EditingName is not null && !IsDirty))
        {
            return;
        }

        var key = EditingName ?? _draftKey;
        var thumb = Slots.FirstOrDefault(s => s.HasImage)?.Thumbnail;
        _drafts[key] = new SprayDraft(key, SprayName, EditingName, Mode, SaveState(),
            _gif, [.. Timeline.Select(t => t.Thumb)], _gifFramesInFile, thumb, _buildVersion);
        UpdateDraftEntries();
        Status = "Tu trabajo sin guardar queda como «borrador» en Mis Sprays.";
    }

    /// <summary>Drafts are listed first in «Mis Sprays», with a pencil.</summary>
    private void UpdateDraftEntries()
    {
        foreach (var old in Library.Where(e => e.IsDraft).ToList())
        {
            Library.Remove(old);
        }

        var at = 0;
        foreach (var draft in _drafts.Values)
        {
            Library.Insert(at++, new SprayEntry(new SprayFile(draft.Name, string.Empty, 0, false))
            {
                Draft = draft,
                Thumbnail = draft.Thumbnail,
                Details = draft.EditingName is { } of ? $"Cambios sin guardar de «{of}»" : "Spray nuevo sin guardar",
            });
        }
    }

    /// <summary>Brings a draft back exactly as it was left (the current work becomes a draft in turn).</summary>
    private async Task RestoreDraftAsync(SprayDraft draft)
    {
        // Let the list finish the click that chose the draft before its rows change.
        await Task.Yield();
        StartNewSpray(draft.Name, draft.Mode);
        _restoringDraft = true;
        try
        {
            _drafts.Remove(draft.Key);
            _draftKey = draft.EditingName is null ? draft.Key : Guid.NewGuid().ToString("N");
            EditingName = draft.EditingName;
            var state = (EditorState)draft.State;
            if (draft.Gif.Count > 0)
            {
                _gif = draft.Gif;
                _gifFramesInFile = draft.GifFramesInFile;
                FillTimeline(draft.GifThumbs);
                HasTimeline = true;
                TimelineCount = draft.Gif.Count;
            }

            await RestoreStateAsync(state);
            SprayName = draft.Name;
            IsDirty = true;
            ClearHistory();
            UpdateDraftEntries();
            SelectWithoutLoading(null);
            Status = "Borrador recuperado tal como lo dejaste.";
        }
        finally
        {
            _restoringDraft = false;
        }
    }

    /// <summary>«Ver spray equipado»: scrolls «Mis Sprays» to the spray the game uses (without opening it).</summary>
    [RelayCommand]
    private void ShowEquipped()
    {
        if (Library.FirstOrDefault(e => e.IsEquipped) is { } equipped)
        {
            ScrollToEntry?.Invoke(equipped);
            _ = FlashAsync(equipped);
        }
        else
        {
            Status = "Ningún spray de la lista está equipado.";
        }
    }

    /// <summary>Asks the view to bring a row of «Mis Sprays» into sight.</summary>
    public event Action<SprayEntry>? ScrollToEntry;

    private void StartNewSpray(string name, SprayMode mode, bool keepDraft = true)
    {
        if (keepDraft)
        {
            StashDraft();
        }

        if (!_restoringDraft)
        {
            _draftKey = Guid.NewGuid().ToString("N");
        }

        _buildVersion++; // a conversion still running is dropped
        EditingName = null;
        SelectWithoutLoading(null);
        ForgetTimeline();
        _changingMode = true;
        try
        {
            Mode = mode;
        }
        finally
        {
            _changingMode = false;
        }

        Slots.Clear();
        Slots.Add(new CanvasSlot(string.Empty));
        if (mode != SprayMode.Static)
        {
            Slots.Add(new CanvasSlot(string.Empty));
        }

        SelectedSlot = Slots[0];
        _frameLayer = null;
        _textLayer = null;
        _textOnTop = true;
        _background = null;
        BackgroundChanged(rebuild: false);
        ActiveLayer = LayerKind.Image;
        OverlaysChanged(rebuild: false);
        SprayName = name;
        IsReadOnly = false;
        IsImageSelected = true;
        ClearHistory();
        WeightText = EmptyWeight;
        WeightRatio = 0;
        QualityText = string.Empty;
        QualityRatio = 0;
        ReadyText = string.Empty;
        ResultText = "Sin imagen";
        SlotsChanged();
        IsDirty = false;
    }

    private static LoadedImage Decode(string path)
    {
        LoadedImage loaded;
        try
        {
            loaded = WicImageLoader.Load(path, MaxGifFrames, sampleFps: null, GifPixelBudget);
        }
        catch (Exception ex) when (ex is NotSupportedException or FormatException or ArgumentException or InvalidOperationException or IOException or OverflowException)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, $"No se pudo leer la imagen: {ex.Message}");
        }

        return loaded with { Frames = LimitSize(loaded.Frames) };
    }

    private static IReadOnlyList<RgbaImage> LimitSize(IReadOnlyList<RgbaImage> frames)
    {
        var first = frames[0];
        var edge = Math.Max(first.Width, first.Height);
        if (edge <= MaxSourceEdge)
        {
            return frames;
        }

        var w = Math.Max(1, (int)Math.Round(first.Width * (double)MaxSourceEdge / edge));
        var h = Math.Max(1, (int)Math.Round(first.Height * (double)MaxSourceEdge / edge));
        return [.. frames.Select(f => ImageOps.Fit(f, w, h, FitMode.Stretch))];
    }

    /// <summary>Runs <paramref name="action"/> with the canvas spinner shown.</summary>
    private Task LoadingAsync(string label, Func<Task> action) => RunAsync(label, async () =>
    {
        IsLoading = true;
        try
        {
            await action();
        }
        finally
        {
            IsLoading = false;
        }
    });

    // ---------- GIF timeline ----------

    /// <summary>
    /// Shows every frame of the animation on the timeline and ticks <paramref name="selected"/> (see
    /// <see cref="FrameSelector.Representative"/>; all of them for a spray reopened from the list).
    /// </summary>
    private async Task SetTimelineAsync(IReadOnlyList<RgbaImage> frames, List<BitmapSource> thumbs, IReadOnlyList<int> selected)
    {
        _gif = frames;
        _cleaned.Clear();
        _gifBackgroundRemoved = false;
        _gifTrimmed = false;
        _gifEdits = ImageEdits.None;
        FillTimeline(thumbs);

        // The first frame shows at once, so the canvas is never empty while the chosen frames are prepared.
        var gifSlot = new CanvasSlot("GIF") { Group = GifGroup, Original = frames[0] };
        gifSlot.SetBase(frames[0], ImageEdits.None);
        gifSlot.Placement = Fit(frames[0]);
        Slots.Clear();
        Slots.Add(gifSlot);
        SelectedSlot = gifSlot;
        HasTimeline = true;
        TimelineCount = frames.Count;
        SetChecked(selected);
        await ApplyRangeAsync(fit: true);
    }

    private void FillTimeline(IReadOnlyList<BitmapSource> thumbs)
    {
        Timeline.Clear();
        for (var i = 0; i < thumbs.Count; i++)
        {
            Timeline.Add(new TimelineFrame(i, thumbs[i]) { Toggled = OnFrameToggled });
        }
    }

    /// <summary>
    /// Decoding a big GIF leaves hundreds of megabytes of large temporary buffers behind; they are handed back to Windows
    /// right away (in the background) instead of whenever the runtime gets to them.
    /// </summary>
    private static void ReleaseMemory() => _ = Task.Run(() =>
    {
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect();
    });

    private void ForgetTimeline()
    {
        var hadGif = _gif.Count > 0;
        _rangeVersion++;
        IsPreparing = false;
        _gif = [];
        _cleaned.Clear();
        _rangeFrames = [];
        _previewFrames = [];
        _gifFramesInFile = 0;
        Timeline.Clear();
        HasTimeline = false;
        TimelineCount = 0;
        TimelineText = string.Empty;
        if (hadGif)
        {
            ReleaseMemory();
        }
    }

    /// <summary>The frames of the GIF that are used (ticked), in order.</summary>
    private List<int> _checked = [];

    /// <summary>The selection bar: every frame from <paramref name="start"/> to <paramref name="end"/> is ticked, the rest unticked.</summary>
    public void SetRange(int start, int end)
    {
        if (!HasTimeline || IsReadOnly)
        {
            return;
        }

        start = Math.Clamp(start, 0, _gif.Count - 1);
        end = Math.Clamp(end, start, _gif.Count - 1);
        var range = Enumerable.Range(start, end - start + 1).ToList();
        if (range.SequenceEqual(_checked))
        {
            return;
        }

        Remember("range");
        SetChecked(range);
        SelectionChanged();
    }

    /// <summary>A click on a frame's thumbnail ticks or unticks it, like its checkbox.</summary>
    [RelayCommand]
    private void ClickTimelineFrame(TimelineFrame? frame)
    {
        if (frame is not null && !IsReadOnly)
        {
            frame.InRange = !frame.InRange; // goes through OnFrameToggled
        }
    }

    /// <summary>A checkbox of the timeline was ticked or unticked by the user.</summary>
    private void OnFrameToggled(TimelineFrame frame)
    {
        var ticked = Timeline.Where(t => t.InRange).Select(t => t.Index).ToList();
        if (IsReadOnly || ticked.Count == 0)
        {
            // Locked, or the last frame: put the tick back (an animation needs at least one frame).
            frame.Silent = true;
            frame.InRange = !frame.InRange;
            frame.Silent = false;
            if (ticked.Count == 0)
            {
                Status = "Deja al menos un fotograma marcado.";
            }

            return;
        }

        Remember("range");
        SetChecked(ticked);
        SelectionChanged();
    }

    private void SelectionChanged()
    {
        UpdateQuality();
        _buildVersion++; // a conversion of the previous selection is dropped
        IsPreparing = true;
        _ = ApplyRangeLaterAsync();
    }

    /// <summary>Ticks exactly <paramref name="frames"/> (without reporting it as a user change) and updates the bar and the text.</summary>
    private void SetChecked(IEnumerable<int> frames)
    {
        _checked = [.. frames.Where(i => i >= 0 && i < _gif.Count).Distinct().Order()];
        if (_checked.Count == 0 && _gif.Count > 0)
        {
            _checked = [0];
        }

        var set = _checked.ToHashSet();
        foreach (var t in Timeline)
        {
            t.Silent = true;
            t.InRange = set.Contains(t.Index);
            t.Silent = false;
        }

        TimelineStart = _checked.Count > 0 ? _checked[0] : 0;
        TimelineEnd = _checked.Count > 0 ? _checked[^1] : 0;
        var used = _checked.Count;
        TimelineText = string.Format(CultureInfo.CurrentCulture, "Se usarán {0} fotogramas de {1} disponibles · {2:0.0} s a 5 FPS{3}",
            used, _gif.Count, used / (double)SprayBuilder.AnimationFps,
            _gifFramesInFile > _gif.Count ? $" · el original tiene {_gifFramesInFile}, se cargaron {_gif.Count}" : string.Empty);
    }

    /// <summary>Handles fire on every pixel of a drag: the range is applied once it has been still for a moment.</summary>
    private async Task ApplyRangeLaterAsync()
    {
        var version = ++_rangeVersion;
        await Task.Delay(150);
        if (version == _rangeVersion)
        {
            await ApplyRangeAsync(fit: false);
        }
    }

    /// <summary>
    /// Prepares the chosen frames in the background (background removed, cached per frame; trimmed together) and shows at once
    /// how they will look at the resolution they will get, before the exact conversion.
    /// </summary>
    private async Task ApplyRangeAsync(bool fit)
    {
        if (!HasTimeline || Slots.Count == 0)
        {
            return;
        }

        var version = ++_rangeVersion;
        IsPreparing = true;
        try
        {
            await PrepareRangeAsync(version, fit);
        }
        finally
        {
            if (version == _rangeVersion)
            {
                IsPreparing = false;
            }
        }
    }

    private async Task PrepareRangeAsync(int version, bool fit)
    {
        var indices = _checked.ToList();
        var clean = _gifBackgroundRemoved;
        var trim = _gifTrimmed;
        var edits = _gifEdits;
        var overlays = Overlays;
        var background = _background;
        var gif = _gif;
        var slot = Slots[0];
        var previous = slot.Working;
        var placement = slot.Placement;
        var prepared = await Task.Run(() =>
        {
            var frames = new List<RgbaImage>(indices.Count);
            foreach (var i in indices)
            {
                frames.Add(clean ? CleanFrame(gif, i) : gif[i]);
            }

            IReadOnlyList<RgbaImage> ready = trim ? ImageOps.TrimTransparent(frames) : frames;
            if (!edits.IsNone)
            {
                ready = [.. ready.Select(edits.Apply)];
            }

            var keep = !fit && previous is not null && previous.Width == ready[0].Width && previous.Height == ready[0].Height;
            var rect = keep ? placement : Fit(ready[0], ImageOps.VisibleBounds(ready));
            var hasAlpha = ready.Any(f => f.HasTransparency());
            var covers = rect.Left <= 0 && rect.Top <= 0 && rect.Right >= CanvasSize && rect.Bottom >= CanvasSize;
            var plan = SprayBuilder.PlanForGame(ready.Count, (background is not null || (covers && !hasAlpha)) ? VtfFormat.Dxt1 : VtfFormat.Dxt5, DetailSize(ready[0], rect));
            // Quick look at the final resolution (without the DXT compression, which the exact build adds a moment later).
            var quick = ready.Select(f => WicImageLoader.ToBitmap(Compose(f, rect, plan.Size, overlays, background))).ToList();
            return (Ready: ready, Rect: rect, HasAlpha: hasAlpha, Quick: quick, Plan: plan);
        });

        if (version != _rangeVersion || !HasTimeline || !Slots.Contains(slot))
        {
            return;
        }

        _rangeFrames = prepared.Ready;
        _rangeHasAlpha = prepared.HasAlpha;
        slot.Original = gif[indices[0]];
        slot.SetBase(prepared.Ready[0], ImageEdits.None);
        slot.Placement = prepared.Rect;
        slot.Result = prepared.Quick[0];
        slot.SizeLabel = string.Format(CultureInfo.CurrentCulture, "{0} × {0}", prepared.Plan.Size);
        _previewFrames = prepared.Quick;
        _isStale = false;
        SlotsChanged(keepResult: true);
    }

    /// <summary>Frame <paramref name="index"/> of the GIF without its background (made once per frame).</summary>
    private RgbaImage CleanFrame(IReadOnlyList<RgbaImage> gif, int index)
    {
        lock (_cleaned)
        {
            if (ReferenceEquals(gif, _gif) && _cleaned.TryGetValue(index, out var done))
            {
                return done;
            }
        }

        var segmenter = _segmenter;
        var cleaned = BackgroundRemover.Remove([gif[index]], segmenter is null ? null : segmenter.Mask)[0];
        lock (_cleaned)
        {
            if (ReferenceEquals(gif, _gif))
            {
                _cleaned[index] = cleaned;
            }
        }

        return cleaned;
    }

    // ---------- Editing ----------

    /// <summary>The canvases an edit applies to: the selected one (a GIF is edited as a whole elsewhere).</summary>
    private List<CanvasSlot> EditTargets() => SelectedSlot.HasImage ? [SelectedSlot] : [];

    [RelayCommand]
    private Task RemoveBackground() => RunAsync("Quitando el fondo", async () =>
    {
        var targets = EditTargets();
        if (targets.Count == 0)
        {
            return;
        }

        if (BackgroundRemover.EstimateBackground(targets[0].Base!) is null)
        {
            Status = "El borde ya es transparente: no hay fondo que quitar.";
            return;
        }

        _segmenter = await EnsureSegmenterAsync();
        Status = "Quitando el fondo…";
        Remember();

        if (IsGifSlot(targets[0]))
        {
            _gifBackgroundRemoved = true;
            lock (_cleaned)
            {
                _cleaned.Clear(); // frames cleaned before the network was available are done again
            }

            await ApplyRangeAsync(fit: true);
            Status = "Fondo eliminado en los fotogramas elegidos. «Restaurar» lo devuelve.";
            return;
        }

        var source = targets.Select(s => s.Base!).ToList();
        var segmenter = _segmenter;
        var result = await Task.Run(() => BackgroundRemover.Remove(source, segmenter is null ? null : segmenter.Mask));
        if (result[0].Pixels.AsSpan().SequenceEqual(source[0].Pixels))
        {
            // The remover keeps the character first: when it cannot tell the backdrop apart without cutting into it, it
            // leaves the picture as it was.
            _undo.Pop();
            UpdateHistory();
            Status = "No se encontró un fondo que se pueda quitar sin dañar el personaje. Prueba con una imagen de fondo liso.";
            return;
        }

        ApplyWorking(targets, result, fit: true);
        Status = "Fondo eliminado. «Restaurar» lo devuelve.";
    });

    // ---------- Subject segmentation (local neural network) ----------

    /// <summary>One network for the whole app, loaded the first time «Eliminar fondo» needs it.</summary>
    private static SubjectSegmenter? s_segmenter;

    /// <summary>The network used by the current clean-up (null: colours only).</summary>
    private SubjectSegmenter? _segmenter;

    /// <summary>The user said no to the download (or it failed) this session: do not ask again until EITOX restarts.</summary>
    private static bool s_modelDeclined;

    /// <summary>The model is being downloaded: the status bar shows «Cancelar» (the page itself is disabled meanwhile).</summary>
    [ObservableProperty]
    private bool _isDownloadingModel;

    private CancellationTokenSource? _modelDownload;

    [RelayCommand]
    private void CancelModelDownload() => _modelDownload?.Cancel();

    /// <summary>
    /// The segmentation network, ready to use: loaded from disk, or downloaded once with the user's permission (only the
    /// model travels; pictures never leave the PC). Null when it is not available: the colour method is used then.
    /// </summary>
    private async Task<SubjectSegmenter?> EnsureSegmenterAsync()
    {
        if (s_segmenter is not null)
        {
            return s_segmenter;
        }

        var paths = Context.Paths;
        if (!SubjectSegmenter.IsInstalled(paths))
        {
            if (s_modelDeclined)
            {
                return null;
            }

            if (!Dialogs.Confirm("Eliminar fondo con IA",
                "Para separar bien al personaje (pelo, mechones y bordes incluidos), EITOX usa un modelo de IA que funciona en tu PC. " +
                "Se descarga una sola vez (176 MB) desde Hugging Face y queda guardado.\n\nTus imágenes nunca se envían a ningún sitio. " +
                "Si prefieres no descargarlo, se usará el método actual por colores.",
                confirmText: "Descargar (176 MB)"))
            {
                s_modelDeclined = true;
                return null;
            }

            using var cancel = new CancellationTokenSource();
            _modelDownload = cancel;
            IsDownloadingModel = true;
            try
            {
                Status = "Descargando el modelo de IA… 0 %";
                var progress = new Progress<double>(p => Status = $"Descargando el modelo de IA… {p * 100:0} %");
                await SubjectSegmenter.DownloadAsync(paths, progress, cancel.Token);
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                Status = "Descarga cancelada: se usa el método por colores.";
                return null;
            }
            catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or IOException or UnauthorizedAccessException or TimeoutException or ModLoaderException)
            {
                s_modelDeclined = true;
                Dialogs.Info("Eliminar fondo", $"No se pudo descargar el modelo de IA ({ex.Message}). Por ahora se usa el método por colores; puedes volver a intentarlo al reiniciar EITOX.");
                return null;
            }
            finally
            {
                IsDownloadingModel = false;
                _modelDownload = null;
            }
        }

        try
        {
            Status = "Cargando el modelo de IA…";
            s_segmenter = await Task.Run(() => SubjectSegmenter.Open(SubjectSegmenter.ModelPath(paths)));
        }
        catch (Exception ex) when (ex is Microsoft.ML.OnnxRuntime.OnnxRuntimeException or IOException or UnauthorizedAccessException or DllNotFoundException or ModLoaderException)
        {
            s_modelDeclined = true;
            Status = $"No se pudo cargar el modelo de IA ({ex.Message}); se usa el método por colores.";
            return null;
        }

        return s_segmenter;
    }

    [RelayCommand]
    private Task Restore()
    {
        var targets = EditTargets();
        if (targets.Count == 0)
        {
            return Task.CompletedTask;
        }

        Remember();
        // The flat background only makes sense behind a cut-out: going back to the original picture removes it too.
        _background = null;
        BackgroundChanged(rebuild: false);
        if (IsGifSlot(targets[0]))
        {
            _gifBackgroundRemoved = false;
            _gifTrimmed = false;
            _gifEdits = ImageEdits.None;
            SyncSliders();
            return ApplyRangeAsync(fit: true);
        }

        foreach (var s in targets)
        {
            s.SetBase(s.Original ?? s.Base, ImageEdits.None);
        }

        ApplyWorking(targets, [.. targets.Select(s => s.Base!)], fit: true);
        SyncSliders();
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task Trim()
    {
        var targets = EditTargets();
        if (targets.Count == 0)
        {
            return Task.CompletedTask;
        }

        Remember();
        if (IsGifSlot(targets[0]))
        {
            _gifTrimmed = true;
            return ApplyRangeAsync(fit: true);
        }

        var source = targets.Select(s => s.Base!).ToList();
        var trimmed = ImageOps.TrimTransparent(source);
        if (trimmed[0].Width == source[0].Width && trimmed[0].Height == source[0].Height)
        {
            _undo.Pop(); // nothing changed after all
            UpdateHistory();
            Status = "No hay márgenes transparentes que recortar.";
            return Task.CompletedTask;
        }

        ApplyWorking(targets, trimmed, fit: true);
        return Task.CompletedTask;
    }

    /// <summary>New base pictures for <paramref name="targets"/> (their edits stay); with <paramref name="fit"/> they are fitted again.</summary>
    private void ApplyWorking(List<CanvasSlot> targets, IReadOnlyList<RgbaImage> images, bool fit)
    {
        var before = targets[0].Working!;
        for (var i = 0; i < targets.Count; i++)
        {
            targets[i].SetBase(images[i]);
        }

        var after = targets[0].Working!;
        var sameSize = before.Width == after.Width && before.Height == after.Height;
        var placement = fit || !sameSize ? Fit(after) : targets[0].Placement;
        foreach (var target in targets)
        {
            target.Placement = placement;
        }

        SlotsChanged();
    }

    /// <summary>
    /// «Eliminar Imagen»: empties the selected canvas (the whole GIF when it is one) and forgets the image. With nothing
    /// left the creator goes back to its initial state.
    /// </summary>
    [RelayCommand]
    private void ClearImage()
    {
        EndGesture();
        if (IsGifSlot(SelectedSlot))
        {
            StartNewSpray(string.Empty, SprayMode.Animated, keepDraft: false);
        }
        else
        {
            Remember();
            SelectedSlot.Clear();
        }

        if (Slots.All(s => !s.HasImage))
        {
            _buildVersion++; // a conversion still running is dropped
            EditingName = null;
            _isStale = false;
            IsBuilding = false;
            IsOverLimit = false;
            ResultText = "Sin imagen";
            ResultHint = string.Empty;
            SprayName = string.Empty;
            SelectWithoutLoading(null);
            _frameLayer = null;
            _textLayer = null;
            _background = null;
            BackgroundChanged(rebuild: false);
            ActiveLayer = LayerKind.Image;
            OverlaysChanged(rebuild: false);
            Status = "Lienzo vacío.";
        }

        SlotsChanged();
    }

    /// <summary>«Ajustar» for one picture: see <see cref="Fit(RgbaImage, ValueTuple{int, int, int, int}?)"/>.</summary>
    private static Rect Fit(RgbaImage image) => Fit(image, ImageOps.VisibleBounds(image));

    /// <summary>
    /// «Ajustar»: what the picture shows (<paramref name="content"/>, its visible area) centred on the canvas at the largest
    /// size that fits without cutting or stretching it (see <see cref="ImageOps.FitContent"/>).
    /// </summary>
    private static Rect Fit(RgbaImage image, (int X, int Y, int Width, int Height)? content)
    {
        var (x, y, w, h) = ImageOps.FitContent(image.Width, image.Height, content, CanvasSize);
        return new Rect(x, y, w, h);
    }

    /// <summary>«Ajustar»: fits again what the picture shows (all the chosen frames of a GIF together).</summary>
    [RelayCommand]
    private void FitImage()
    {
        if (!CanEdit)
        {
            return;
        }

        var r = IsGifSlot(SelectedSlot) && _rangeFrames.Count > 0
            ? Fit(_rangeFrames[0], ImageOps.VisibleBounds(_rangeFrames))
            : Fit(SelectedSlot.Working!);
        if (r == SelectedSlot.Placement)
        {
            Status = "La imagen ya está ajustada al lienzo.";
            return;
        }

        Remember();
        PlaceImage(r);
        Status = "Imagen ajustada al lienzo.";
    }

    /// <summary>«Rotar»: a quarter turn to the right; the picture is fitted again (its proportions change).</summary>
    [RelayCommand]
    private Task Rotate() => ChangeEditsAsync(e => e.RotatedRight(), refit: true, "Imagen girada.");

    /// <summary>«Voltear»: mirror image, left to right.</summary>
    [RelayCommand]
    private Task Mirror() => ChangeEditsAsync(e => e.Mirrored(), refit: false, "Imagen volteada.");

    /// <summary>«Restablecer ajustes»: light, colour and sharpness back to neutral (turns, mirror and text stay).</summary>
    [RelayCommand]
    private Task ResetAdjustments() => ChangeEditsAsync(e => e.WithoutColor(), refit: false, "Ajustes restablecidos.");

    /// <summary>
    /// «Texto»: adds a text layer (white letters with a dark outline) across the lower part of the canvas. With a text
    /// already there it selects it, and the «Texto» panel edits its words, size and colour.
    /// </summary>
    [RelayCommand]
    private void AddText()
    {
        if (!CanEdit)
        {
            return;
        }

        if (_textLayer is not null)
        {
            ActiveLayer = LayerKind.Text;
            IsImageSelected = true;
            Status = "Texto seleccionado: cámbialo en el panel «Texto».";
            return;
        }

        var text = CleanText(Dialogs.Prompt("Añadir texto", "Escribe el texto del spray. Luego puedes moverlo, cambiar su tamaño y su color.", "Tu texto"));
        if (text.Length == 0)
        {
            return;
        }

        var stamp = TextStamp.Render(text, DefaultTextColor);
        var w = CanvasSize * 0.8;
        var h = w * stamp.Height / stamp.Width;
        if (h > CanvasSize * 0.22)
        {
            h = CanvasSize * 0.22;
            w = h * stamp.Width / stamp.Height;
        }

        Remember();
        _textLayer = new SprayOverlay(LayerKind.Text, stamp, new Rect((CanvasSize - w) / 2, CanvasSize - h - 14, w, h), text, Color: DefaultTextColor);
        ActiveLayer = LayerKind.Text;
        IsImageSelected = true;
        OverlaysChanged();
        Status = "Texto añadido: arrástralo, usa las esquinas o el panel «Texto» para cambiarlo.";
    }

    private const string DefaultTextColor = "#FFFFFF";

    private static string CleanText(string? text)
    {
        text = (text ?? string.Empty).Trim();
        return text.Length > 40 ? text[..40] : text;
    }

    /// <summary>Colours offered for the text; «Otro» takes any #RRGGBB.</summary>
    public IReadOnlyList<TextColorChoice> TextColors { get; } =
    [
        new("Blanco", "#FFFFFF"), new("Negro", "#141418"), new("Rojo", "#EB1E28"), new("Amarillo", "#FADC14"),
        new("Rosa", "#F53CA0"), new("Azul", "#1E50F0"), new("Verde", "#28D246"), new("Cian", "#14DCEB"),
        new("Morado", "#8C32E6"), new("Naranja", "#FF8C14"),
    ];

    /// <summary>The «Texto» panel shows while the text layer is selected.</summary>
    public bool IsTextSelected => ActiveLayer == LayerKind.Text && _textLayer is not null && !IsReadOnly;

    /// <summary>Words of the text being edited in the panel (applied with Enter or when the box loses focus).</summary>
    [ObservableProperty]
    private string _textContent = string.Empty;

    /// <summary>Height of the text on the 256 px canvas, e.g. «48 px».</summary>
    public string TextSizeLabel => _textLayer is { } t ? $"{Math.Round(t.Placement.Height)} px" : string.Empty;

    /// <summary>Colour of the text, for the panel's swatch.</summary>
    public string TextColorHex => _textLayer?.Color ?? DefaultTextColor;

    /// <summary>«Otro» colour typed by the user (#RRGGBB).</summary>
    [ObservableProperty]
    private string _customTextColor = string.Empty;

    /// <summary>Rewrites the text with <paramref name="text"/> and <paramref name="color"/>, keeping its height and centre.</summary>
    private void RedrawText(string text, string color, string done)
    {
        if (_textLayer is not { } current || IsReadOnly)
        {
            return;
        }

        if (text == current.Text && string.Equals(color, current.Color, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var stamp = TextStamp.Render(text, color);
        var h = current.Placement.Height;
        var w = h * stamp.Width / stamp.Height;
        var cx = current.Placement.X + (current.Placement.Width / 2);
        Remember();
        _textLayer = current with { Image = stamp, Placement = new Rect(cx - (w / 2), current.Placement.Y, w, h), Text = text, Color = color };
        OverlaysChanged();
        Status = done;
    }

    /// <summary>Enter (or leaving the box) in the panel: the new words.</summary>
    [RelayCommand]
    private void ApplyTextContent()
    {
        var text = CleanText(TextContent);
        if (text.Length == 0 || _textLayer is null)
        {
            TextContent = _textLayer?.Text ?? string.Empty; // an empty text is removed with ✕, not by emptying the box
            return;
        }

        RedrawText(text, _textLayer.Color, "Texto cambiado.");
    }

    [RelayCommand]
    private void SetTextColor(TextColorChoice? choice)
    {
        if (choice is not null && _textLayer is not null)
        {
            RedrawText(_textLayer.Text, choice.Hex, $"Texto en {choice.Name.ToLowerInvariant()}.");
        }
    }

    /// <summary>«Otro»: any colour as #RRGGBB.</summary>
    [RelayCommand]
    private void ApplyCustomTextColor()
    {
        var hex = CustomTextColor.Trim();
        if (!hex.StartsWith('#'))
        {
            hex = "#" + hex;
        }

        if (_textLayer is null || !TextStamp.TryParseColor(hex, out _))
        {
            Status = "Escribe el color como #RRGGBB, por ejemplo #FF8800.";
            return;
        }

        RedrawText(_textLayer.Text, hex.ToUpperInvariant(), "Color del texto cambiado.");
    }

    /// <summary>− / + of the panel: the text 10 % smaller or larger, around its centre.</summary>
    [RelayCommand]
    private void TextSmaller() => ResizeText(1 / 1.1);

    [RelayCommand]
    private void TextBigger() => ResizeText(1.1);

    private void ResizeText(double factor)
    {
        if (_textLayer is not { } text || IsReadOnly)
        {
            return;
        }

        Remember("text-size");
        var r = text.Placement;
        ActiveLayer = LayerKind.Text;
        SetSelectedRect(r.X + (r.Width * (1 - factor) / 2), r.Y + (r.Height * (1 - factor) / 2), r.Width * factor, r.Height * factor);
    }

    // ---------- Frame ----------

    private readonly Dictionary<string, RgbaImage> _frameCache = [];

    /// <summary>Side the frames are drawn at (sharp up to the largest spray).</summary>
    private const int FrameSide = 1024;

    /// <summary>«Agregar marco»: the RGB frames.</summary>
    public IReadOnlyList<FrameChoice> RgbFrames => _rgbFrames ??= [.. SprayFrames.Rgb.Select(MakeChoice)];

    /// <summary>«Agregar marco»: the solid colours.</summary>
    public IReadOnlyList<FrameChoice> SolidFrames => _solidFrames ??= [.. SprayFrames.Solids.Select(MakeChoice)];

    private IReadOnlyList<FrameChoice>? _rgbFrames;
    private IReadOnlyList<FrameChoice>? _solidFrames;

    private static FrameChoice MakeChoice(FrameStyle style) => new(style, WicImageLoader.ToBitmap(SprayFrames.Render(style, 56)));

    /// <summary>Puts the chosen frame over the picture as its own layer; another frame replaces it, keeping its place and size.</summary>
    [RelayCommand]
    private async Task SetFrame(FrameChoice? choice)
    {
        if (choice is null || !CanEdit)
        {
            return;
        }

        if (!_frameCache.TryGetValue(choice.Style.Id, out var image))
        {
            image = await Task.Run(() => SprayFrames.Render(choice.Style, FrameSide));
            _frameCache[choice.Style.Id] = image;
        }

        Remember();
        var placement = _frameLayer?.Placement ?? new Rect(0, 0, CanvasSize, CanvasSize);
        _frameLayer = new SprayOverlay(LayerKind.Frame, image, placement, FrameId: choice.Style.Id);
        ActiveLayer = LayerKind.Frame;
        IsImageSelected = true;
        OverlaysChanged();
        Status = $"Marco «{choice.Style.Name}» puesto. Arrástralo o usa las esquinas para ajustarlo un poco.";
    }

    // ---------- Layers ----------

    private SprayOverlay? _frameLayer;
    private SprayOverlay? _textLayer;

    /// <summary>The layer that is moved and scaled on the canvas.</summary>
    [ObservableProperty]
    private LayerKind _activeLayer = LayerKind.Image;

    partial void OnActiveLayerChanged(LayerKind value)
    {
        RefreshLayers();
        NotifySelection();
        SyncTextPanel();
    }

    /// <summary>«Capas», top first: Texto, Marco, Imagen (only those there are).</summary>
    public ObservableCollection<LayerItem> Layers { get; } = [];

    /// <summary>Frame and text drawn over the canvas while editing (the compressed result already includes them).</summary>
    [ObservableProperty]
    private BitmapSource? _frameBitmap;

    [ObservableProperty]
    private Rect _frameRect;

    [ObservableProperty]
    private BitmapSource? _textBitmap;

    [ObservableProperty]
    private Rect _textRect;

    private SprayOverlay? Overlay(LayerKind kind) => kind switch { LayerKind.Frame => _frameLayer, LayerKind.Text => _textLayer, _ => null };

    /// <summary>The text is drawn over the frame (the usual order); «Bajar» puts it under the frame.</summary>
    private bool _textOnTop = true;

    /// <summary>Visible frame and text, in drawing order (bottom first): what the canvas shows and the spray gets.</summary>
    private IReadOnlyList<SprayOverlay> Overlays =>
        [.. (_textOnTop ? new[] { _frameLayer, _textLayer } : [_textLayer, _frameLayer]).OfType<SprayOverlay>().Where(o => o.Visible)];

    /// <summary>Canvas order of the text picture: over or under the frame.</summary>
    public int TextZIndex => _textOnTop ? 2 : 0;

    /// <summary>The frame or the text changed: refresh their pictures on the canvas, the «Capas» panel and the spray.</summary>
    private void OverlaysChanged(bool rebuild = true)
    {
        if (_frameLayer?.Image is { } fi && !ReferenceEquals(_shownFrame, fi))
        {
            _shownFrame = fi;
            FrameBitmap = WicImageLoader.ToBitmap(ImageOps.Fit(fi, 512, 512, FitMode.Stretch));
        }
        else if (_frameLayer is null)
        {
            _shownFrame = null;
            FrameBitmap = null;
        }

        if (_textLayer?.Image is { } ti && !ReferenceEquals(_shownText, ti))
        {
            _shownText = ti;
            TextBitmap = WicImageLoader.ToBitmap(ti);
        }
        else if (_textLayer is null)
        {
            _shownText = null;
            TextBitmap = null;
        }

        if (_frameLayer is { Visible: false })
        {
            FrameBitmap = null;
            _shownFrame = null;
        }

        if (_textLayer is { Visible: false })
        {
            TextBitmap = null;
            _shownText = null;
        }

        FrameRect = _frameLayer?.Placement ?? Rect.Empty;
        TextRect = _textLayer?.Placement ?? Rect.Empty;
        OnPropertyChanged(nameof(TextZIndex));
        RefreshLayers();
        NotifySelection();
        SyncTextPanel();
        if (rebuild)
        {
            IsDirty = true;
            ScheduleBuild();
        }
    }

    private RgbaImage? _shownFrame;
    private RgbaImage? _shownText;

    private void RefreshLayers()
    {
        // Top first, as they are stacked; the text and the frame can swap places when both exist.
        var both = _textLayer is not null && _frameLayer is not null;
        var overlays = new List<LayerItem>();
        if (_textLayer is { } text)
        {
            overlays.Add(new LayerItem(LayerKind.Text, $"Texto «{text.Text}»", "\uE8D2")
            {
                IsVisible = text.Visible, CanMoveUp = both && !_textOnTop, CanMoveDown = both && _textOnTop,
            });
        }

        if (_frameLayer is { } frame)
        {
            var row = new LayerItem(LayerKind.Frame, $"Marco · {SprayFrames.Find(frame.FrameId)?.Name ?? "marco"}", "\uE7FB")
            {
                IsVisible = frame.Visible, CanMoveUp = both && _textOnTop, CanMoveDown = both && !_textOnTop,
            };
            if (_textOnTop)
            {
                overlays.Add(row);
            }
            else
            {
                overlays.Insert(0, row);
            }
        }

        var rows = overlays;
        rows.Add(new LayerItem(LayerKind.Image, HasTimeline ? "Imagen (GIF)" : "Imagen", "\uEB9F"));
        Layers.Clear();
        foreach (var row in rows)
        {
            row.IsSelected = row.Kind == ActiveLayer;
            Layers.Add(row);
        }

        OnPropertyChanged(nameof(HasOverlays));
    }

    /// <summary>The «Capas» panel shows once there is more than the picture.</summary>
    public bool HasOverlays => _frameLayer is not null || _textLayer is not null;

    /// <summary>A row of «Capas» was clicked: that layer is the one moved and scaled.</summary>
    [RelayCommand]
    private void SelectLayer(LayerItem? item)
    {
        if (item is null)
        {
            return;
        }

        ActiveLayer = item.Kind;
        IsImageSelected = true;
    }

    /// <summary>✕ of a row of «Capas» (or the Supr key): removes only the frame or the text.</summary>
    [RelayCommand]
    private void DeleteLayer(LayerItem? item)
    {
        var kind = item?.Kind ?? ActiveLayer;
        if (IsReadOnly || Overlay(kind) is null)
        {
            return;
        }

        Remember();
        if (kind == LayerKind.Frame)
        {
            _frameLayer = null;
        }
        else
        {
            _textLayer = null;
        }

        ActiveLayer = LayerKind.Image;
        OverlaysChanged();
        Status = kind == LayerKind.Frame ? "Marco quitado." : "Texto quitado.";
    }

    /// <summary>✎ of the text row: selects the text, whose panel edits it.</summary>
    [RelayCommand]
    private void EditText() => AddText();

    /// <summary>The eye of a frame or text row: hides it (it stays in the list, the spray is saved without it) or shows it.</summary>
    [RelayCommand]
    private void ToggleLayerVisibility(LayerItem? item)
    {
        if (item is null || IsReadOnly || Overlay(item.Kind) is not { } overlay)
        {
            return;
        }

        Remember();
        var changed = overlay with { Visible = !overlay.Visible };
        if (item.Kind == LayerKind.Frame)
        {
            _frameLayer = changed;
        }
        else
        {
            _textLayer = changed;
        }

        if (!changed.Visible && ActiveLayer == item.Kind)
        {
            ActiveLayer = LayerKind.Image;
        }

        OverlaysChanged();
        Status = changed.Visible ? $"{item.Name} visible." : $"{item.Name} oculto: no se guardará en el spray mientras esté oculto.";
    }

    /// <summary>↑ / ↓ of a row: the text over or under the frame.</summary>
    [RelayCommand]
    private void MoveLayerUp(LayerItem? item) => SwapTextAndFrame(item, up: true);

    [RelayCommand]
    private void MoveLayerDown(LayerItem? item) => SwapTextAndFrame(item, up: false);

    private void SwapTextAndFrame(LayerItem? item, bool up)
    {
        if (item is null || IsReadOnly || _textLayer is null || _frameLayer is null)
        {
            return;
        }

        var textOnTop = (item.Kind == LayerKind.Text) == up;
        if (textOnTop == _textOnTop)
        {
            return;
        }

        Remember();
        _textOnTop = textOnTop;
        OverlaysChanged();
        Status = _textOnTop ? "El texto va encima del marco." : "El texto va debajo del marco.";
    }

    /// <summary>The «Texto» panel follows the text layer (and the selection).</summary>
    private void SyncTextPanel()
    {
        TextContent = _textLayer?.Text ?? string.Empty;
        OnPropertyChanged(nameof(IsTextSelected));
        OnPropertyChanged(nameof(TextSizeLabel));
        OnPropertyChanged(nameof(TextColorHex));
    }

    /// <summary>
    /// «Deshacer todos los cambios»: back to the original picture alone, fitted to the canvas: no background removal, trimming,
    /// adjustments, turns, text or frame. It asks first, and «Deshacer» brings everything back.
    /// </summary>
    [RelayCommand]
    private async Task ResetAll()
    {
        if (!CanEdit)
        {
            return;
        }

        if (!Dialogs.Confirm("Deshacer todos los cambios",
            "Se quitan el fondo eliminado y el color de fondo, los recortes, los ajustes, los giros, el texto y el marco: queda solo la imagen original, ajustada al lienzo.\n\nSi te arrepientes, «Deshacer» (Ctrl+Z) lo devuelve.",
            danger: true, confirmText: "Deshacer todo"))
        {
            return;
        }

        Remember();
        _frameLayer = null;
        _textLayer = null;
        _textOnTop = true;
        _background = null;
        BackgroundChanged(rebuild: false);
        ActiveLayer = LayerKind.Image;
        OverlaysChanged(rebuild: false);
        if (HasTimeline)
        {
            _gifBackgroundRemoved = false;
            _gifTrimmed = false;
            _gifEdits = ImageEdits.None;
            SyncSliders();
            await ApplyRangeAsync(fit: true);
        }
        else
        {
            foreach (var slot in Slots.Where(s => s.HasImage))
            {
                slot.SetBase(slot.Original ?? slot.Base, ImageEdits.None);
                slot.Placement = Fit(slot.Working!);
            }

            SyncSliders();
            SlotsChanged();
        }

        Status = "Todos los cambios deshechos: queda la imagen original.";
    }

    // ---------- Selection rectangle (the active layer) ----------

    /// <summary>Rectangle of the active layer on the canvas: what the outline and the corner handles show.</summary>
    private Rect SelectedRect => Overlay(ActiveLayer) is { Visible: true } o ? o.Placement : new Rect(ImageLeft, ImageTop, ImageWidth, ImageHeight);

    public double SelLeft => SelectedRect.X;
    public double SelTop => SelectedRect.Y;
    public double SelWidth => SelectedRect.Width;
    public double SelHeight => SelectedRect.Height;
    public double SelRight => SelectedRect.Right;
    public double SelBottom => SelectedRect.Bottom;

    private void NotifySelection()
    {
        OnPropertyChanged(nameof(SelLeft));
        OnPropertyChanged(nameof(SelTop));
        OnPropertyChanged(nameof(SelWidth));
        OnPropertyChanged(nameof(SelHeight));
        OnPropertyChanged(nameof(SelRight));
        OnPropertyChanged(nameof(SelBottom));
    }

    partial void OnImageLeftChanged(double value) => NotifySelection();
    partial void OnImageTopChanged(double value) => NotifySelection();
    partial void OnImageWidthChanged(double value) => NotifySelection();
    partial void OnImageHeightChanged(double value) => NotifySelection();

    /// <summary>
    /// Moves or scales the active layer. The picture keeps its rules (always reachable on the canvas); the frame may stick
    /// out or come in a little (80–125 % of the canvas, its centre at most 32 px off); the text stays reachable.
    /// </summary>
    private void SetSelectedRect(double left, double top, double width, double height)
    {
        switch (ActiveLayer)
        {
            case LayerKind.Frame when _frameLayer is { } frame:
                var side = Math.Clamp(width, CanvasSize * 0.8, CanvasSize * 1.25);
                var scale = side / width;
                var cx = Math.Clamp(left + (width / 2), (CanvasSize / 2) - 32, (CanvasSize / 2) + 32);
                var cy = Math.Clamp(top + (height / 2), (CanvasSize / 2) - 32, (CanvasSize / 2) + 32);
                _frameLayer = frame with { Placement = new Rect(cx - (side / 2), cy - (height * scale / 2), side, height * scale) };
                OverlaysChanged();
                break;
            case LayerKind.Text when _textLayer is { } text:
                width = Math.Clamp(width, 16, CanvasSize * 2);
                height = width * text.Placement.Height / text.Placement.Width;
                left = Math.Clamp(left, KeepOnCanvas - width, CanvasSize - KeepOnCanvas);
                top = Math.Clamp(top, KeepOnCanvas - height, CanvasSize - KeepOnCanvas);
                _textLayer = text with { Placement = new Rect(left, top, width, height) };
                OverlaysChanged();
                break;
            default:
                SetRect(left, top, width, height);
                break;
        }
    }

    /// <summary>The edits of the selected canvas (of the whole GIF when it is one).</summary>
    private ImageEdits CurrentEdits => IsGifSlot(SelectedSlot) ? _gifEdits : SelectedSlot.Edits;

    /// <summary>The sliders show the edits of the canvas being edited.</summary>
    private void SyncSliders()
    {
        var e = SelectedSlot is null ? ImageEdits.None : CurrentEdits;
        _syncingEdits = true;
        try
        {
            Brightness = e.Brightness;
            Contrast = e.Contrast;
            Saturation = e.Saturation;
            Exposure = e.Exposure;
            Sharpness = e.Sharpness;
        }
        finally
        {
            _syncingEdits = false;
        }
    }

    /// <summary>A slider moved: one undo step per drag, applied a moment after it stops.</summary>
    private void SliderChanged()
    {
        if (_syncingEdits || !CanEdit)
        {
            return;
        }

        Remember("adjust");
        _ = ApplySlidersLaterAsync(++_editsVersion);
    }

    private async Task ApplySlidersLaterAsync(int version)
    {
        await Task.Delay(120);
        if (version == _editsVersion)
        {
            await ApplyEditsAsync(CurrentEdits with { Brightness = Brightness, Contrast = Contrast, Saturation = Saturation, Exposure = Exposure, Sharpness = Sharpness }, refit: false);
        }
    }

    private async Task ChangeEditsAsync(Func<ImageEdits, ImageEdits> change, bool refit, string done)
    {
        if (!CanEdit)
        {
            return;
        }

        Remember();
        await ApplyEditsAsync(change(CurrentEdits), refit);
        SyncSliders();
        Status = done;
    }

    /// <summary>Applies <paramref name="edits"/> to the selected canvas (to every chosen frame of a GIF) in the background.</summary>
    private async Task ApplyEditsAsync(ImageEdits edits, bool refit)
    {
        var version = ++_editsVersion;
        if (IsGifSlot(SelectedSlot))
        {
            _gifEdits = edits;
            await ApplyRangeAsync(fit: refit);
            return;
        }

        var slot = SelectedSlot;
        if (slot.Base is not { } source)
        {
            return;
        }

        var working = await Task.Run(() => edits.Apply(source));
        if (version != _editsVersion || !ReferenceEquals(slot.Base, source))
        {
            return; // a newer change or another picture meanwhile
        }

        var before = slot.Placement;
        var previous = slot.Working;
        slot.SetBase(source, edits, working);
        slot.Placement = refit || previous is null ? Fit(working) : KeepInPlace(before, previous, working);
        SlotsChanged();
    }

    /// <summary>
    /// Where to put <paramref name="after"/> so what it shows stays where <paramref name="before"/>'s content was on the canvas
    /// (mirroring a figure that is off-centre in its picture would otherwise move it). A different size is fitted again.
    /// </summary>
    private static Rect KeepInPlace(Rect placement, RgbaImage before, RgbaImage after)
    {
        if (before.Width != after.Width || before.Height != after.Height)
        {
            return Fit(after);
        }

        var b = ImageOps.VisibleBounds(before) ?? (0, 0, before.Width, before.Height);
        var a = ImageOps.VisibleBounds(after) ?? (0, 0, after.Width, after.Height);
        var scale = placement.Width / before.Width;
        var dx = ((b.X + (b.Width / 2.0)) - (a.X + (a.Width / 2.0))) * scale;
        var dy = ((b.Y + (b.Height / 2.0)) - (a.Y + (a.Height / 2.0))) * scale;
        return new Rect(placement.X + dx, placement.Y + dy, placement.Width, placement.Height);
    }

    /// <summary>Puts the image (and the other frames of its GIF) at <paramref name="r"/>, as it is (no clamping).</summary>
    private void PlaceImage(Rect r)
    {
        ImageLeft = r.X;
        ImageTop = r.Y;
        ImageWidth = r.Width;
        ImageHeight = r.Height;
        foreach (var slot in SelectedSlot.Group != 0 ? Slots.Where(s => s.Group == SelectedSlot.Group) : [SelectedSlot])
        {
            slot.Placement = r;
        }

        ScheduleBuild();
    }

    // ---------- Canvas gestures (called by the view; coordinates in canvas pixels) ----------

    public void BeginGesture()
    {
        _gestureStart = SelectedRect;
        IsGesturing = HasImage && !IsReadOnly;
        _gestureState = IsGesturing ? SaveState() : null;
    }

    public void EndGesture()
    {
        IsGesturing = false;
        ShowSnap(null, null);
        if (_gestureState is { } before && SelectedRect != _gestureStart)
        {
            _undo.Push(before);
            _redo.Clear();
            _lastRememberKind = string.Empty;
            IsDirty = true;
            UpdateHistory();
        }

        _gestureState = null;
    }

    private void ShowSnap(double? x, double? y)
    {
        ShowSnapX = x is not null;
        SnapX = x ?? 0;
        ShowSnapY = y is not null;
        SnapY = y ?? 0;
    }

    /// <summary>
    /// Moves the image by the total drag since <see cref="BeginGesture"/>. With <paramref name="snap"/> its edges or centre
    /// stick to the canvas guides (edges, thirds, centre) when they come close.
    /// </summary>
    public void MoveBy(double dx, double dy, bool snap = true)
    {
        if (!HasImage || IsReadOnly)
        {
            return;
        }

        var x = _gestureStart.X + dx;
        var y = _gestureStart.Y + dy;
        double? gx = null, gy = null;
        if (snap)
        {
            (x, gx) = CanvasSnap.SnapSpan(x, _gestureStart.Width, CanvasSize);
            (y, gy) = CanvasSnap.SnapSpan(y, _gestureStart.Height, CanvasSize);
        }

        ShowSnap(gx, gy);
        SetSelectedRect(x, y, _gestureStart.Width, _gestureStart.Height);
    }

    /// <summary>Scales from a corner (0 top-left, 1 top-right, 2 bottom-right, 3 bottom-left) keeping the aspect ratio; the opposite corner stays put.</summary>
    public void ResizeCorner(int corner, Point at, bool snap = true)
    {
        if (!HasImage || IsReadOnly)
        {
            return;
        }

        var s = _gestureStart;
        var left = corner is 0 or 3;
        var top = corner is 0 or 1;
        var anchorX = left ? s.Right : s.Left;
        var anchorY = top ? s.Bottom : s.Top;
        var f = Math.Max(Math.Abs(at.X - anchorX) / s.Width, Math.Abs(at.Y - anchorY) / s.Height);
        f = ClampScale(s.Width, f);
        double? gx = null, gy = null;
        if (snap)
        {
            // The moving edges are pulled onto a nearby guide; the closer of the two sets the scale (aspect ratio kept).
            var hx = CanvasSnap.SnapEdge(left ? anchorX - (s.Width * f) : anchorX + (s.Width * f), anchorX, CanvasSize);
            var hy = CanvasSnap.SnapEdge(top ? anchorY - (s.Height * f) : anchorY + (s.Height * f), anchorY, CanvasSize);
            if (hx is { } sx && (hy is null || sx.Distance <= hy.Value.Distance))
            {
                f = ClampScale(s.Width, Math.Abs(sx.Guide - anchorX) / s.Width);
                gx = sx.Guide;
            }
            else if (hy is { } sy)
            {
                f = ClampScale(s.Width, Math.Abs(sy.Guide - anchorY) / s.Height);
                gy = sy.Guide;
            }
        }

        ShowSnap(gx, gy);
        var w = s.Width * f;
        var h = s.Height * f;
        SetSelectedRect(left ? anchorX - w : anchorX, top ? anchorY - h : anchorY, w, h);
    }

    /// <summary>Mouse wheel: scales around the pointer.</summary>
    public void ZoomAt(Point at, double factor)
    {
        if (!HasImage || IsReadOnly)
        {
            return;
        }

        Remember("zoom");
        var r = SelectedRect;
        var f = ClampScale(r.Width, factor);
        SetSelectedRect(at.X - ((at.X - r.X) * f), at.Y - ((at.Y - r.Y) * f), r.Width * f, r.Height * f);
    }

    /// <summary>Keeps the image between 8 px and 8 canvases wide (or as wide as «Ajustar» left it, for a small figure in a large transparent picture).</summary>
    private static double ClampScale(double width, double factor) => Math.Clamp(width * factor, 8, Math.Max(CanvasSize * 8, width)) / width;

    /// <summary>Pixels of the image that always stay on the canvas, so it can never be dragged out of reach.</summary>
    private const double KeepOnCanvas = 24;

    private void SetRect(double left, double top, double width, double height)
    {
        left = Math.Clamp(left, KeepOnCanvas - width, CanvasSize - KeepOnCanvas);
        top = Math.Clamp(top, KeepOnCanvas - height, CanvasSize - KeepOnCanvas);
        ImageLeft = left;
        ImageTop = top;
        ImageWidth = width;
        ImageHeight = height;
        var r = new Rect(left, top, width, height);
        foreach (var slot in SelectedSlot.Group != 0 ? Slots.Where(s => s.Group == SelectedSlot.Group) : [SelectedSlot])
        {
            slot.Placement = r;
        }

        ScheduleBuild();
    }

    // ---------- Conversion ----------

    private sealed record SlotInput(RgbaImage? Image, Rect Placement);

    /// <param name="GifFrames">«GIF / Animado» from a GIF: the chosen frames, all laid out with the first canvas's placement.</param>
    /// <param name="Overlays">Frame and text, drawn over every canvas (every frame, every distance).</param>
    private sealed record BuildInput(SprayMode Mode, IReadOnlyList<SlotInput> Slots, IReadOnlyList<RgbaImage>? GifFrames, bool Opaque, string Name, IReadOnlyList<SprayOverlay> Overlays, string? Background);

    /// <param name="Results">Per canvas, what the game will show (null for empty canvases) and its resolution.</param>
    /// <param name="Frames">Animations: every frame as the game will show it, for the 5 FPS preview.</param>
    /// <param name="SourceFrames">Frames the build was asked for (the file may hold fewer if they did not fit).</param>
    /// <param name="Detail">Side at which the pictures keep all their detail: the quality is the size reached against it.</param>
    private sealed record BuildOutput(SprayResult Spray, bool Empty, IReadOnlyList<(BitmapSource Image, int Size)?> Results, IReadOnlyList<BitmapSource> Frames, string? Missing, int SourceFrames, int Detail);

    // ---------- «Fondo»: a flat colour behind the picture ----------

    /// <summary>
    /// Flat colour composed behind the picture (#RRGGBB), or null for transparent. It is a layer of the composition only:
    /// the cut-out picture and its transparency stay as they are, so changing or removing the colour never re-processes
    /// or degrades anything. It applies to every canvas and frame of the spray.
    /// </summary>
    private string? _background;

    public const string WhiteBackground = "#FFFFFF";
    public const string BlackBackground = "#000000";

    /// <summary>Colours of «Elegir color» (any other one via the colour strip or #RRGGBB).</summary>
    public IReadOnlyList<TextColorChoice> BackgroundColors { get; } =
    [
        new("Rosa", "#F53CA0"), new("Rosa pastel", "#FFB6D9"), new("Rojo", "#E01E2B"), new("Naranja", "#FF8C14"),
        new("Amarillo", "#FADC14"), new("Verde", "#28C850"), new("Menta", "#8FF0C8"), new("Cian", "#14D2EB"),
        new("Azul", "#1E50F0"), new("Azul cielo", "#9CCBFF"), new("Morado", "#8C32E6"), new("Lila", "#C9A8FF"),
        new("Gris", "#808080"), new("Marrón", "#7A4A28"),
    ];

    /// <summary>
    /// «Fondo» is offered once the picture has something transparent to fill (after «Eliminar fondo», a transparent PNG
    /// or a picture that does not cover the canvas). It stays available while a colour is set, so it can be changed back.
    /// </summary>
    public bool CanChooseBackground => CanEdit && (_background is not null || !PictureIsOpaque());

    public bool IsBackgroundTransparent => _background is null;
    public bool IsBackgroundWhite => _background == WhiteBackground;
    public bool IsBackgroundBlack => _background == BlackBackground;
    public bool IsBackgroundCustom => _background is not null && !IsBackgroundWhite && !IsBackgroundBlack;

    /// <summary>The colour drawn behind the picture on the canvas (null: the transparency checkerboard shows).</summary>
    public System.Windows.Media.Brush? BackgroundBrush => ParseHex(_background) is { } c ? Frozen(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(c.R, c.G, c.B))) : null;

    /// <summary>Last custom colour (shown on the «Elegir color» chip so it can be picked again with one click).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CustomBackgroundBrush))]
    private string _lastCustomBackground = "#F53CA0";

    public System.Windows.Media.Brush CustomBackgroundBrush => ParseHex(LastCustomBackground) is { } c ? Frozen(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(c.R, c.G, c.B))) : System.Windows.Media.Brushes.HotPink;

    /// <summary>#RRGGBB typed in the colour panel.</summary>
    [ObservableProperty]
    private string _customBackgroundText = string.Empty;

    /// <summary>The quick choices and the colour panel: "" is transparent, otherwise #RRGGBB.</summary>
    [RelayCommand]
    private void SetBackground(string? hex)
    {
        var wanted = string.IsNullOrEmpty(hex) ? null : NormalizeHex(hex);
        if (!CanChooseBackground || (hex is { Length: > 0 } && wanted is null) || wanted == _background)
        {
            return;
        }

        Remember("background"); // quick successive picks (dragging over the colour strip) are one undo step
        _background = wanted;
        if (IsBackgroundCustom)
        {
            LastCustomBackground = wanted!;
        }

        BackgroundChanged();
        Status = wanted is null ? "Fondo transparente." : $"Fondo {(IsBackgroundWhite ? "blanco" : IsBackgroundBlack ? "negro" : "de color " + wanted)}. Se guardará así en el spray.";
    }

    [RelayCommand]
    private void PickBackgroundColor(TextColorChoice? choice)
    {
        if (choice is not null)
        {
            SetBackground(choice.Hex);
        }
    }

    [RelayCommand]
    private void ApplyCustomBackground()
    {
        if (NormalizeHex(CustomBackgroundText) is not { } hex)
        {
            Status = "Escribe el color como #RRGGBB, por ejemplo #FF66AA.";
            return;
        }

        SetBackground(hex);
    }

    /// <summary>A point of the colour strip: hue across (0–1) and shade down (0 = light, 0.5 = pure, 1 = dark).</summary>
    public void PickBackgroundFromSpectrum(double hue, double shade)
    {
        var (r, g, b) = FromHsl(Math.Clamp(hue, 0, 1) * 359.9, 1, 1 - Math.Clamp(shade, 0, 1));
        SetBackground($"#{r:X2}{g:X2}{b:X2}");
    }

    private void BackgroundChanged(bool rebuild = true)
    {
        OnPropertyChanged(nameof(IsBackgroundTransparent));
        OnPropertyChanged(nameof(IsBackgroundWhite));
        OnPropertyChanged(nameof(IsBackgroundBlack));
        OnPropertyChanged(nameof(IsBackgroundCustom));
        OnPropertyChanged(nameof(BackgroundBrush));
        OnPropertyChanged(nameof(CanChooseBackground));
        CustomBackgroundText = IsBackgroundCustom ? _background! : string.Empty;
        if (rebuild)
        {
            IsDirty = true;
            UpdateQuality();
            ScheduleBuild();
        }
    }

    private static string? NormalizeHex(string? text)
    {
        var t = (text ?? string.Empty).Trim();
        if (!t.StartsWith('#'))
        {
            t = "#" + t;
        }

        return ParseHex(t) is { } c ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : null;
    }

    private static (byte R, byte G, byte B)? ParseHex(string? hex)
    {
        if (hex is not { Length: 7 } || hex[0] != '#'
            || !int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
        {
            return null;
        }

        return ((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    private static (byte R, byte G, byte B) FromHsl(double h, double s, double l)
    {
        var c = (1 - Math.Abs((2 * l) - 1)) * s;
        var x = c * (1 - Math.Abs((h / 60 % 2) - 1));
        var m = l - (c / 2);
        var (r, g, b) = h switch
        {
            < 60 => (c, x, 0d),
            < 120 => (x, c, 0d),
            < 180 => (0d, c, x),
            < 240 => (0d, x, c),
            < 300 => (x, 0d, c),
            _ => (c, 0d, x),
        };
        return ((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
    }

    private static System.Windows.Media.SolidColorBrush Frozen(System.Windows.Media.SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }

    private BuildInput Capture() => new(
        Mode,
        [.. Slots.Select(s => new SlotInput(s.Working, s.Placement))],
        Mode == SprayMode.Animated && HasTimeline && _rangeFrames.Count > 0 ? _rangeFrames : null,
        IsOpaque(),
        SprayName,
        Overlays,
        _background);

    /// <summary>
    /// The picture laid out at <paramref name="size"/> px, on the flat <paramref name="background"/> colour when there is one
    /// (#RRGGBB), with the frame and the text over it. The picture itself is never changed: the colour is only composed here.
    /// </summary>
    private static RgbaImage Compose(RgbaImage image, Rect placement, int size, IReadOnlyList<SprayOverlay> overlays, string? background)
    {
        var canvas = Render(image, placement, size);
        if (ParseHex(background) is { } bg)
        {
            canvas = ImageOps.OnBackground(canvas, bg.R, bg.G, bg.B);
        }

        foreach (var overlay in overlays)
        {
            canvas = ImageOps.Over(canvas, Render(overlay.Image, overlay.Placement, size));
        }

        return canvas;
    }

    /// <summary>Lays an image out at <paramref name="size"/> px, any multiple of 4 (placements are in 256 px canvas units).</summary>
    private static RgbaImage Render(RgbaImage image, Rect placement, int size)
    {
        var k = size / CanvasSize; // CanvasSize is a double: no rounding for sides like 724
        return ImageOps.Place(image, size, size, placement.Width * k / image.Width, placement.Height * k / image.Height, placement.X * k, placement.Y * k);
    }

    private static BuildOutput Build(BuildInput input)
    {
        var results = new (BitmapSource Image, int Size)?[input.Slots.Count];
        if (input.Mode == SprayMode.Lenticular)
        {
            return BuildLenticular(input, results);
        }

        // Frames are drawn straight at the size they will get: the largest that fits in 510 KB, never above the detail of
        // the pictures (a small picture is not blown up for nothing), and measured again once written.
        var filled = input.Slots.Select((s, i) => (Slot: s, Index: i)).Where(x => x.Slot.Image is not null).ToList();
        var sources = input.GifFrames is { } gif
            ? gif.Select(f => (Image: f, input.Slots[0].Placement)).ToList()
            : filled.Select(x => (Image: x.Slot.Image!, x.Slot.Placement)).ToList();
        var detail = sources.Max(s => DetailSize(s.Image, s.Placement));
        var plan = SprayBuilder.PlanForGame(sources.Count, input.Opaque ? VtfFormat.Dxt1 : VtfFormat.Dxt5, detail);
        var frames = sources.Select(s => Compose(s.Image, s.Placement, plan.Size, input.Overlays, input.Background)).ToList();
        var empty = frames.All(f => ImageOps.VisibleBounds(f) is null);
        var spray = SprayBuilder.BuildForGame(input.Name, frames, SprayBuilder.AnimationFps);
        var decoded = VtfFile.ReadFrames(spray.Vtf).Select(WicImageLoader.ToBitmap).ToList();
        var size = spray.Info.Width;
        if (input.GifFrames is not null)
        {
            results[0] = (decoded[0], size);
        }
        else
        {
            for (var i = 0; i < filled.Count && i < decoded.Count; i++)
            {
                results[filled[i].Index] = (decoded[i], size);
            }
        }

        var missing = input.Mode == SprayMode.Animated && sources.Count < 2 ? "Añade al menos dos fotogramas para que se mueva." : null;
        return new BuildOutput(spray, empty, results, input.Mode == SprayMode.Animated ? decoded : [], missing, sources.Count, detail);
    }

    /// <summary>
    /// Close at 512, then each next distance at half: 512 / 256 / 128 (or 512 / 256 without a medium canvas). An empty canvas
    /// gives no level; saving waits for both pictures (<see cref="MissingText"/>), the preview shows what there is.
    /// </summary>
    private static BuildOutput BuildLenticular(BuildInput input, (BitmapSource Image, int Size)?[] results)
    {
        var levels = new List<RgbaImage>();
        var levelOf = new int[input.Slots.Count];
        for (var i = 0; i < input.Slots.Count; i++)
        {
            levelOf[i] = -1;
            if (input.Slots[i].Image is { } image)
            {
                levelOf[i] = levels.Count;
                levels.Add(Compose(image, input.Slots[i].Placement, SprayBuilder.LenticularSize >> levels.Count, input.Overlays, input.Background));
            }
        }

        var empty = levels.All(l => ImageOps.VisibleBounds(l) is null);
        var spray = SprayBuilder.BuildLenticular(input.Name, levels);
        for (var i = 0; i < input.Slots.Count; i++)
        {
            if (levelOf[i] >= 0)
            {
                var decoded = VtfFile.ReadFrames(spray.Vtf, levelOf[i])[0];
                results[i] = (WicImageLoader.ToBitmap(decoded), decoded.Width);
            }
        }

        return new BuildOutput(spray, empty, results, [], null, levels.Count, SprayBuilder.LenticularSize);
    }

    /// <summary>
    /// Rebuilds the VTF a moment after the last change (drags fire many changes) and shows its real result. With
    /// <paramref name="keepResult"/> the quick preview already on the canvas stays until the exact one replaces it.
    /// </summary>
    private void ScheduleBuild(bool keepResult = false)
    {
        if (!keepResult)
        {
            _isStale = true;
        }

        UpdateResultVisibility();
        // Always a new version: a build scheduled a moment ago (with the canvases about to be emptied) gives way too.
        var version = ++_buildVersion;
        if (!AnyImage)
        {
            return;
        }

        _ = BuildPreviewAsync(version);
    }

    /// <summary>Any change made meanwhile bumps <see cref="_buildVersion"/>, and this build then gives way to the newer one.</summary>
    private async Task BuildPreviewAsync(int version)
    {
        IsBuilding = true;
        try
        {
            await Task.Delay(300);
            if (version != _buildVersion)
            {
                return;
            }

            var input = Capture();
            var output = await Task.Run(() => Build(input));
            if (version == _buildVersion)
            {
                ShowResult(output);
            }
        }
        catch (ModLoaderException ex) when (version == _buildVersion)
        {
            ResultHint = ex.Message;
        }
        finally
        {
            if (version == _buildVersion)
            {
                IsBuilding = false;
            }
        }
    }

    private void ShowResult(BuildOutput output)
    {
        var spray = output.Spray;
        var info = spray.Info;
        ResultText = string.Format(CultureInfo.CurrentCulture, "Resolución {0} × {1} · {2} · {3} · {4:N0} bytes{5}",
            info.Width, info.Height, FormatName(info.Format), info.MipCount > 1 ? $"{info.MipCount} mipmaps" : "sin mipmaps",
            spray.Vtf.Length, info.Frames > 1 ? $" · {info.Frames} fotogramas" : string.Empty);
        WeightText = string.Format(CultureInfo.CurrentCulture, "{0:0} KB / {1:0} KB", spray.Vtf.Length / 1024d, SprayBuilder.SafeLimitBytes / 1024d);
        WeightRatio = (double)spray.Vtf.Length / SprayBuilder.SafeLimitBytes;
        IsOverLimit = spray.Vtf.Length > SprayBuilder.SafeLimitBytes;
        ResultHint = output.Empty ? "El lienzo está vacío: mueve la imagen dentro del cuadro."
            : IsOverLimit ? "Supera 510 KB: el juego podría no mostrarlo."
            : output.Missing ?? string.Join(" ", spray.Warnings);
        ReadyText = output.Empty || IsOverLimit || MissingText.Length > 0 ? string.Empty : "Optimizado · Listo para Left 4 Dead 2";
        for (var i = 0; i < Slots.Count && i < output.Results.Count; i++)
        {
            Slots[i].Result = output.Results[i]?.Image;
            Slots[i].SizeLabel = output.Results[i] is { } r ? string.Format(CultureInfo.CurrentCulture, "{0} × {0}", r.Size) : string.Empty;
        }

        if (output.Frames.Count > 0)
        {
            _previewFrames = output.Frames;
        }

        _isStale = false;
        ResultImage = SelectedSlot.Result;
        UpdateResultVisibility();
        if (output.SourceFrames == AnimationFrames)
        {
            UpdateQuality(info.Width, info.Frames, output.Detail);
        }
        else
        {
            UpdateQuality();
        }
        if (Mode == SprayMode.Lenticular)
        {
            UpdatePreviews();
        }
    }

    public static string FormatName(VtfFormat format) => (uint)format switch
    {
        0 => "RGBA8888",
        2 => "RGB888",
        3 => "BGR888",
        12 => "BGRA8888",
        13 => "DXT1",
        14 => "DXT3",
        15 => "DXT5",
        var n => $"formato {n}",
    };

    // ---------- Installing ----------

    /// <summary>«Guardar en carpeta de Sprays»: saves the spray in the game format; a spray opened from the list is replaced.</summary>
    [RelayCommand(CanExecute = nameof(CanInstall))]
    private Task Install() => RunAsync("Guardando spray", () => SaveAsync(equip: false));

    /// <summary>
    /// «Guardar y equipar» (issue 17): from the picture to your spray in the game in one click. Without a typed name it takes a
    /// free one (<c>mi_spray</c>, <c>mi_spray_2</c>…), never the name of the picture's file.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanInstallAndEquip))]
    private Task InstallAndEquip() => RunAsync("Guardando y equipando spray", () => SaveAsync(equip: true));

    private async Task SaveAsync(bool equip)
    {
        IsSaving = true;
        try
        {
            await SaveCanvasAsync(equip);
        }
        finally
        {
            IsSaving = false;
        }
    }

    private async Task SaveCanvasAsync(bool equip)
    {
        if (!AnyImage)
        {
            return;
        }

        if (MissingText.Length > 0)
        {
            Dialogs.Info("Sprays", MissingText);
            return;
        }

        if (State.GameRunning)
        {
            Dialogs.Info("Sprays", "Cierra Left 4 Dead 2 para guardar sprays: el juego tiene abiertos sus archivos.");
            return;
        }

        var gs = Context.RequireGame();
        if (HasTimeline && _rangeFrames.Count != AnimationFrames)
        {
            // The range moved and its frames are not ready yet: prepare them now so the file has exactly what is chosen.
            await ApplyRangeAsync(fit: false);
        }

        // The canvas may be edited or replaced while the file is written: what is noted at the end only applies to what was saved.
        var canvas = _draftKey;
        var version = _buildVersion;
        var editing = EditingName;
        var unnamed = string.IsNullOrWhiteSpace(SprayName);
        var input = Capture();
        if (unnamed)
        {
            // A spray of the list whose name was cleared keeps its own: a new one would move it to the trash.
            input = input with { Name = editing ?? gs.Sprays.FreeName() };
        }

        var output = await Task.Run(() => Build(input));
        var spray = output.Spray;
        if (version == _buildVersion)
        {
            ShowResult(output);
        }

        if (output.Empty)
        {
            Dialogs.ShowError("Sprays", "El lienzo está vacío: mueve la imagen dentro del cuadro antes de guardar.");
            return;
        }

        if (spray.Vtf.Length > SprayBuilder.SafeLimitBytes
            && !Dialogs.Confirm("Spray muy pesado", $"El spray pesa {spray.Vtf.Length / 1024} KB, más de 510 KB: puede que el juego no lo muestre. ¿Guardarlo igualmente?", confirmText: "Guardar igualmente"))
        {
            return;
        }

        var replace = false;
        var replaceForeign = false;
        if (gs.Sprays.Exists(spray.Name))
        {
            var editingThis = string.Equals(editing, spray.Name, StringComparison.OrdinalIgnoreCase);
            if (gs.Sprays.IsOwned(spray.Name))
            {
                if (!editingThis && !Dialogs.Confirm("Reemplazar spray", $"Ya hay un spray de EITOX llamado «{spray.Name}». ¿Reemplazarlo por este? (Se guarda una copia antes.)", confirmText: "Reemplazar"))
                {
                    return;
                }

                replace = true;
            }
            else if (editingThis)
            {
                // A spray of another tool opened from the list: the original goes to the trash (recoverable), never overwritten in place.
                if (!Dialogs.Confirm("Reemplazar spray",
                    $"«{spray.Name}» no lo creó EITOX. Para guardar los cambios, el original se moverá a la papelera de EITOX (podrás recuperarlo desde la página Juego) y se guardará esta versión.",
                    confirmText: "Reemplazar"))
                {
                    return;
                }

                replaceForeign = true;
            }
            else
            {
                Dialogs.ShowError("Sprays", $"Ya hay un spray «{spray.Name}» que no creó EITOX. Cambia el nombre para no sobrescribirlo.");
                return;
            }
        }

        // Renamed while updating: the new name replaces the old spray, which goes to the trash (recoverable). One of another
        // tool asks first; its name may change on its own, as the game format takes no spaces or capitals.
        var renamedFrom = editing is { } old && !string.Equals(old, spray.Name, StringComparison.OrdinalIgnoreCase) && IsDirty ? old : null;
        if (renamedFrom is not null && gs.Sprays.Exists(renamedFrom) && !gs.Sprays.IsOwned(renamedFrom)
            && !Dialogs.Confirm("Reemplazar spray",
                $"«{renamedFrom}» no lo creó EITOX. Esta versión se guardará como «{spray.Name}» y el original se moverá a la papelera de EITOX (podrás recuperarlo desde la página Juego).",
                confirmText: "Reemplazar"))
        {
            return;
        }

        var (equipped, notEquipped) = await Task.Run(() =>
        {
            var current = gs.SpraySelection.Current();
            if (replaceForeign)
            {
                gs.Sprays.Remove(spray.Name, userConfirmed: true);
            }

            gs.Sprays.Install(spray, replaceOwn: replace);
            if (renamedFrom is not null && gs.Sprays.Exists(renamedFrom))
            {
                gs.Sprays.Remove(renamedFrom, userConfirmed: true);
            }

            if (!equip && (renamedFrom is null || !string.Equals(current, renamedFrom, StringComparison.OrdinalIgnoreCase)))
            {
                return (string.Equals(current, spray.Name, StringComparison.OrdinalIgnoreCase), null);
            }

            try
            {
                gs.SpraySelection.Use(spray.Name);
                return (true, (Exception?)null);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
            {
                // The spray itself is saved: the list and the canvas still have to say so.
                return (false, ex);
            }
        });

        // A draft set aside with changes made during the save is not in the file: it stays.
        foreach (var key in new[] { canvas, renamedFrom, spray.Name })
        {
            if (key is not null && _drafts.TryGetValue(key, out var draft) && draft.Version <= version)
            {
                _drafts.Remove(key);
            }
        }

        if (canvas == _draftKey)
        {
            var edited = version != _buildVersion;
            if (unnamed && string.IsNullOrWhiteSpace(SprayName))
            {
                SprayName = spray.Name;
            }

            EditingName = spray.Name;
            IsDirty = edited;
        }

        await RefreshLibraryAsync(highlight: spray.Name);
        if (notEquipped is not null)
        {
            Status = $"«{spray.Name}» guardado, pero sin equipar.";
            Context.Log.Error("sprays", "Equipar al guardar", notEquipped);
            Dialogs.ShowError("Sprays", $"«{spray.Name}» está guardado en Mis Sprays, pero no se pudo equipar: {Describe(notEquipped)}{RollbackNote(notEquipped)}\n\nPuedes intentarlo de nuevo con «Equipar en el juego».");
            return;
        }

        Status = renamedFrom is not null ? $"«{renamedFrom}» ahora se llama «{spray.Name}» (el anterior está en la papelera).{(equipped ? " Es tu spray en el juego." : string.Empty)}"
            : equip ? $"«{spray.Name}» guardado y equipado: será tu spray al abrir el juego."
            : equipped ? $"«{spray.Name}» guardado; ya es tu spray en el juego."
            : $"«{spray.Name}» guardado en Mis Sprays. Pulsa «Equipar en el juego» para usarlo.";
    }

    /// <summary>«Equipar en el juego»: makes the selected spray yours (<c>cl_logofile</c> in autoexec.cfg).</summary>
    [RelayCommand(CanExecute = nameof(CanEquip))]
    private Task Equip() => RunAsync("Equipando spray", async () =>
    {
        if (SelectedEntry is not { } entry)
        {
            return;
        }

        var gs = Context.RequireGame();
        var name = entry.File.Name;
        if (!System.IO.File.Exists(Path.Combine(gs.Sprays.CustomDir, name + ".vtf")))
        {
            // Only in left4dead2\sprays: the game needs its own copy in materials/vgui/logos/custom first.
            if (State.GameRunning)
            {
                Dialogs.Info("Sprays", "Cierra Left 4 Dead 2 para equipar este spray: antes hay que copiarlo al formato del juego.");
                return;
            }

            if (entry.IsOverLimit)
            {
                Dialogs.ShowError("Sprays", "Este spray supera 512 KB y el juego no lo mostraría. Ábrelo en el lienzo y guárdalo de nuevo para reducirlo.");
                return;
            }

            if (!Dialogs.Confirm("Equipar spray",
                $"«{entry.FileName}» solo está en la carpeta sprays y el juego no puede usarlo así. EITOX lo copiará al formato del juego (materials/vgui/logos/custom y UI).\n\nEl archivo original se mueve antes a la papelera de EITOX y vuelve idéntico a su sitio.",
                confirmText: "Copiar y equipar"))
            {
                return;
            }

            var path = entry.File.Path;
            await Task.Run(() =>
            {
                var data = System.IO.File.ReadAllBytes(path);
                var info = VtfFile.ReadInfo(data);
                int? rate = info.Frames > 1 ? SprayBuilder.AnimationFps : null;
                var spray = new SprayResult(name, data, SprayBuilder.BuildVmt(name, rate), SprayBuilder.BuildUiVmt(name, rate), info, []);
                var owned = gs.Sprays.IsOwned(name);
                if (!owned)
                {
                    gs.Sprays.Remove(name, userConfirmed: true);
                }

                gs.Sprays.Install(spray, replaceOwn: owned);
            });
        }

        gs.SpraySelection.Use(name);
        await RefreshLibraryAsync(highlight: name);
        Status = State.GameRunning
            ? $"«{entry.FileName}» equipado. Se aplicará la próxima vez que abras el juego."
            : $"«{entry.FileName}» equipado: será tu spray al abrir el juego.";
    });

    private bool CanEquip => SelectedEntry is { IsDraft: false };

    // ---------- Mis Sprays ----------

    partial void OnSelectedEntryChanged(SprayEntry? value)
    {
        if (_selectingByCode || value is null)
        {
            return;
        }

        if (value.Draft is { } draft)
        {
            _ = LoadingAsync("Recuperando borrador", () => RestoreDraftAsync(draft));
        }
        else
        {
            _ = LoadEntryAsync(value);
        }
    }

    private void SelectWithoutLoading(SprayEntry? entry)
    {
        _selectingByCode = true;
        try
        {
            SelectedEntry = entry;
        }
        finally
        {
            _selectingByCode = false;
        }
    }

    /// <summary>
    /// Opens a spray of «Mis Sprays» on the canvas as it is (no trimming), to rename, move or clean it and save it again:
    /// animated ones in «GIF / Animado» (their frames as the timeline), lenticular ones with each distance on its canvas.
    /// </summary>
    private Task LoadEntryAsync(SprayEntry entry) => LoadingAsync("Abriendo spray", async () =>
    {
        var path = entry.File.Path;
        var (frames, levels, thumbs) = await Task.Run(() =>
        {
            var data = System.IO.File.ReadAllBytes(path);
            var lenticular = SprayBuilder.ReadLenticularLevels(data);
            var all = LimitSize(VtfFile.ReadFrames(data));
            IReadOnlyList<RgbaImage> used = [.. all.Take(MaxGifFrames)];
            return (used, lenticular, used.Count > 1 ? MakeThumbs(used) : []);
        });

        if (frames.Count > 1)
        {
            StartNewSpray(entry.File.Name, SprayMode.Animated);
            _gifFramesInFile = frames.Count;
            await SetTimelineAsync(frames, thumbs, [.. Enumerable.Range(0, frames.Count)]);
        }
        else if (levels is not null)
        {
            StartNewSpray(entry.File.Name, SprayMode.Lenticular);
            Slots.Clear();
            foreach (var level in levels)
            {
                var slot = new CanvasSlot(string.Empty) { Original = level };
                slot.SetBase(level, ImageEdits.None);
                slot.Placement = Fit(level);
                Slots.Add(slot);
            }

            SelectedSlot = Slots[0];
            SlotsChanged();
        }
        else
        {
            StartNewSpray(entry.File.Name, SprayMode.Static);
            var slot = Slots[0];
            slot.Original = frames[0];
            slot.SetBase(frames[0], ImageEdits.None);
            slot.Placement = Fit(frames[0]);
            SlotsChanged();
        }

        EditingName = entry.File.Name;
        SelectWithoutLoading(entry);
        IsReadOnly = true;
        IsDirty = false;
        ClearHistory();
        Status = $"«{entry.FileName}» abierto en modo lectura. Pulsa «Habilitar Edición» para cambiarlo.";
    });

    [RelayCommand]
    private Task Delete(SprayEntry? entry) => RunAsync("Quitando spray", async () =>
    {
        if (entry is null)
        {
            return;
        }

        if (entry.Draft is { } draft)
        {
            // A draft only lives in memory: discarding it needs no confirmation and touches no file.
            _drafts.Remove(draft.Key);
            UpdateDraftEntries();
            Status = "Borrador descartado.";
            return;
        }

        if (State.GameRunning)
        {
            Dialogs.Info("Sprays", "Cierra Left 4 Dead 2 para quitar sprays: el juego tiene abiertos sus archivos.");
            return;
        }

        if (!Dialogs.Confirm("Quitar spray",
            $"¿Mover «{entry.FileName}» a la papelera de EITOX?\n\nTambién se quitan sus archivos del menú de sprays del juego (materials/vgui/logos/custom y UI), si existen. Podrás recuperarlo todo desde la página Juego.",
            danger: true, confirmText: "Mover a la papelera"))
        {
            return;
        }

        var gs = Context.RequireGame();
        var name = entry.File.Name;
        var moved = await Task.Run(() => gs.Sprays.Remove(name, userConfirmed: true));
        gs.SpraySelection.Forget(name);
        if (string.Equals(EditingName, name, StringComparison.OrdinalIgnoreCase))
        {
            EditingName = null; // the canvas keeps the image; saving it now creates a new spray
        }

        await RefreshLibraryAsync();
        Status = $"«{entry.FileName}» está en la papelera ({moved.Count} archivo(s)).";
    });

    /// <summary>«N archivos»: opens <c>left4dead2\sprays</c>.</summary>
    [RelayCommand]
    private void OpenFolder()
    {
        if (Context.GameServices?.Sprays.SpraysDir is { } dir && Directory.Exists(dir))
        {
            Guard(() => Infrastructure.ExternalApps.OpenFolder(dir));
        }
    }

    /// <summary>Folder button: shows the .vtf of the spray on the canvas (or the selected one) in the Windows explorer.</summary>
    [RelayCommand]
    private void RevealFile()
    {
        var name = EditingName ?? SelectedEntry?.File.Name;
        if (Context.GameServices?.Sprays.SpraysDir is not { } dir)
        {
            return;
        }

        var file = name is null ? null : Path.Combine(dir, name + ".vtf");
        if (file is not null && System.IO.File.Exists(file))
        {
            Guard(() => Infrastructure.ExternalApps.ShowInExplorer(file));
        }
        else
        {
            OpenFolder();
        }
    }

    /// <summary>Reloads «Mis Sprays», keeping the selection; <paramref name="highlight"/> is selected and blinks for a second.</summary>
    private async Task RefreshLibraryAsync(string? highlight = null)
    {
        if (Context.GameServices is not { } gs)
        {
            Library.Clear();
            LibraryCount = string.Empty;
            LibraryHint = "No se ha encontrado Left 4 Dead 2.";
            return;
        }

        var keep = highlight ?? SelectedEntry?.File.Name;
        var (files, equipped) = await Task.Run(() => (gs.Sprays.ListLibrary(), gs.SpraySelection.Current()));
        Library.Clear();
        foreach (var f in files)
        {
            Library.Add(new SprayEntry(f) { IsEquipped = string.Equals(f.Name, equipped, StringComparison.OrdinalIgnoreCase) });
        }

        UpdateDraftEntries();
        LibraryCount = files.Count == 1 ? "1 archivo" : $"{files.Count} archivos";
        LibraryHint = files.Count == 0 ? "Aún no hay sprays en left4dead2\\sprays." : string.Empty;
        var selected = keep is null ? null : Library.FirstOrDefault(e => !e.IsDraft && string.Equals(e.File.Name, keep, StringComparison.OrdinalIgnoreCase));
        SelectWithoutLoading(selected);
        if (highlight is not null && selected is not null)
        {
            _ = FlashAsync(selected);
        }

        foreach (var entry in Library.Where(e => !e.IsDraft).ToList())
        {
            var (thumb, details) = await Task.Run(() => ReadThumbnail(entry.File));
            entry.Thumbnail = thumb;
            entry.Details = details;
        }
    }

    private static async Task FlashAsync(SprayEntry entry)
    {
        entry.IsFlashing = true;
        await Task.Delay(1100);
        entry.IsFlashing = false;
    }

    private (BitmapSource? Thumb, string Details) ReadThumbnail(SprayFile file)
    {
        var stamp = System.IO.File.GetLastWriteTimeUtc(file.Path);
        lock (_thumbs)
        {
            if (_thumbs.TryGetValue(file.Path, out var cached) && cached.Stamp == stamp)
            {
                return (cached.Thumb, cached.Details);
            }
        }

        BitmapSource? thumb = null;
        string details;
        try
        {
            var data = System.IO.File.ReadAllBytes(file.Path);
            var info = VtfFile.ReadInfo(data);
            var kind = info.Frames > 1 ? $"Animado · {info.Frames} fotogramas" : SprayBuilder.ReadLenticularLevels(data) is not null ? "Lenticular" : "Estático";
            details = string.Format(CultureInfo.CurrentCulture, "{0} · {1}×{2} · {3:0} KB", kind, info.Width, info.Height, file.Bytes / 1024d);
            try
            {
                thumb = WicImageLoader.ToBitmap(ImageOps.Fit(VtfFile.ReadFrames(data)[0], 48, 48, FitMode.Contain));
            }
            catch (ModLoaderException)
            {
                // Formats EITOX does not decode still list their details, with a placeholder icon.
            }
        }
        catch (Exception ex) when (ex is ModLoaderException or IOException or UnauthorizedAccessException)
        {
            details = "No se pudo leer el archivo";
        }

        lock (_thumbs)
        {
            _thumbs[file.Path] = (stamp, thumb, details);
        }

        return (thumb, details);
    }
}
