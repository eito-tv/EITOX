using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Core;
using ModLoader.Services;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>A spray of «Mis Sprays» (<c>left4dead2\sprays</c>); the thumbnail and details are read in the background.</summary>
public sealed partial class SprayEntry(SprayFile file) : ObservableObject
{
    public SprayFile File { get; } = file;
    public string FileName => File.Name + ".vtf";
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

    public RgbaImage? Original { get; set; }
    public RgbaImage? Working { get; private set; }
    public Rect Placement { get; set; }
    public int Group { get; set; }
    public bool HasImage => Working is not null;

    public void SetWorking(RgbaImage? image)
    {
        Working = image;
        Source = image is null ? null : WicImageLoader.ToBitmap(image);
        Result = null;
        SizeLabel = string.Empty;
    }

    public void Clear()
    {
        Original = null;
        Group = 0;
        SetWorking(null);
    }
}

/// <summary>A frame of the GIF timeline; the frames inside the chosen range are highlighted.</summary>
public sealed partial class TimelineFrame(int index, BitmapSource thumb) : ObservableObject
{
    public int Index { get; } = index;
    public BitmapSource Thumb { get; } = thumb;

    [ObservableProperty]
    private bool _inRange;
}

/// <summary>
/// «Creador de Sprays». Three kinds: «Estático» (one canvas), «GIF / Animado» (2–5 canvases played at the game's 5 FPS;
/// a GIF fills them from a range of its timeline) and «Lenticular» (close / medium / far, written as the file's mipmaps).
/// Every canvas is laid out on a 256×256 board (drag to move with guides and snapping, corners or wheel to scale) and
/// rendered at up to 512 px; the file always stays within 511 KB with the largest size that fits. After each change the
/// spray is rebuilt in the background and each canvas shows the compressed result, exactly what the game will show.
/// Installing and removing go through <see cref="SprayInstaller"/>.
/// </summary>
public sealed partial class SprayCreatorViewModel : PageViewModel
{
    public const double CanvasSize = SprayBuilder.CanvasSize;
    public const string ImageFilter = "Imágenes|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp;*.tif;*.tiff";
    public const int MaxFrames = 5;

    /// <summary>Larger sources are scaled down on load: the 512 px output never needs more (even zoomed 2×) and editing stays fast.</summary>
    private const int MaxSourceEdge = 1024;

    /// <summary>GIF frames kept at 5 FPS for the timeline (30 seconds).</summary>
    private const int MaxTimelineFrames = 150;

    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff"];

    private readonly DispatcherTimer _player = new() { Interval = TimeSpan.FromSeconds(1.0 / SprayBuilder.AnimationFps) };
    private readonly Dictionary<string, (DateTime Stamp, BitmapSource? Thumb, string Details)> _thumbs = new(StringComparer.OrdinalIgnoreCase);
    private Rect _gestureStart;
    private int _buildVersion;
    private int _previewFrame;
    private int _nextGroup = 1;
    private bool _changingMode;

    // GIF timeline: frames at 5 FPS, which group of canvases shows them, and the clean-ups to redo when the range moves.
    private IReadOnlyList<RgbaImage> _gif = [];
    private int _gifGroup;
    private bool _gifBackgroundRemoved;
    private bool _gifTrimmed;

    /// <summary>Name of the spray of «Mis Sprays» open on the canvas (null for a new one): saving under it replaces that spray.</summary>
    private string? _editingName;

    /// <summary>Set while the selection is changed by code (after saving or clearing), so the canvas is not reloaded.</summary>
    private bool _selectingByCode;

