using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ModLoader.App.Infrastructure;
using ModLoader.Services.Sounds;

namespace ModLoader.App.Views;

/// <summary>
/// The safe room door that covers the window while EITOX reads the mods (DU10): the red light flickers, then it turns green,
/// the door opens and you walk in. A click or a key skips it. With animations off the door simply is not there afterwards.
/// </summary>
public sealed class DoorScreen : FrameworkElement
{
    // Assets/Pixel/puerta.png: 8 frames of 272×116 with the door in the middle.
    private const int Cells = 8, CellWidth = 272, CellHeight = 116, GreenFrame = 2;
    private const double DoorCenterY = 54;

    /// <summary>The closed door is seen at least this long, or a fast start would be a flash.</summary>
    private const int ClosedTicks = 7;

    /// <summary>What each tick shows once the door may open: frame, how much closer the camera is, and how much is left of the scene.</summary>
    private static readonly (int Frame, double Zoom, double Opacity)[] Entering =
    [
        (GreenFrame, 1, 1), (GreenFrame, 1, 1), (GreenFrame, 1, 1), (GreenFrame, 1, 1), (3, 1, 1), (4, 1, 1), (5, 1, 1), (6, 1, 1), (7, 1, 1), (7, 1.25, 1),
        (7, 1.75, 1), (7, 2.75, 1), (7, 4.5, 0.75), (7, 7, 0.4),
    ];

    private static readonly Brush Night = PixelArt.Paint("#05070D");
    private static readonly Brush Light = PixelArt.Paint("#FFE3A0");

    private int _tick;
    private int _entering = -1;
    private bool _ready;
    private bool _running;

    public DoorScreen()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        ClipToBounds = true;
        Loaded += (_, _) => Run(true);
        Unloaded += (_, _) => Run(false);
    }

    /// <summary>The page can be seen: whoever shows this screen takes it away.</summary>
    public event EventHandler? Entered;

    /// <summary>The door starts to move: nothing should be written over it any more.</summary>
    public event EventHandler? Opening;

    /// <summary>The mods are read: the door may open (at once when it is not moving: animations off, the window minimized or the game open). With <paramref name="wait"/>, only when told.</summary>
    public void Open(bool wait = false)
    {
        _ready = true;
        if (wait)
        {
            Run(false);
        }
        else if (!UiPrefs.Current.Animate || !_running || PixelClock.Paused)
        {
            Finish();
        }
    }

    /// <summary>One still picture, for the screenshot mode: 0 closed, then each step of <see cref="Entering"/>.</summary>
    public void Freeze(int step)
    {
        Run(false);
        _entering = step - 1;
        InvalidateVisual();
    }

    public static int Steps => Entering.Length;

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
        var (frame, zoom, opacity) = _entering >= 0 ? Entering[_entering] : (Flicker(_tick) ? 1 : 0, 1, 1);
        var strip = PixelArt.Load("puerta", Cells);
        var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var pixel = Math.Ceiling(Math.Max(ActualWidth * dpi / CellWidth, ActualHeight * dpi / CellHeight)) / dpi;
        var top = (ActualHeight - (CellHeight * pixel)) * 0.35;
        var close = pixel * zoom;
        // The camera walks towards the middle of the door.
        var scene = new Rect((ActualWidth / 2) - (CellWidth / 2d * close), top + (DoorCenterY * pixel) - (DoorCenterY * close), CellWidth * close, CellHeight * close);
        drawingContext.PushOpacity(opacity);
        drawingContext.DrawRectangle(Night, null, new Rect(RenderSize));
        drawingContext.DrawImage(strip[frame], scene);
        if (opacity < 1)
        {
            drawingContext.DrawRectangle(Light, null, new Rect(RenderSize));
        }

        drawingContext.Pop();
    }

    /// <summary>A tired lamp: two short failures every couple of seconds.</summary>
    private static bool Flicker(int tick) => (tick % 26) is 9 or 11 or 12;

    private void Run(bool run)
    {
        if (run == _running)
        {
            return;
        }

        _running = run;
        if (run)
        {
            PixelClock.Add(Advance);
        }
        else
        {
            PixelClock.Remove(Advance);
        }
    }

    private void Advance()
    {
        if (!UiPrefs.Current.Animate)
        {
            return;
        }

        _tick++;
        if (_entering >= 0 || (_ready && _tick >= ClosedTicks))
        {
            _entering++;
            switch (_entering)
            {
                case 0:
                    Sfx.Play(UiSound.DoorUnlock);
                    break;
                case 4:
                    Sfx.Play(UiSound.Door);
                    Opening?.Invoke(this, EventArgs.Empty);
                    break;
                case var step when step >= Entering.Length:
                    _entering = Entering.Length - 1;
                    Finish();
                    return;
            }
        }

        InvalidateVisual();
    }

    private void Finish()
    {
        Run(false);
        Entered?.Invoke(this, EventArgs.Empty);
    }
}
