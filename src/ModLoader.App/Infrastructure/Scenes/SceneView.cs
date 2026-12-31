using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ModLoader.App.Infrastructure.Scenes;

/// <summary>What a page puts inside the scene it shows, made of its same pixels (the figures of the contours, for example).</summary>
public interface ISceneGuest
{
    /// <summary>It looks different now: paint it again even when nothing moves.</summary>
    event Action? Changed;

    /// <param name="view">The part of the canvas that can be seen.</param>
    void Paint(PixelCanvas art, Int32Rect view, double t);
}

/// <summary>
/// Shows a living scene filling its space: every art pixel is a whole number of screen pixels and the ground always
/// touches the bottom. It moves only while it can be seen (page shown, window not minimized, game closed) and animations are on.
/// Changing <see cref="Scene"/> melts one into the other.
/// <para>
/// As a preview of the game it leaves out some floor (<see cref="Below"/>) and can come closer (<see cref="Zoom"/>), get
/// brighter (<see cref="Gamma"/>), look around (<see cref="Turning"/>) and have somebody in it (<see cref="Guest"/>).
/// </para>
/// </summary>
public sealed class SceneView : FrameworkElement
{
    /// <summary>Pictures a second: 24 in front; behind a page, fewer are enough.</summary>
    public static readonly DependencyProperty PaceProperty = DependencyProperty.Register(nameof(Pace), typeof(int), typeof(SceneView),
        new PropertyMetadata(24, (d, e) => ((SceneView)d)._timer.Interval = TimeSpan.FromSeconds(1.0 / (int)e.NewValue)));

    /// <summary>Seconds one scene takes to become another.</summary>
    internal const double Melt = 0.9;

    /// <summary>Screen pixels an art pixel may lack to fill the height before going to the next whole size: a sliver of sky is drawn twice instead.</summary>
    private const double Short = 0.12;

    /// <summary>The scenes keep going where they were when the page comes back.</summary>
    private static readonly Stopwatch Time = Stopwatch.StartNew();

    public static readonly DependencyProperty SceneProperty = DependencyProperty.Register(nameof(Scene), typeof(LivingScene), typeof(SceneView),
        new PropertyMetadata(null, (d, e) => ((SceneView)d).Show(e.NewValue as LivingScene)));

