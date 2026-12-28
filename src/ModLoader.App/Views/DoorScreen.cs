using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ModLoader.App.Infrastructure;
using ModLoader.App.Infrastructure.Scenes;
using ModLoader.Services.Sounds;

namespace ModLoader.App.Views;

/// <summary>
/// The safe room (<see cref="SafeRoom"/>) that covers the window while EITOX reads the mods (DU10). When they are read the
/// lamp turns green, the red door swings with the real page behind it, and you walk in. A click or a key skips it. With
/// animations off the room is a still picture that simply is not there afterwards.
/// </summary>
public sealed class DoorScreen : FrameworkElement
{
    private const int FramesPerSecond = 24;

    /// <summary>The room is seen at least this long, or a fast start would be a flash.</summary>
    private const double AtLeast = 1.8;

    /// <summary>Seconds after the lamp turns green: the door starts, it is wide open, we start to walk and we are inside.</summary>
    private const double Swings = 0.45, Wide = 1.15, Walks = 0.95, Inside = 1.95;

    /// <summary>Where the walk goes: the middle of the gap that the open door leaves, in art pixels.</summary>
    private const double GapX = 249, GapY = 133;

    /// <summary>How much of what does not fit is cut above (the rest, below).</summary>
    private const double Anchor = 0.4;

    private static readonly Brush Night = PixelArt.Paint("#05070D");

    private readonly SafeRoom _room = new();
    private readonly PixelCanvas _canvas = new();
    private readonly WriteableBitmap _bitmap = new(PixelCanvas.Width, PixelCanvas.Height, 96, 96, PixelFormats.Pbgra32, null);
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromSeconds(1d / FramesPerSecond) };
    private readonly Stopwatch _time = new();
    private double? _greenAt, _frozen;
    private bool _ready, _open, _walking;

    public DoorScreen()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        ClipToBounds = true;
        _timer.Tick += (_, _) => Advance();
        Loaded += (_, _) => Start();
        Unloaded += (_, _) => _timer.Stop();
    }

    /// <summary>The lamp turns green: whatever is behind the door has a moment to get ready without being seen.</summary>
    public event EventHandler? Unlocked;

    /// <summary>The door starts to move: nothing should be written over it any more.</summary>
    public event EventHandler? Opening;

    /// <summary>The page can be seen: whoever shows this screen takes it away.</summary>
    public event EventHandler? Entered;

    /// <summary>The mods are read: the door may open (at once when it is not moving: animations off, the window minimized or the game open). With <paramref name="wait"/>, only when told.</summary>
    public void Open(bool wait = false)
    {
        _ready = true;
        if (wait)
        {
            _timer.Stop();
        }
        else if (!UiPrefs.Current.Animate || PixelClock.Paused)
        {
            Finish();
        }
        else
        {
            _timer.Start(); // the question about animations may have found it still
        }
    }

    /// <summary>One still picture, for the screenshot mode: <paramref name="seconds"/> after the green light; negative, closed.</summary>
    public void Freeze(double seconds)
    {
        _timer.Stop();
        _frozen = seconds;
        Load();
        Paint();
    }

    /// <summary>Straight inside, when the mods are already read. False while they are not.</summary>
    public bool Skip()
    {
        if (_ready)
        {
            Finish();
        }

        return _ready;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Skip();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (!_room.IsReady)
        {
            drawingContext.DrawRectangle(Night, null, new Rect(RenderSize));
        }
        else if (RenderSize is { Width: > 1, Height: > 1 } size)
        {
            drawingContext.DrawImage(_bitmap, SceneView.Place(this, size, Anchor));
        }
    }

    private void Start()
    {
        if (_frozen is not null)
        {
            return;
        }

        Load();
        _time.Start();
        Paint();
        if (UiPrefs.Current.Animate)
        {
            _timer.Start();
        }
    }

    private void Load()
    {
        if (!_room.IsReady)
        {
            _room.Load();
            InvalidateVisual();
        }
    }

    private void Advance()
    {
        var now = _time.Elapsed.TotalSeconds;
        if (_ready && _greenAt is null && now >= AtLeast)
        {
            _greenAt = now;
            Sfx.Play(UiSound.DoorUnlock);
            Unlocked?.Invoke(this, EventArgs.Empty);
        }

        var since = now - (_greenAt ?? now);
        if (since >= Swings && !_open)
        {
            _open = true;
            Sfx.Play(UiSound.Door);
            Opening?.Invoke(this, EventArgs.Empty);
        }

        if (since >= Walks && !_walking)
        {
            _walking = true;
            Walk();
        }

        if (since >= Inside)
        {
            Finish();
        }
        else
        {
            Paint();
        }
    }

    private void Paint()
    {
        var now = _frozen is null ? _time.Elapsed.TotalSeconds : 3;
        var since = _frozen ?? (_greenAt is { } at ? now - at : -1);
        var swing = Math.Clamp((since - Swings) / (Wide - Swings), 0, 1);
        var open = 1 - Math.Pow(1 - swing, 3);
        _room.Render(_canvas, now, unlocked: since >= 0, open, daylight: 1 - Math.Clamp((since - Swings - 0.1) / 0.75, 0, 1), MusicPlayer.Current.IsPlaying);
        if (_frozen is null && UiPrefs.Current.Animate && now < 0.75)
        {
            // Somebody turns the light on: dark, a try that fails, and there it is.
            _canvas.Flash(0x05070D, now < 0.18 ? 235 : now < 0.26 ? 90 : now < 0.4 ? 215 : (int)(200 * (0.75 - now) / 0.35));
        }

        _bitmap.WritePixels(new Int32Rect(0, 0, PixelCanvas.Width, PixelCanvas.Height), _canvas.Pixels, PixelCanvas.Width * 4, 0);
    }

    /// <summary>Towards the gap, by the screen's own rhythm: smoother than the pixels, which move like in old games.</summary>
    private void Walk()
    {
        var place = SceneView.Place(this, RenderSize, Anchor);
        var pixel = place.Width / PixelCanvas.Width;
        var closer = new ScaleTransform(1, 1, place.Left + (GapX * pixel), place.Top + (GapY * pixel));
        RenderTransform = closer;
        var time = TimeSpan.FromSeconds(Inside - Walks);
        var walk = new DoubleAnimation(1, 7.5, time) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
        closer.BeginAnimation(ScaleTransform.ScaleXProperty, walk);
        closer.BeginAnimation(ScaleTransform.ScaleYProperty, walk);
        BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, time * 0.4) { BeginTime = time * 0.6 });
    }

    private void Finish()
    {
        _timer.Stop();
        Entered?.Invoke(this, EventArgs.Empty);
    }
}
