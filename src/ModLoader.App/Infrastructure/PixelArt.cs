using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// The pixel art in Assets/Pixel (made by scripts/arte/refugio.py): strips of frames at native size, left to right.
/// Everything is drawn nearest-neighbour with every art pixel covering whole device pixels, whatever the screen scaling.
/// </summary>
public static class PixelArt
{
    /// <summary>Size of one art pixel in the interface, in DIPs.</summary>
    public const double DefaultPixel = 2;

    private static readonly Dictionary<string, BitmapSource[]> Strips = [];

    /// <summary>The frames of a strip («objetos/botiquin»). With <paramref name="frames"/> 0 the cells are square.</summary>
    public static IReadOnlyList<BitmapSource> Load(string name, int frames = 0)
    {
        if (Strips.TryGetValue(name, out var known))
        {
            return known;
        }

        var strip = new BitmapImage(new Uri($"pack://application:,,,/EITOX;component/Assets/Pixel/{name}.png"));
        var count = frames > 0 ? frames : Math.Max(1, strip.PixelWidth / strip.PixelHeight);
        var width = strip.PixelWidth / count;
        var cells = new BitmapSource[count];
        for (var i = 0; i < count; i++)
        {
            cells[i] = new CroppedBitmap(strip, new Int32Rect(i * width, 0, width, strip.PixelHeight));
            cells[i].Freeze();
        }

        return Strips[name] = cells;
    }

    /// <summary>DIPs per art pixel nearest to <paramref name="wanted"/> that is a whole number of device pixels.</summary>
    public static double Snap(Visual visual, double wanted) => Snap(VisualTreeHelper.GetDpi(visual).DpiScaleX * UiPrefs.Current.Scale, wanted);

    /// <summary>The same, for a known screen scale (1.25 = 125 %). A tie goes to the smaller.</summary>
    public static double Snap(double scale, double wanted) => Math.Max(1, Math.Round((wanted * scale) - 0.01)) / scale;

    /// <summary>A plain colour to draw with: «#FFD27A».</summary>
    internal static SolidColorBrush Paint(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    /// <summary>Position inside a loop of <paramref name="length"/>, also for negative values.</summary>
    internal static int Wrap(int value, int length) => ((value % length) + length) % length;
}

/// <summary>
/// One clock for every animation, 12 frames per second like old games. It only runs while there is something to move on
/// screen, animations are on, the window is not minimized and the game is closed.
/// </summary>
public static class PixelClock
{
    public const int FramesPerSecond = 12;

    private static readonly DispatcherTimer Timer = Create();
    private static event Action? Ticked;

    /// <summary>The window is minimized or the game is open: the computer is busy with better things.</summary>
    public static bool Paused
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            field = value;
            Update();
            PausedChanged?.Invoke();
        }
    }

    /// <summary>For what has a rhythm of its own (the living scenes).</summary>
    public static event Action? PausedChanged;

    public static void Add(Action tick)
    {
        Ticked += tick;
        Update();
    }

    public static void Remove(Action tick)
    {
        Ticked -= tick;
        Update();
    }

    private static void Update() => Timer.IsEnabled = Ticked is not null && !Paused && UiPrefs.Current.Animate;

    private static DispatcherTimer Create()
    {
        var timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromSeconds(1d / FramesPerSecond) };
        timer.Tick += (_, _) => Ticked?.Invoke();
        UiPrefs.Current.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(UiPrefs.Animate))
            {
                Ticked?.Invoke(); // switched off: every drawing goes back to its still picture
                Update();
            }
        };
        return timer;
    }
}

/// <summary>
/// A drawing that moves with the clock, only while it can be seen and still when animations are off. Decoration: the mouse
/// and the screen readers skip it.
/// </summary>
public abstract class PixelElement : FrameworkElement
{
    private bool _running;

    protected PixelElement()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        IsHitTestVisible = false;
        IsVisibleChanged += (_, _) => UpdateClock();
        Loaded += (_, _) => UpdateClock();
        Unloaded += (_, _) => UpdateClock();
    }

    /// <summary>There is something to move now. Call <see cref="UpdateClock"/> when it changes.</summary>
    protected abstract bool Moves { get; }

    /// <summary>The next frame.</summary>
    protected abstract void Advance();

    /// <summary>Back to the still picture.</summary>
    protected abstract void Still();

    protected void UpdateClock()
    {
        var run = IsLoaded && IsVisible && Moves;
        if (run == _running)
        {
            return;
        }

        _running = run;
        if (run)
        {
            PixelClock.Add(Tick);
        }
        else
        {
            PixelClock.Remove(Tick);
            Still();
        }
    }

    private void Tick()
    {
        if (UiPrefs.Current.Animate)
        {
            Advance();
        }
        else
        {
            Still();
        }
    }
}