    /// <summary>The least screen pixels an art pixel takes. With 3, a little closer and a lot closer never look the same.</summary>
    public static readonly DependencyProperty MinPixelProperty = DependencyProperty.Register(nameof(MinPixel), typeof(int), typeof(SceneView),
        new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((SceneView)d).Reframe()));

    /// <summary>Rows of floor left out at the bottom.</summary>
    public static readonly DependencyProperty BelowProperty = DependencyProperty.Register(nameof(Below), typeof(int), typeof(SceneView),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((SceneView)d).Reframe()));

    /// <summary>1 or more: closer, around the centre. The art pixels stay whole.</summary>
    public static readonly DependencyProperty ZoomProperty = DependencyProperty.Register(nameof(Zoom), typeof(double), typeof(SceneView),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((SceneView)d).Reframe()));

    /// <summary>1: as it is. Less, brighter, like the brightness of the game.</summary>
    public static readonly DependencyProperty GammaProperty = DependencyProperty.Register(nameof(Gamma), typeof(double), typeof(SceneView),
        new PropertyMetadata(1.0, (d, e) => ((SceneView)d).SetGamma((double)e.NewValue)));

    /// <summary>Looks to the sides at this pace (1: the mouse as the game brings it); 0 stays still.</summary>
    public static readonly DependencyProperty TurningProperty = DependencyProperty.Register(nameof(Turning), typeof(double), typeof(SceneView),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GuestProperty = DependencyProperty.Register(nameof(Guest), typeof(ISceneGuest), typeof(SceneView),
        new PropertyMetadata(null, (d, e) => ((SceneView)d).Receive(e.OldValue as ISceneGuest, e.NewValue as ISceneGuest)));

    /// <summary>A moment to stay in, in seconds (screenshots); NaN lets the time run.</summary>
    public static double FrozenAt { get; set; } = double.NaN;

    private readonly PixelCanvas _canvas = new();
    private readonly WriteableBitmap _bitmap = new(PixelCanvas.Width, PixelCanvas.Height, 96, 96, PixelFormats.Bgr32, null);
    private readonly DispatcherTimer _timer;
    private PixelCanvas? _before;
    private LivingScene? _shown, _leaving;
    private double _changedAt;
    private byte[]? _light;

    public SceneView()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        ClipToBounds = true;
        IsHitTestVisible = false;
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromSeconds(1.0 / Pace) };
        _timer.Tick += (_, _) => Paint();
        IsVisibleChanged += (_, _) => UpdateClock();
        Loaded += (_, _) =>
        {
            PixelClock.PausedChanged += UpdateClock;
            UiPrefs.Current.PropertyChanged += OnPreference;
            Receive(Guest, Guest);
            Show(Scene);
        };
        Unloaded += (_, _) =>
        {
            PixelClock.PausedChanged -= UpdateClock;
            UiPrefs.Current.PropertyChanged -= OnPreference;
            Receive(Guest, null);
            _timer.Stop();
            _shown?.Unload();
            _leaving?.Unload();
            _shown = _leaving = null;
        };
    }

    public LivingScene? Scene
    {
        get => (LivingScene?)GetValue(SceneProperty);
        set => SetValue(SceneProperty, value);
    }

    public int Pace
    {
        get => (int)GetValue(PaceProperty);
        set => SetValue(PaceProperty, value);
    }

    public int MinPixel
    {
        get => (int)GetValue(MinPixelProperty);
        set => SetValue(MinPixelProperty, value);
    }

    public int Below
    {
        get => (int)GetValue(BelowProperty);
        set => SetValue(BelowProperty, value);
    }

    public double Zoom
    {
        get => (double)GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    public double Gamma
    {
        get => (double)GetValue(GammaProperty);
        set => SetValue(GammaProperty, value);
    }

    public double Turning
    {
        get => (double)GetValue(TurningProperty);
        set => SetValue(TurningProperty, value);
    }

    public ISceneGuest? Guest
    {
        get => (ISceneGuest?)GetValue(GuestProperty);
        set => SetValue(GuestProperty, value);
    }

    /// <summary>The time of every scene, and of the side menu that goes with them.</summary>
    internal static double Now => double.IsNaN(FrozenAt) ? Time.Elapsed.TotalSeconds + 4 : FrozenAt;

    private void OnPreference(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        UpdateClock();
        InvalidateVisual(); // another interface scale: another size of art pixel
    }

    /// <summary>It listens to the guest only while it is on screen: the guest belongs to the page and lives longer.</summary>
    private void Receive(ISceneGuest? before, ISceneGuest? now)
    {
        if (before is not null)
        {
            before.Changed -= Paint;
        }

        if (now is not null && IsLoaded)
        {
            now.Changed += Paint;
        }

        Paint();
    }

    /// <summary>Another part of the scene is seen: the guest has to be painted in its new place.</summary>
    private void Reframe()
    {
        if (Guest is not null)
        {
            Paint();
        }
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        Reframe();
    }

    private void SetGamma(double gamma)
    {
        _light = gamma == 1 ? null : [.. Enumerable.Range(0, 256).Select(v => (byte)Math.Round(Math.Pow(v / 255.0, gamma) * 255))];
        Paint();
    }

    private void UpdateClock()
    {
        var moves = IsLoaded && IsVisible && UiPrefs.Current.Animate && !PixelClock.Paused && _shown is not null && double.IsNaN(FrozenAt);
        if (moves)
        {
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }

        Paint();
    }

    /// <summary>Loads it aside and then changes, so what is on screen never waits. The one that is already in memory comes at once.</summary>
    private async void Show(LivingScene? next)
    {
        if (!IsLoaded || next is null || next == _shown)
        {
            return;
        }

        if (next.IsReady)
        {
            next.Load();
        }
        else
        {
            await Task.Run(next.Load);
        }

        if (Scene != next || !IsLoaded || _shown == next)
        {
            next.Unload();
            return;
        }

        _leaving?.Unload();
        _leaving = _shown;
        _shown = next;
        _changedAt = Time.Elapsed.TotalSeconds;
        if (_leaving is not null && (!UiPrefs.Current.Animate || !double.IsNaN(FrozenAt)))
        {
            _leaving.Unload();
            _leaving = null;
        }

        UpdateClock();
    }

    private void Paint()
    {
        if (_shown is not { IsReady: true } scene || !IsVisible)
        {
            return;
        }

        scene.Render(_canvas, Now);
        if (_leaving is not null)
        {
            Dissolve();
        }

        if (Guest is { } guest && RenderSize is { Width: >= 1, Height: >= 1 })
        {
            guest.Paint(_canvas, Visible(), Now);
        }

        if (_light is { } light)
        {
            foreach (ref var p in _canvas.Pixels.AsSpan())
            {
                p = 0xFF000000 | ((uint)light[(p >> 16) & 0xFF] << 16) | ((uint)light[(p >> 8) & 0xFF] << 8) | light[p & 0xFF];
            }
        }

        if (Turning > 0)
        {
            InvalidateVisual();
        }

        _bitmap.WritePixels(new Int32Rect(0, 0, PixelCanvas.Width, PixelCanvas.Height), _canvas.Pixels, PixelCanvas.Width * 4, 0);
    }

    /// <summary>The scene that leaves breaks up in blocks, from the centre out.</summary>
    private void Dissolve()
    {
        var a = (Time.Elapsed.TotalSeconds - _changedAt) / Melt;
        if (a >= 1)
        {
            _leaving!.Unload();
            _leaving = null;
            return;
        }

        const int Block = 10;
        _before ??= new PixelCanvas();
        _leaving!.Render(_before, Now);
        for (var by = 0; by < PixelCanvas.Height / Block; by++)
        {
            for (var bx = 0; bx < PixelCanvas.Width / Block; bx++)
            {
                var far = (Math.Abs(bx - 23.5) / 24 * 0.6) + (Life.Chance((by * 48) + bx) * 0.4);
                if (far > a)
                {
                    for (var y = by * Block; y < (by + 1) * Block; y++)
                    {
                        var at = (y * PixelCanvas.Width) + (bx * Block);
                        _before.Pixels.AsSpan(at, Block).CopyTo(_canvas.Pixels.AsSpan(at, Block));
                    }
                }
            }
        }
    }

    /// <summary>The part of the canvas on screen, in art pixels.</summary>
    private Int32Rect Visible()
    {
        var place = Place();
        var pixel = place.Width / PixelCanvas.Width;
        int left = Math.Max(0, (int)(-place.Left / pixel)), top = Math.Max(0, (int)(-place.Top / pixel));
        return new Int32Rect(left, top, Math.Min(PixelCanvas.Width - left, (int)(RenderSize.Width / pixel)), Math.Min(PixelCanvas.Height - top, (int)(RenderSize.Height / pixel)));
    }

    private Rect Place()
    {
        var place = Place(this, RenderSize, 1, MinPixel);
        var pixel = place.Width / PixelCanvas.Width;
        if (Below > 0)
        {
            place.Y = Math.Min(0, place.Y + (Below * pixel));
        }

        if (Zoom == 1 && Turning == 0)
        {
            return place;
        }

        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX * UiPrefs.Current.Scale;
        var middle = ((RenderSize.Height / 2) - place.Y) / pixel; // the row in the middle does not move when it comes closer
        pixel = Math.Round(pixel * scale * Math.Max(1, Zoom)) / scale;
        double w = PixelCanvas.Width * pixel, h = PixelCanvas.Height * pixel, spare = (w - RenderSize.Width) / 2;
        var turn = Turning > 0 && UiPrefs.Current.Animate ? Math.Sin(Now * Turning * 1.5) * spare * 0.8 : 0;
        var top = Math.Clamp((RenderSize.Height / 2) - (middle * pixel), RenderSize.Height - h, 0);
        return new Rect(Math.Round((turn - spare) * scale) / scale, Math.Round(top * scale) / scale, w, h);
    }

    /// <summary>
    /// Where the picture goes to fill a space: whole screen pixels for each art pixel, centred, and held by the bottom
    /// (<paramref name="anchor"/> 1) or somewhere in between when it is taller than the space.
    /// </summary>
    internal static Rect Place(Visual visual, Size space, double anchor, int minPixel = 1)
    {
        var scale = VisualTreeHelper.GetDpi(visual).DpiScaleX * UiPrefs.Current.Scale;
        var pixel = Math.Max(minPixel, Math.Max(Math.Ceiling(space.Width * scale / PixelCanvas.Width), Math.Ceiling((space.Height * scale / PixelCanvas.Height) - Short))) / scale;
        double w = PixelCanvas.Width * pixel, h = PixelCanvas.Height * pixel;
        return new Rect(Math.Round((space.Width - w) / 2 * scale) / scale, Math.Round((space.Height - h) * anchor * scale) / scale, w, h);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        var size = RenderSize;
        if (size.Width < 1 || size.Height < 1)
        {
            return;
        }

        var place = Place();
        if (place.Top > 0)
        {
            drawingContext.DrawImage(_bitmap, new Rect(place.Left, 0, place.Width, place.Height)); // a hair short of the top (Short): the sky goes on
        }

        drawingContext.DrawImage(_bitmap, place);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);
}