    [GeneratedRegex("cl_logofile\\s+\"?([^\"\\r\\n]+?)\"?\\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex LogoFileLine();

    public SprayCreatorViewModel(AppState state)
        : base(state)
    {
        Slots.Add(new CanvasSlot("Lienzo"));
        _selectedSlot = Slots[0];
        _player.Tick += (_, _) => AdvancePreview();
    }

    public override string Title => "Sprays";
    public override string Glyph => "";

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

    public bool ShowSlots => Mode != SprayMode.Static;

    private int MaxSlots => Mode switch { SprayMode.Animated => MaxFrames, SprayMode.Lenticular => 3, _ => 1 };

    public bool CanAddSlot => ShowSlots && Slots.Count < MaxSlots && (Mode != SprayMode.Animated || _gifGroup == 0 || _gif.Count > Slots.Count);

    // ---------- Canvas being edited (the selected slot) ----------

    [ObservableProperty]
    private CanvasSlot _selectedSlot;

    [ObservableProperty]
    private string _sprayName = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
    private bool _hasImage;

    /// <summary>Any canvas has an image: the spray can be saved.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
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

    [ObservableProperty]
    private bool _autoTrim = true;

    /// <summary>Reading an image or spray: a spinner covers the canvas.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isBuilding;

    /// <summary>The canvases changed since the last build: the compressed result is not shown until the next one.</summary>
    private bool _isStale;

    [ObservableProperty]
    private string _resultText = "Sin imagen";

    [ObservableProperty]
    private string _resolutionText = "512 × 512";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
    private bool _isOverLimit;

    [ObservableProperty]
    private string _resultHint = string.Empty;

    /// <summary>«GIF / Animado»: the spray playing at 5 FPS, as in the game.</summary>
    [ObservableProperty]
    private BitmapSource? _previewImage;

    // ---------- GIF timeline ----------

    [ObservableProperty]
    private bool _hasTimeline;

    [ObservableProperty]
    private int _timelineStart;

    [ObservableProperty]
    private int _timelineMaxStart;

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

    private bool CanInstall => AnyImage && !IsOverLimit && !IsLoading;

    public static bool IsSupportedImage(string path) => ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public override Task OnShownAsync() => RefreshLibraryAsync();

    partial void OnSprayNameChanged(string value) => ScheduleBuild();

    partial void OnSelectedSlotChanged(CanvasSlot value) => ShowSlot();

    partial void OnIsGesturingChanged(bool value) => UpdateResultVisibility();

    partial void OnAutoTrimChanged(bool value)
    {
        if (value && HasImage)
        {
            Trim();
        }
    }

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
        UpdateResultVisibility();
    }

    private void UpdateResultVisibility() => ShowResultImage = HasImage && ResultImage is not null && !IsGesturing && !_isStale;

    /// <summary>Refreshes everything that depends on which canvases hold an image.</summary>
    private void SlotsChanged()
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
        OnPropertyChanged(nameof(CanAddSlot));
        AddSlotCommand.NotifyCanExecuteChanged();
        ShowSlot();
        _previewFrame = 0;
        if (Mode == SprayMode.Animated && AnyImage)
        {
            _player.Start();
        }
        else
        {
            _player.Stop();
            PreviewImage = null;
        }

        ScheduleBuild();
    }

    private string SlotLabel(int index) => Mode switch
    {
        SprayMode.Animated => $"Fotograma {index + 1}",
        SprayMode.Lenticular => index == 0 ? "Cerca (máxima calidad)" : index == Slots.Count - 1 ? "Lejos (calidad reducida)" : "Media distancia",
        _ => "Lienzo",
    };

    private void AdvancePreview()
    {
        var frames = Slots.Where(s => s.HasImage).ToList();
        if (frames.Count == 0)
        {
            PreviewImage = null;
            return;
        }

        _previewFrame = (_previewFrame + 1) % frames.Count;
        PreviewImage = frames[_previewFrame].Thumbnail;
    }

    partial void OnModeChanged(SprayMode oldValue, SprayMode newValue)
    {
        if (_changingMode)
        {
            return;
        }

        // The images go along: the canvas with an image (selected first) becomes the first canvas of the new kind.
        var withImage = Slots.Where(s => s.HasImage).OrderByDescending(s => s == SelectedSlot).ToList();
        if (newValue != SprayMode.Animated || withImage.Any(s => s.Group != _gifGroup))
        {
            ForgetTimeline();
        }

        var keep = newValue switch
        {
            SprayMode.Static => withImage.Take(1).ToList(),
            SprayMode.Lenticular => withImage.Take(2).ToList(),
            _ => withImage.Count > 0 && withImage[0].Group != 0 && withImage[0].Group == _gifGroup
                ? [.. Slots.Where(s => s.Group == _gifGroup)]
                : withImage.Take(MaxFrames).ToList(),
        };
        var count = newValue == SprayMode.Static ? 1 : Math.Max(2, keep.Count);
        Slots.Clear();
        foreach (var slot in keep)
        {
            if (_gifGroup == 0)
            {
                slot.Group = 0;
            }

            Slots.Add(slot);
        }

        while (Slots.Count < count)
        {
            Slots.Add(new CanvasSlot(string.Empty));
        }

        SelectedSlot = Slots[0];
        SlotsChanged();
        Status = newValue switch
        {
            SprayMode.Animated => "Modo animado: añade una imagen por lienzo o suelta un GIF. El juego lo reproduce a 5 FPS.",
            SprayMode.Lenticular => "Modo lenticular: una imagen se ve de cerca y otra de lejos.",
            _ => string.Empty,
        };
    }

