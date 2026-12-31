using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ModLoader.Sprays;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// The player's flashlight going along the top of its page, as in the game: it lights the wall of the tunnel behind
/// (<see cref="PixelScene"/>, «linterna-oscura») and is seen on it. Smooth, not at the pace of the pixels; still without animations.
/// </summary>
public sealed class LightSweep : FrameworkElement
{
    public static readonly DependencyProperty LightProperty = DependencyProperty.Register(nameof(Light), typeof(ImageSource), typeof(LightSweep),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((LightSweep)d).Update()));

    /// <summary>Seconds of going and coming back.</summary>
    private const double Round = 13;

    /// <summary>Where it stays without animations: over the wall.</summary>
    private const double Rest = Round * 0.36;

    /// <summary>Over the name of the page it goes down, so that it can be read; <see cref="TextEnd"/> is where that text ends, more or less.</summary>
    private const double Bright = 0.85, Dim = 0.45, TextEnd = 400;

    private readonly Stopwatch _clock = new();
    private bool _isRunning;

    public LightSweep()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        IsVisibleChanged += (_, _) => Update();
        Loaded += (_, _) =>
        {
            PixelClock.PausedChanged += Update;
            UiPrefs.Current.PropertyChanged += OnPrefs;
            Update();
        };
        Unloaded += (_, _) =>
        {
            PixelClock.PausedChanged -= Update;
            UiPrefs.Current.PropertyChanged -= OnPrefs;
            Update();
        };
    }

    /// <summary>Made by <see cref="From"/>; null shows nothing.</summary>
    public ImageSource? Light
    {
        get => (ImageSource?)GetValue(LightProperty);
        set => SetValue(LightProperty, value);
    }

    /// <summary>A light without its black: what does not light is not there.</summary>
    public static BitmapSource From(RgbaImage light)
    {
        ArgumentNullException.ThrowIfNull(light);
        var small = ImageOps.Fit(light, 256, 256, FitMode.Contain);
        var seen = new RgbaImage(small.Width, small.Height);
        for (var y = 0; y < small.Height; y++)
        {
            for (var x = 0; x < small.Width; x++)
            {
                var (r, g, b, _) = small.Get(x, y);
                var most = Math.Max(r, Math.Max(g, b));
                if (most > 0)
                {
                    seen.Set(x, y, (byte)(r * 255 / most), (byte)(g * 255 / most), (byte)(b * 255 / most), most);
                }
            }
        }

        var bitmap = WicImageLoader.ToBitmap(seen);
        if (bitmap.CanFreeze)
        {
            bitmap.Freeze();
        }

        return bitmap;
    }

    private void OnPrefs(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => Update();

    private void Update()
    {
        var run = IsLoaded && IsVisible && Light is not null && UiPrefs.Current.Animate && !PixelClock.Paused;
        if (run != _isRunning)
        {
            _isRunning = run;
            if (run)
            {
                _clock.Start();
                CompositionTarget.Rendering += OnFrame;
            }
            else
            {
                _clock.Stop();
                CompositionTarget.Rendering -= OnFrame;
            }
        }

        InvalidateVisual();
    }

    private void OnFrame(object? sender, EventArgs e) => InvalidateVisual();

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (Light is not { } light || ActualWidth < 1 || ActualHeight < 1)
        {
            return;
        }

        var t = UiPrefs.Current.Animate ? _clock.Elapsed.TotalSeconds : Rest;
        var side = ActualHeight * 1.3; // the light of a picture ends before its edges
        var half = side * 0.42;
        // The hand is never quite still: two slow waves that do not match.
        var along = 0.5 - (0.5 * Math.Cos(2 * Math.PI * t / Round));
        var x = half + (along * (ActualWidth - (2 * half))) + (Math.Sin(t * 1.7) * 6);
        var y = (ActualHeight / 2) + (Math.Sin(t * 1.15) * ActualHeight * 0.1);
        var place = new Rect(x - (side / 2), y - (side / 2), side, side);

        drawingContext.PushTransform(new RotateTransform(Math.Sin(t * 0.8) * 4, x, y));
        drawingContext.PushOpacityMask(new ImageBrush(light) { ViewportUnits = BrushMappingMode.Absolute, Viewport = place, Stretch = Stretch.Fill });
        drawingContext.PushTransform(new RotateTransform(-Math.Sin(t * 0.8) * 4, x, y));
        var wall = PixelArt.Load("escenas/linterna-luz")[0];
        var pixel = PixelArt.Snap(this, PixelArt.DefaultPixel);
        var (wide, tall) = (wall.PixelWidth * pixel, wall.PixelHeight * pixel);
        drawingContext.DrawImage(wall, new Rect(ActualWidth - wide, ActualHeight - tall, wide, tall));
        drawingContext.Pop();
        drawingContext.Pop();
        drawingContext.PushOpacity(Dim + ((Bright - Dim) * Math.Clamp((x - TextEnd) / 160, 0, 1)));
        drawingContext.DrawImage(light, place);
        drawingContext.Pop();
        drawingContext.Pop();
    }
}
