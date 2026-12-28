using System.Windows;
using System.Windows.Media;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// A place of the campaigns, alive: the top of every page and the wall of Inicio. The pictures are layers of
/// Assets/Pixel/escenas (made by scripts/arte/refugio.py), drawn from back to front, so what flies passes behind the
/// buildings. No characters nor infected (DU7): the most you will see is a pair of eyes in the dark.
/// </summary>
public sealed class PixelScene : PixelElement
{
    /// <summary>The wall of Inicio fills the width it is given, held by its right side (the door is there); the other places have their own size.</summary>
    public const string Wall = "inicio";

    public static readonly DependencyProperty PlaceProperty = DependencyProperty.Register(nameof(Place), typeof(string), typeof(PixelScene),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private const int SceneWidth = 320, SceneTall = 44, WallWidth = 928, WallTall = 116;

    private static readonly Brush Vapor = PixelArt.Paint("#E3B48F"), Rain = PixelArt.Paint("#516A7B"), Glow = PixelArt.Paint("#D9F27A"), GlowDim = PixelArt.Paint("#7D9A45"),
        SignOff = PixelArt.Paint("#4F3D1C"), WetPaint = PixelArt.Paint("#9EA3A8"), Dust = PixelArt.Paint("#8E6765"), Eyes = PixelArt.Paint("#FFD27A"), Dark = PixelArt.Paint("#05070D");

    /// <summary>Where each crow flies: behind the first one, and height.</summary>
    private static readonly (int Behind, int Y)[] Flock = [(0, 17), (10, 14), (13, 21), (24, 17), (31, 23), (44, 15)];

    private int _tick;

    public PixelScene() => ClipToBounds = true;

    /// <summary>«mods», «sprays»… the name of the layers.</summary>
    public string Place
    {
        get => (string)GetValue(PlaceProperty);
        set => SetValue(PlaceProperty, value);
    }

    protected override bool Moves => Place.Length > 0;

    protected override Size MeasureOverride(Size availableSize)
    {
        var pixel = PixelArt.Snap(this, PixelArt.DefaultPixel);
        return Place is "" or Wall ? default : new Size(SceneWidth * pixel, SceneTall * pixel);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (Place.Length > 0)
        {
            Draw(drawingContext, _tick);
        }
    }

    protected override void Advance()
    {
        _tick++;
        InvalidateVisual();
    }

    protected override void Still()
    {
        if (_tick != 0)
        {
            _tick = 0;
            InvalidateVisual();
        }
    }

    /// <summary>The place as it looks <paramref name="t"/> twelfths of a second after opening the page; 0 is the still picture.</summary>
    internal void Draw(DrawingContext context, int t)
    {
        var pixel = PixelArt.Snap(this, PixelArt.DefaultPixel);
        if (Place == Wall)
        {
            var device = VisualTreeHelper.GetDpi(this).DpiScaleX;
            var left = Math.Round((ActualWidth - (WallWidth * pixel)) * device) / device;
            // A little below the top: the red lamp has to be seen whole.
            var top = -Math.Clamp(WallTall - (int)(ActualHeight / pixel), 0, 4) * pixel;
            DrawWall(new Canvas(context, pixel, left, top), t);
            return;
        }

        var on = new Canvas(context, pixel, 0, 0);
        var lights = t / 6 % 4;
        switch (Place)
        {
            case "mods": // Blood Harvest: the crows go home
                on.Picture("escenas/mods");
                foreach (var (behind, y) in Flock)
                {
                    on.Picture("vida/cuervo", 4, ((t / 2) + behind) % 4, SceneWidth + 2 + behind - (t % 460), y);
                }

                on.Picture("escenas/mods-frente", 4, lights);
                break;
            case "paquetes": // The Parish: a plane over the bridge
                on.Picture("escenas/paquetes");
                var plane = 60 + (t % 420 * 2);
                for (var n = 0; t > 0 && n < 18; n++)
                {
                    on.Box(plane - 4 - (n * 5), 8, n < 7 ? 5 : n < 12 ? 3 : 1, 1, Vapor);
                }

                on.Picture("vida/avion", x: t > 0 ? plane : -20, y: 5);
                on.Picture("escenas/paquetes-frente", 4, lights);
                break;
            case "sprays": // The subway: this train leaves and another one stops in the same place
                for (var x = (Train(t) % 162) - 162; x < SceneWidth; x += 162)
                {
                    on.Picture("escenas/sprays", x: x);
                }

                on.Picture("escenas/sprays-frente");
                break;
            case "fondos": // Dark Carnival: the wheel turns and the lights run
                on.Picture("escenas/fondos");
                on.Picture("escenas/fondos-noria", 8, t / 5 % 8);
                on.Picture("escenas/fondos-frente", 3, t / 4 % 3);
                break;
            case "personalizar": // Dead Center: the escalator still works, and one sign fails
                on.Picture("escenas/personalizar");
                on.Picture("escenas/personalizar-frente", 4, t / 2 % 4);
                if (t % 110 is 40 or 41 or 44)
                {
                    on.Box(236, 13, 32, 3, SignOff);
                }

                break;
            case "reparar": // No Mercy: the helicopter comes to the roof of the hospital, waits and goes
                on.Picture("escenas/reparar");
                var trip = t % 400;
                var way = Math.Min(trip, 100) + Math.Max(0, trip - 170);
                on.Picture("vida/helicoptero", 4, t % 4, SceneWidth + 2 - (way * 13 / 10), 1 + Wave(t, 4, 1));
                on.Picture("escenas/reparar-frente", 4, lights);
                break;
            case "ajustes": // Hard Rain: it never stops, and now and then there is lightning
                on.Picture("escenas/ajustes", 2, t % 170 is 60 or 61 or 64 ? 1 : 0);
                on.Picture("escenas/ajustes-frente", 4, lights);
                for (var n = 0; n < 64; n++)
                {
                    var fall = (n * 29) + (t * 5);
                    var (x, y) = (PixelArt.Wrap((n * 53) - (fall * 2 / 5), SceneWidth + 10), (fall % 52) - 4);
                    on.Box(x + 1, y, 1, 2, Rain);
                    on.Box(x, y + 2, 1, 2, Rain);
                }

                break;
            case "opinar": // Swamp Fever: fireflies
                on.Picture("escenas/opinar");
                on.Picture("escenas/opinar-frente", 4, lights);
                for (var n = 0; n < 22; n++)
                {
                    var lit = (t + (n * 37)) % 64;
                    if (lit < 26)
                    {
                        var full = lit is > 4 and < 21;
                        on.Box((n * 71 % 300) + 10 + Wave(t + (n * 50), 17, 6), 8 + (n * 23 % 28) + Wave(t + (n * 31), 11, 3), full ? 2 : 1, full ? 2 : 1, full ? Glow : GlowDim);
                    }
                }

                break;
        }

        on.Picture("escenas/velo");
    }

    /// <summary>The safe room wall. Something knocks at the door and looks in, and someone lives in the bin.</summary>
    private static void DrawWall(Canvas on, int t)
    {
        on.Picture("escenas/inicio");
        if (t % 420 is 300 or 303 or (> 305 and < 380))
        {
            on.Picture("escenas/inicio-ventana");
        }

        // The paint of the X is still wet.
        var drip = t % 130;
        if (drip is > 24 and < 66)
        {
            on.Box(794, drip < 34 ? 55 : Math.Min(86, 55 + ((drip - 34) * (drip - 34) / 6)), 1, 2, WetPaint);
        }

        var scene = t % 380;
        var knock = scene is >= 60 and < 72 ? scene - 60 : scene is >= 92 and < 100 ? scene - 92 : -1;
        if (knock >= 0 && knock % 4 < 2)
        {
            on.Box(847, 20, 39, 68, Dark);
            on.Picture("escenas/inicio-puerta", x: knock % 4 == 0 ? 848 : 846, y: 20);
        }

        for (var n = 0; scene is >= 60 and < 118 && n < 12; n++)
        {
            // Dust from the frame of the door, a little with each knock.
            var age = scene - 60 - (n * 3);
            if (age is >= 0 and < 22)
            {
                on.Box(848 + (n * 17 % 36), 19 + (age * age / 6), 1, 1, Dust);
            }
        }

        var lid = scene is >= 236 and < 300 ? Math.Min(3, Math.Min(scene - 235, 300 - scene)) : 0;
        if (lid > 0)
        {
            on.Picture("escenas/inicio-tapa", 3, lid - 1, 580, 59);
        }

        // A tired lamp: two short failures every few seconds. What looks at you shines in the dark.
        if (t % 74 is 40 or 42 or 43)
        {
            on.Picture("escenas/inicio-sombra");
        }

        if (scene is >= 122 and < 190 and not (150 or 151 or 170))
        {
            var side = scene is >= 134 and < 146 ? -1 : 0;
            on.Box(862 + side, 31, 2, 2, Eyes);
            on.Box(867 + side, 31, 2, 2, Eyes);
        }

        if (lid == 3 && scene is not (262 or 263))
        {
            var side = scene < 250 ? 0 : scene < 276 ? 5 : -4;
            on.Box(594 + side, 64, 2, 2, Eyes);
            on.Box(600 + side, 64, 2, 2, Eyes);
        }
    }

    /// <summary>Art pixels the train has gone: 5 s stopped, it speeds up, runs, brakes, and four whole pictures later it stops.</summary>
    private static int Train(int t)
    {
        var s = t % 264;
        var (faster, steady, slower) = (Math.Clamp(s - 60, 0, 36), Math.Clamp(s - 96, 0, 72), Math.Clamp(s - 168, 0, 36));
        return (faster * faster / 12) + (steady * 6) + ((slower * 6) - (slower * slower / 12));
    }

    private static int Wave(int t, double slow, int size) => (int)Math.Round(size * Math.Sin(t / slow));

    /// <summary>Draws in art pixels.</summary>
    private readonly struct Canvas(DrawingContext context, double pixel, double left, double top)
    {
        public void Picture(string name, int frames = 1, int frame = 0, int x = 0, int y = 0)
        {
            var art = PixelArt.Load(name, frames)[frame];
            context.DrawImage(art, new Rect(left + (x * pixel), top + (y * pixel), art.PixelWidth * pixel, art.PixelHeight * pixel));
        }

        public void Box(int x, int y, int width, int height, Brush brush) =>
            context.DrawRectangle(brush, null, new Rect(left + (x * pixel), top + (y * pixel), width * pixel, height * pixel));
    }
}