/// <summary>A strip of <see cref="PixelArt"/> on screen.</summary>
public sealed class PixelSprite : PixelElement
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(nameof(Source), typeof(string), typeof(PixelSprite),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((PixelSprite)d).Restart()));

    public static readonly DependencyProperty PlayingProperty = DependencyProperty.Register(nameof(Playing), typeof(bool), typeof(PixelSprite),
        new FrameworkPropertyMetadata(true, (d, _) => ((PixelSprite)d).Restart()));

    public static readonly DependencyProperty PixelProperty = DependencyProperty.Register(nameof(Pixel), typeof(double), typeof(PixelSprite),
        new FrameworkPropertyMetadata(PixelArt.DefaultPixel, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ActionProperty = DependencyProperty.Register(nameof(Action), typeof(string), typeof(PixelSprite), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ActingProperty = DependencyProperty.Register(nameof(Acting), typeof(bool), typeof(PixelSprite),
        new PropertyMetadata(false, (d, e) => ((PixelSprite)d).Act((bool)e.NewValue)));

    private int _tick;
    private int _shown;
    private int _acting = -1;

    /// <summary>Strip inside Assets/Pixel, without extension: «objetos/botiquin».</summary>
    public string Source
    {
        get => (string)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>False: the first frame, still. Menu icons play only under the pointer or when they are the current section.</summary>
    public bool Playing
    {
        get => (bool)GetValue(PlayingProperty);
        set => SetValue(PlayingProperty, value);
    }

    /// <summary>DIPs per art pixel, before snapping to the screen.</summary>
    public double Pixel
    {
        get => (double)GetValue(PixelProperty);
        set => SetValue(PixelProperty, value);
    }

    /// <summary>Another strip of the same size with what the object does, once, each time <see cref="Acting"/> turns on.</summary>
    public string Action
    {
        get => (string)GetValue(ActionProperty);
        set => SetValue(ActionProperty, value);
    }

    /// <summary>The pointer or the keyboard is on the object.</summary>
    public bool Acting
    {
        get => (bool)GetValue(ActingProperty);
        set => SetValue(ActingProperty, value);
    }

    /// <summary>Number of frames when the cells are not square; 0 works it out.</summary>
    public int Frames { get; set; }

    /// <summary>Clock ticks each frame stays (1 = 12 per second).</summary>
    public int Hold { get; set; } = 1;

    /// <summary>Ticks the last frame waits before starting again, so an object shines from time to time.</summary>
    public int Rest { get; set; }

    /// <summary>Shifts the start, so several equal sprites do not move in step.</summary>
    public int Offset { get; set; }

    protected override bool Moves => Playing && !string.IsNullOrEmpty(Source) && Strip.Count > 1;

    private IReadOnlyList<BitmapSource> Strip => PixelArt.Load(Source, Frames);

    protected override Size MeasureOverride(Size availableSize)
    {
        if (string.IsNullOrEmpty(Source))
        {
            return default;
        }

        var cell = Strip[0];
        var pixel = PixelArt.Snap(this, Pixel);
        return new Size(cell.PixelWidth * pixel, cell.PixelHeight * pixel);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (!string.IsNullOrEmpty(Source))
        {
            drawingContext.DrawImage(_acting >= 0 ? PixelArt.Load(Action)[_acting] : Strip[Math.Min(_shown, Strip.Count - 1)], new Rect(MeasureOverride(default)));
        }
    }

    protected override void Advance()
    {
        if (_acting >= 0)
        {
            // When it ends, the object rests a while before it shines again.
            _acting = _acting + 1 < PixelArt.Load(Action).Count ? _acting + 1 : -1;
            _tick = Strip.Count * Hold;
            _shown = 0;
            InvalidateVisual();
            return;
        }

        var count = Strip.Count;
        var step = (_tick++ + Offset) % ((count * Hold) + Rest) / Hold;
        Show(Math.Min(step, count - 1));
    }

    protected override void Still()
    {
        if (_acting >= 0)
        {
            _acting = -1;
            InvalidateVisual();
        }

        Show(0);
    }

    private void Act(bool acting)
    {
        if (acting && _acting < 0 && Action.Length > 0 && UiPrefs.Current.Animate)
        {
            _acting = 0;
            InvalidateVisual();
        }
    }

    private void Restart()
    {
        _tick = 0;
        Show(0);
        UpdateClock();
    }

    private void Show(int frame)
    {
        if (_shown != frame)
        {
            _shown = frame;
            InvalidateVisual();
        }
    }
}

/// <summary>
/// The corners of an 8-bit box: the last pixel of each corner is missing. With <c>px:Pixel.Cut="2"</c> on a box whose edge is
/// 2 thick, the outline looks like the ones in old games. The cut follows WPF's own rounding of the edge.
/// </summary>
public static class Pixel
{
    public static readonly DependencyProperty CutProperty = DependencyProperty.RegisterAttached("Cut", typeof(double), typeof(Pixel), new PropertyMetadata(0d, OnCutChanged));

    public static double GetCut(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (double)element.GetValue(CutProperty);
    }

    public static void SetCut(DependencyObject element, double value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(CutProperty, value);
    }

    private static void OnCutChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
        {
            return;
        }

        element.SizeChanged -= Clip;
        if ((double)e.NewValue > 0)
        {
            element.SizeChanged += Clip;
            Clip(element, null);
        }
        else
        {
            element.Clip = null;
        }
    }

    private static void Clip(object sender, SizeChangedEventArgs? e)
    {
        var element = (FrameworkElement)sender;
        var scale = VisualTreeHelper.GetDpi(element).DpiScaleX;
        var c = Math.Max(1, Math.Round(GetCut(element) * scale)) / scale;
        double w = element.ActualWidth, h = element.ActualHeight;
        if (w <= c * 2 || h <= c * 2)
        {
            return;
        }

        var shape = new StreamGeometry();
        using (var g = shape.Open())
        {
            g.BeginFigure(new Point(c, 0), isFilled: true, isClosed: true);
            g.PolyLineTo(
                [new(w - c, 0), new(w - c, c), new(w, c), new(w, h - c), new(w - c, h - c), new(w - c, h), new(c, h), new(c, h - c), new(0, h - c), new(0, c), new(c, c)],
                isStroked: false, isSmoothJoin: false);
        }

        shape.Freeze();
        element.Clip = shape;
    }
}