    [RelayCommand(CanExecute = nameof(CanAddSlot))]
    private void AddSlot()
    {
        if (!CanAddSlot)
        {
            return;
        }

        if (Mode == SprayMode.Lenticular)
        {
            Slots.Insert(1, new CanvasSlot(string.Empty));
            SelectedSlot = Slots[1];
        }
        else if (_gifGroup != 0)
        {
            FillFromTimeline(Slots.Count + 1);
            return;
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

        if (slot.Group != 0 && slot.Group == _gifGroup)
        {
            FillFromTimeline(Slots.Count - 1);
            return;
        }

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

    /// <summary>A file dropped on one of the small canvases.</summary>
    public Task LoadIntoSlot(string path, CanvasSlot slot) => LoadIntoAsync(path, slot);

    private Task LoadIntoAsync(string path, CanvasSlot? target) => LoadingAsync("Cargando imagen", async () =>
    {
        if (!IsSupportedImage(path))
        {
            throw new ModLoaderException(ErrorCode.Unsupported, "Ese archivo no es una imagen compatible (PNG, JPG, GIF, BMP o WEBP).");
        }

        var loaded = await Task.Run(() => Decode(path));
        var name = SprayBuilder.SanitizeName(Path.GetFileNameWithoutExtension(path));
        if (loaded.Frames.Count > 1)
        {
            StartNewSpray(name, SprayMode.Animated);
            await SetTimelineAsync(loaded.Frames);
            Status = string.Format(CultureInfo.CurrentCulture, "GIF de {0:0.0} s cargado. Elige en la línea de tiempo qué parte usar (hasta {1} fotogramas a 5 FPS).", loaded.TotalSeconds, MaxFrames);
            return;
        }

        if (Mode == SprayMode.Static)
        {
            StartNewSpray(name, SprayMode.Static);
        }
        else if (string.IsNullOrWhiteSpace(SprayName))
        {
            SprayName = name;
        }

        var slot = target ?? SelectedSlot;
        if (slot.Group != 0 && slot.Group == _gifGroup)
        {
            // A picture replaces one frame of the GIF: the frames stay as they are, but no longer follow the timeline.
            foreach (var s in Slots.Where(s => s.Group == _gifGroup))
            {
                s.Group = 0;
            }

            ForgetTimeline();
        }

        var image = loaded.Frames[0];
        slot.Group = 0;
        slot.Original = image;
        slot.SetWorking(AutoTrim ? ImageOps.TrimTransparent([image])[0] : image);
        slot.Placement = Fit(slot.Working!);
        SelectedSlot = slot;
        SlotsChanged();
    });

    /// <summary>Clears every canvas for a new spray of <paramref name="mode"/>.</summary>
    private void StartNewSpray(string name, SprayMode mode)
    {
        _editingName = null;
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
        SprayName = name;
        SlotsChanged();
    }

    private static LoadedImage Decode(string path)
    {
        LoadedImage loaded;
        try
        {
            loaded = WicImageLoader.Load(path, MaxTimelineFrames, sampleFps: SprayBuilder.AnimationFps);
        }
        catch (Exception ex) when (ex is NotSupportedException or FormatException or ArgumentException or InvalidOperationException)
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

    /// <summary>Takes the frames (already at 5 FPS) as the timeline and fills the canvases from its start.</summary>
    private async Task SetTimelineAsync(IReadOnlyList<RgbaImage> frames)
    {
        _gif = frames;
        _gifGroup = _nextGroup++;
        _gifBackgroundRemoved = false;
        _gifTrimmed = false;
        var thumbs = await Task.Run(() => frames.Select(f => WicImageLoader.ToBitmap(ImageOps.Fit(f, 40, 40, FitMode.Contain))).ToList());
        Timeline.Clear();
        for (var i = 0; i < thumbs.Count; i++)
        {
            Timeline.Add(new TimelineFrame(i, thumbs[i]));
        }

        HasTimeline = frames.Count > 1;
        SetTimelineStartQuietly(0);
        FillFromTimeline(Math.Clamp(frames.Count, 2, MaxFrames));
    }

    private void ForgetTimeline()
    {
        _gif = [];
        _gifGroup = 0;
        Timeline.Clear();
        HasTimeline = false;
        TimelineText = string.Empty;
    }

    /// <summary>Set while the start is moved by code, so the canvases are not refilled twice.</summary>
    private bool _movingStart;

    private void SetTimelineStartQuietly(int value)
    {
        _movingStart = true;
        try
        {
            TimelineStart = value;
        }
        finally
        {
            _movingStart = false;
        }
    }

    partial void OnTimelineStartChanged(int value)
    {
        if (!_movingStart && _gifGroup != 0)
        {
            FillFromTimeline(Slots.Count(s => s.Group == _gifGroup));
        }
    }

    [RelayCommand]
    private void SetTimelineStart(TimelineFrame? frame)
    {
        if (frame is not null)
        {
            TimelineStart = Math.Min(frame.Index, TimelineMaxStart);
        }
    }

    /// <summary>Puts <paramref name="count"/> frames of the timeline, from <see cref="TimelineStart"/>, on the canvases (redoing the clean-ups).</summary>
    private void FillFromTimeline(int count)
    {
        count = Math.Clamp(count, 1, Math.Min(MaxFrames, _gif.Count));
        TimelineMaxStart = Math.Max(0, _gif.Count - count);
        if (TimelineStart > TimelineMaxStart)
        {
            SetTimelineStartQuietly(TimelineMaxStart);
        }

        var frames = _gif.Skip(TimelineStart).Take(count).ToList();
        IReadOnlyList<RgbaImage> working = frames;
        if (_gifBackgroundRemoved)
        {
            working = BackgroundRemover.Remove(working);
        }

        if (_gifTrimmed || AutoTrim)
        {
            working = ImageOps.TrimTransparent(working);
        }

        var previous = Slots.FirstOrDefault(s => s.Group == _gifGroup && s.HasImage);
        var keepPlacement = previous is not null && previous.Working!.Width == working[0].Width && previous.Working.Height == working[0].Height;
        var placement = keepPlacement ? previous!.Placement : Fit(working[0]);
        var selected = Math.Max(0, Slots.IndexOf(SelectedSlot));
        Slots.Clear();
        for (var i = 0; i < working.Count; i++)
        {
            var slot = new CanvasSlot(string.Empty) { Original = frames[i], Group = _gifGroup };
            slot.SetWorking(working[i]);
            slot.Placement = placement;
            Slots.Add(slot);
        }

        if (Slots.Count < 2)
        {
            Slots.Add(new CanvasSlot(string.Empty));
        }

        foreach (var t in Timeline)
        {
            t.InRange = t.Index >= TimelineStart && t.Index < TimelineStart + working.Count;
        }

        double fps = SprayBuilder.AnimationFps;
        TimelineText = string.Format(CultureInfo.CurrentCulture, "Se usan {0:0.0} s ({1} fotogramas) desde el segundo {2:0.0} · el GIF dura {3:0.0} s",
            working.Count / fps, working.Count, TimelineStart / fps, _gif.Count / fps);
        SelectedSlot = Slots[Math.Min(selected, Slots.Count - 1)];
        SlotsChanged();
    }

    // ---------- Editing ----------

    /// <summary>The slots an edit applies to: the whole GIF for one of its frames, otherwise the selected canvas.</summary>
    private List<CanvasSlot> EditTargets() =>
        SelectedSlot.Group != 0 ? [.. Slots.Where(s => s.Group == SelectedSlot.Group && s.HasImage)] : SelectedSlot.HasImage ? [SelectedSlot] : [];

    [RelayCommand]
    private Task RemoveBackground() => RunAsync("Quitando el fondo", async () =>
    {
        var targets = EditTargets();
        if (targets.Count == 0)
        {
            return;
        }

        if (BackgroundRemover.EstimateBackground(targets[0].Working!) is null)
        {
            Status = "El borde ya es transparente: no hay fondo que quitar.";
            return;
        }

        var source = targets.Select(s => s.Working!).ToList();
        var autoTrim = AutoTrim;
        var result = await Task.Run(() =>
        {
            var cleared = BackgroundRemover.Remove(source);
            return autoTrim ? ImageOps.TrimTransparent(cleared) : cleared;
        });
        if (targets[0].Group != 0 && targets[0].Group == _gifGroup)
        {
            _gifBackgroundRemoved = true;
        }

        ApplyWorking(targets, result, fit: autoTrim);
        Status = "Fondo eliminado. «Restaurar» lo devuelve.";
    });

    [RelayCommand]
    private void Restore()
    {
        var targets = EditTargets();
        if (targets.Count == 0)
        {
            return;
        }

        if (targets[0].Group != 0 && targets[0].Group == _gifGroup)
        {
            _gifBackgroundRemoved = false;
            _gifTrimmed = false;
        }

        ApplyWorking(targets, [.. targets.Select(s => s.Original ?? s.Working!)], fit: true);
    }

    [RelayCommand]
    private void Trim()
    {
        var targets = EditTargets();
        if (targets.Count == 0)
        {
            return;
        }

        var source = targets.Select(s => s.Working!).ToList();
        var trimmed = ImageOps.TrimTransparent(source);
        if (trimmed[0].Width == source[0].Width && trimmed[0].Height == source[0].Height)
        {
            Status = "No hay márgenes transparentes que recortar.";
            return;
        }

        if (targets[0].Group != 0 && targets[0].Group == _gifGroup)
        {
            _gifTrimmed = true;
        }

        ApplyWorking(targets, trimmed, fit: true);
    }

    private void ApplyWorking(List<CanvasSlot> targets, IReadOnlyList<RgbaImage> images, bool fit)
    {
        var sameSize = targets[0].Working!.Width == images[0].Width && targets[0].Working!.Height == images[0].Height;
        var placement = fit || !sameSize ? Fit(images[0]) : targets[0].Placement;
        for (var i = 0; i < targets.Count; i++)
        {
            targets[i].SetWorking(images[i]);
            targets[i].Placement = placement;
        }

        SlotsChanged();
    }

    /// <summary>
    /// «Eliminar Imagen»: empties the selected canvas (all of a GIF's frames) and forgets the image. With nothing left
    /// the creator goes back to its initial state.
    /// </summary>
    [RelayCommand]
    private void ClearImage()
    {
        var gifFrame = SelectedSlot.Group != 0 && SelectedSlot.Group == _gifGroup;
        foreach (var slot in gifFrame ? Slots.Where(s => s.Group == _gifGroup).ToList() : [SelectedSlot])
        {
            slot.Clear();
        }

        if (gifFrame)
        {
            ForgetTimeline();
        }

        EndGesture();
        if (Slots.All(s => !s.HasImage))
        {
            _buildVersion++; // a conversion still running is dropped
            _editingName = null;
            _isStale = false;
            IsBuilding = false;
            IsOverLimit = false;
            ResultText = "Sin imagen";
            ResultHint = string.Empty;
            SprayName = string.Empty;
            SelectWithoutLoading(null);
            Status = "Lienzo vacío.";
        }

        SlotsChanged();
    }

    /// <summary>The whole image centred on the canvas at the largest size that fits.</summary>
    private static Rect Fit(RgbaImage image)
    {
        var s = Math.Min(CanvasSize / image.Width, CanvasSize / image.Height);
        return new Rect((CanvasSize - (image.Width * s)) / 2, (CanvasSize - (image.Height * s)) / 2, image.Width * s, image.Height * s);
    }

    [RelayCommand]
    private void FitToCanvas()
    {
        if (SelectedSlot.Working is { } image)
        {
            var r = Fit(image);
            SetRect(r.X, r.Y, r.Width, r.Height);
        }
    }

    // ---------- Canvas gestures (called by the view; coordinates in canvas pixels) ----------

    public void BeginGesture()
    {
        _gestureStart = new Rect(ImageLeft, ImageTop, ImageWidth, ImageHeight);
        IsGesturing = HasImage;
    }

    public void EndGesture()
    {
        IsGesturing = false;
        ShowSnap(null, null);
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
        if (!HasImage)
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
        SetRect(x, y, _gestureStart.Width, _gestureStart.Height);
    }

    /// <summary>Scales from a corner (0 top-left, 1 top-right, 2 bottom-right, 3 bottom-left) keeping the aspect ratio; the opposite corner stays put.</summary>
    public void ResizeCorner(int corner, Point at, bool snap = true)
    {
        if (!HasImage)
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
        SetRect(left ? anchorX - w : anchorX, top ? anchorY - h : anchorY, w, h);
    }

    /// <summary>Mouse wheel: scales around the pointer.</summary>
    public void ZoomAt(Point at, double factor)
    {
        if (!HasImage)
        {
            return;
        }

        var f = ClampScale(ImageWidth, factor);
        SetRect(at.X - ((at.X - ImageLeft) * f), at.Y - ((at.Y - ImageTop) * f), ImageWidth * f, ImageHeight * f);
    }

    /// <summary>Keeps the image between 8 px and 8 canvases wide.</summary>
    private static double ClampScale(double width, double factor) => Math.Clamp(width * factor, 8, CanvasSize * 8) / width;

    /// <summary>Moves the selected canvas's image (and the other frames of its GIF, which stay aligned).</summary>
    private void SetRect(double left, double top, double width, double height)
    {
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

    private sealed record BuildInput(SprayMode Mode, IReadOnlyList<SlotInput> Slots, string Name);

    /// <summary>The spray, and per canvas what the game will show (null for empty canvases) with its resolution.</summary>
    private sealed record BuildOutput(SprayResult Spray, bool Empty, IReadOnlyList<(BitmapSource Image, int Size)?> Results, string? Missing);

    private BuildInput Capture() => new(Mode, [.. Slots.Select(s => new SlotInput(s.Working, s.Placement))], SprayName);

    /// <summary>Lays a canvas out at <paramref name="size"/> px (placements are in 256 px canvas units).</summary>
    private static RgbaImage Render(SlotInput slot, int size)
    {
        var k = size / CanvasSize;
        var p = slot.Placement;
        return ImageOps.Place(slot.Image!, size, size, p.Width * k / slot.Image!.Width, p.Height * k / slot.Image.Height, p.X * k, p.Y * k);
    }

    private static BuildOutput Build(BuildInput input)
    {
        var filled = input.Slots.Select((s, i) => (Slot: s, Index: i)).Where(x => x.Slot.Image is not null).ToList();
        var results = new (BitmapSource Image, int Size)?[input.Slots.Count];
        SprayResult spray;
        string? missing = null;
        bool empty;
        if (input.Mode == SprayMode.Lenticular)
        {
            // Close at 512, then each next distance at half: 512 / 256 / 128 (or 512 / 256 without a medium canvas).
            var levels = new List<RgbaImage>();
            var levelOf = new int[input.Slots.Count];
            for (var i = 0; i < input.Slots.Count; i++)
            {
                levelOf[i] = -1;
                if (input.Slots[i].Image is not null)
                {
                    levelOf[i] = levels.Count;
                    levels.Add(Render(input.Slots[i], SprayBuilder.MaxSize >> levels.Count));
                }
            }

            if (input.Slots[0].Image is null)
            {
                missing = "Falta la imagen de «Cerca».";
            }
            else if (input.Slots[^1].Image is null)
            {
                missing = "Falta la imagen de «Lejos»: de momento se verá la misma de cerca y de lejos.";
            }

            empty = levels.All(l => ImageOps.VisibleBounds(l) is null);
            spray = SprayBuilder.BuildLenticular(input.Name, levels);
            for (var i = 0; i < input.Slots.Count; i++)
            {
                if (levelOf[i] >= 0)
                {
                    var decoded = VtfFile.ReadFrames(spray.Vtf, levelOf[i])[0];
                    results[i] = (WicImageLoader.ToBitmap(decoded), decoded.Width);
                }
            }
        }
        else
        {
            var frames = filled.Select(x => Render(x.Slot, SprayBuilder.MaxSize)).ToList();
            empty = frames.All(f => ImageOps.VisibleBounds(f) is null);
            spray = SprayBuilder.BuildForGame(input.Name, frames, SprayBuilder.AnimationFps);
            var decoded = VtfFile.ReadFrames(spray.Vtf);
            for (var i = 0; i < filled.Count && i < decoded.Count; i++)
            {
                results[filled[i].Index] = (WicImageLoader.ToBitmap(decoded[i]), decoded[i].Width);
            }

            if (input.Mode == SprayMode.Animated && filled.Count < 2)
            {
                missing = "Añade al menos dos fotogramas para que se mueva.";
            }
        }

        return new BuildOutput(spray, empty, results, missing);
    }

    /// <summary>Rebuilds the VTF a moment after the last change (drags fire many changes) and shows its real result.</summary>
    private void ScheduleBuild()
    {
        _isStale = true;
        UpdateResultVisibility();
        if (!AnyImage)
        {
            return;
        }

        _ = BuildPreviewAsync(++_buildVersion);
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
        catch (ModLoaderException ex)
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
        ResultText = string.Format(CultureInfo.CurrentCulture, "{0}×{1} · {2} · {3:0.0} KB{4}",
            info.Width, info.Height, FormatName(info.Format), spray.Vtf.Length / 1024d, info.Frames > 1 ? $" · {info.Frames} fotogramas" : string.Empty);
        ResolutionText = string.Format(CultureInfo.CurrentCulture, "{0} × {0}", info.Width);
        IsOverLimit = spray.Vtf.Length > SprayBuilder.SafeLimitBytes;
        ResultHint = output.Empty ? "El lienzo está vacío: mueve la imagen dentro del cuadro."
            : IsOverLimit ? "Supera 511 KB: el juego podría no mostrarlo."
            : output.Missing ?? string.Join(" ", spray.Warnings);
        for (var i = 0; i < Slots.Count && i < output.Results.Count; i++)
        {
            Slots[i].Result = output.Results[i]?.Image;
            Slots[i].SizeLabel = output.Results[i] is { } r ? string.Format(CultureInfo.CurrentCulture, "{0} × {0}", r.Size) : string.Empty;
        }

        _isStale = false;
        ResultImage = SelectedSlot.Result;
        UpdateResultVisibility();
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

    /// <summary>«Añadir a la carpeta de Sprays»: saves the spray in the game format; a spray opened from the list is replaced.</summary>
    [RelayCommand(CanExecute = nameof(CanInstall))]
    private Task Install() => RunAsync("Guardando spray", async () =>
    {
        if (!AnyImage)
        {
            return;
        }

        if (State.GameRunning)
        {
            Dialogs.Info("Sprays", "Cierra Left 4 Dead 2 para guardar sprays: el juego tiene abiertos sus archivos.");
            return;
        }

        var gs = Context.RequireGame();
        var input = Capture();
        var output = await Task.Run(() => Build(input));
        var spray = output.Spray;
        ShowResult(output);
        if (output.Empty)
        {
            Dialogs.ShowError("Sprays", "El lienzo está vacío: mueve la imagen dentro del cuadro antes de guardar.");
            return;
        }

        if (spray.Vtf.Length > SprayBuilder.SafeLimitBytes)
        {
            Dialogs.ShowError("Sprays", "El spray supera 511 KB y el juego podría no mostrarlo.");
            return;
        }

        var replace = false;
        var replaceForeign = false;
        if (gs.Sprays.Exists(spray.Name))
        {
            var editingThis = string.Equals(_editingName, spray.Name, StringComparison.OrdinalIgnoreCase);
            if (gs.Sprays.IsOwned(spray.Name))
            {
                if (!Dialogs.Confirm("Reemplazar spray", $"Ya hay un spray de EITOX llamado «{spray.Name}». ¿Reemplazarlo por este? (Se guarda una copia antes.)", confirmText: "Reemplazar"))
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

        var equipped = string.Equals(EquippedName(gs), spray.Name, StringComparison.OrdinalIgnoreCase);
        await Task.Run(() =>
        {
            if (replaceForeign)
            {
                gs.Sprays.Remove(spray.Name, userConfirmed: true);
            }

            return gs.Sprays.Install(spray, replaceOwn: replace);
        });
        _editingName = spray.Name;
        await RefreshLibraryAsync(highlight: spray.Name);
        Status = equipped
            ? $"«{spray.Name}» guardado; ya es tu spray en el juego."
            : $"«{spray.Name}» guardado en Mis Sprays. Pulsa «Equipar en el juego» para usarlo.";
    });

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
                var spray = new SprayResult(name, data, SprayBuilder.BuildVmt(name, info.Width, rate), SprayBuilder.BuildUiVmt(name, rate), info, []);
                var owned = gs.Sprays.IsOwned(name);
                if (!owned)
                {
                    gs.Sprays.Remove(name, userConfirmed: true);
                }

                gs.Sprays.Install(spray, replaceOwn: owned);
            });
        }

        gs.Config.ApplyBlock("spray", [SprayInstaller.SelectionLine(name)]);
        await RefreshLibraryAsync(highlight: name);
        Status = State.GameRunning
            ? $"«{entry.FileName}» equipado. Se aplicará la próxima vez que abras el juego."
            : $"«{entry.FileName}» equipado: será tu spray al abrir el juego.";
    });

    private bool CanEquip => SelectedEntry is not null;

    /// <summary>
    /// The spray the game uses: the last <c>cl_logofile</c> of EITOX's autoexec block (run last), otherwise the one the game
    /// saved in <c>cfg/config.cfg</c>. Only the file name counts.
    /// </summary>
    private static string? EquippedName(GameServices gs)
    {
        try
        {
            var line = gs.Config.LoadAutoexec().GetBlock("spray")?.LastOrDefault(l => LogoFileLine().IsMatch(l));
            if (line is null)
            {
                var config = Path.Combine(gs.Game.GameDir, "cfg", "config.cfg");
                line = System.IO.File.Exists(config) ? LogoFileLine().Matches(System.IO.File.ReadAllText(config)).LastOrDefault()?.Value : null;
            }

            return line is not null && LogoFileLine().Match(line) is { Success: true } m
                ? Path.GetFileNameWithoutExtension(m.Groups[1].Value.Trim().Replace('\\', '/'))
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            return null;
        }
    }

    // ---------- Mis Sprays ----------

    partial void OnSelectedEntryChanged(SprayEntry? value)
    {
        if (!_selectingByCode && value is not null)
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
        var (frames, levels) = await Task.Run(() =>
        {
            var data = System.IO.File.ReadAllBytes(path);
            var lenticular = SprayBuilder.ReadLenticularLevels(data);
            return (LimitSize(VtfFile.ReadFrames(data)), lenticular);
        });

        if (frames.Count > 1)
        {
            StartNewSpray(entry.File.Name, SprayMode.Animated);
            await SetTimelineAsync([.. frames.Take(MaxTimelineFrames)]);
        }
        else if (levels is not null)
        {
            StartNewSpray(entry.File.Name, SprayMode.Lenticular);
            Slots.Clear();
            foreach (var level in levels)
            {
                var slot = new CanvasSlot(string.Empty) { Original = level };
                slot.SetWorking(level);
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
            slot.SetWorking(frames[0]);
            slot.Placement = Fit(frames[0]);
            SlotsChanged();
        }

        _editingName = entry.File.Name;
        SelectWithoutLoading(entry);
        Status = $"«{entry.FileName}» abierto en el lienzo. Guárdalo con el mismo nombre para reemplazarlo.";
    });

    [RelayCommand]
    private Task Delete(SprayEntry? entry) => RunAsync("Quitando spray", async () =>
    {
        if (entry is null)
        {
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
        if (gs.Config.LoadAutoexec().GetBlock("spray") is { } block && block.Any(l => l.Contains($"/{name}.vtf", StringComparison.OrdinalIgnoreCase)))
        {
            gs.Config.RemoveBlock("spray");
        }

        if (string.Equals(_editingName, name, StringComparison.OrdinalIgnoreCase))
        {
            _editingName = null; // the canvas keeps the image; saving it now creates a new spray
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
            System.Diagnostics.Process.Start("explorer.exe", $"\"{dir}\"")?.Dispose();
        }
    }

    /// <summary>Folder button: shows the .vtf of the spray on the canvas (or the selected one) in the Windows explorer.</summary>
    [RelayCommand]
    private void RevealFile()
    {
        var name = _editingName ?? SelectedEntry?.File.Name;
        if (Context.GameServices?.Sprays.SpraysDir is not { } dir)
        {
            return;
        }

        var file = name is null ? null : Path.Combine(dir, name + ".vtf");
        if (file is not null && System.IO.File.Exists(file))
        {
            System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{file}\"")?.Dispose();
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
        var (files, equipped) = await Task.Run(() => (gs.Sprays.ListLibrary(), EquippedName(gs)));
        Library.Clear();
        foreach (var f in files)
        {
            Library.Add(new SprayEntry(f) { IsEquipped = string.Equals(f.Name, equipped, StringComparison.OrdinalIgnoreCase) });
        }

        LibraryCount = files.Count == 1 ? "1 archivo" : $"{files.Count} archivos";
        LibraryHint = files.Count == 0 ? "Aún no hay sprays en left4dead2\\sprays." : string.Empty;
        var selected = keep is null ? null : Library.FirstOrDefault(e => string.Equals(e.File.Name, keep, StringComparison.OrdinalIgnoreCase));
        SelectWithoutLoading(selected);
        if (highlight is not null && selected is not null)
        {
            _ = FlashAsync(selected);
        }

        foreach (var entry in Library.ToList())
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
