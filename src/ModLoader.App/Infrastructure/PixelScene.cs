using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// A place of the campaigns, alive: the top of every page but Inicio. The pictures are layers of
/// Assets/Pixel/escenas (made by scripts/arte/refugio.py), drawn from back to front, so what flies passes behind the
/// buildings. No characters nor infected (DU7).
/// </summary>
public sealed class PixelScene : PixelElement
{
    public static readonly DependencyProperty PlaceProperty = DependencyProperty.Register(nameof(Place), typeof(string), typeof(PixelScene),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private const int SceneWidth = 320, SceneTall = 44;

    /// <summary>Radius of the light of «linterna».</summary>
    private const int Beam = 17;

    private static readonly Brush Vapor = PixelArt.Paint("#E3B48F"), Rain = PixelArt.Paint("#516A7B"), Glow = PixelArt.Paint("#D9F27A"), GlowDim = PixelArt.Paint("#7D9A45"),
        SignOff = PixelArt.Paint("#4F3D1C"), Sight = PixelArt.Paint("#00E5FF"), Ink = PixelArt.Paint("#0B0E16");

    /// <summary>Where the targets of «mira» are (scripts/arte/refugio.py, BLANCOS).</summary>
    private static readonly int[] Targets = [150, 208, 272];

    /// <summary>Where each poster of «steam» starts (scripts/arte/refugio.py, CARTELES).</summary>
    private static readonly int[] Posters = [126, 162, 198, 234, 270];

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
        return Place.Length == 0 ? default : new Size(SceneWidth * pixel, SceneTall * pixel);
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
        var on = new Canvas(context, pixel);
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
            case "linterna-oscura": // The same, for the player's own flashlight (LightSweep)
                on.Picture("escenas/linterna");
                break;
            case "linterna": // The same tunnel without lights: a flashlight goes along the wall
                on.Picture("escenas/linterna");
                var (middle, height) = (196 + Wave(t, 34, 92), 26 + Wave(t, 13, 6));
                for (var row = -Beam; row <= Beam; row++)
                {
                    var half = (int)Math.Sqrt((Beam * Beam) - (row * row));
                    on.Piece("escenas/linterna-luz", middle - half, height + row, half * 2, 1);
                }

                break;
            case "mira": // The fence where they practise: the sight goes from one target to the next and shoots
                on.Picture("escenas/mira");
                var (round, moment) = (t / 44 % Targets.Length, t % 44);
                var going = Math.Min(moment, 16) / 16.0;
                var aim = (int)Math.Round(Targets[round] + ((Targets[(round + 1) % Targets.Length] - Targets[round]) * going * going * (3 - (2 * going))));
                var (high, open) = (17 + (moment < 16 ? Wave(moment, 16, 2) : 0), moment is >= 26 and < 30 ? 4 : 2);
                foreach (var (x, y, w, h) in new[] { (aim - open - 5, high, 5, 1), (aim + open + 1, high, 5, 1), (aim, high - open - 5, 1, 5), (aim, high + open + 1, 1, 5) })
                {
                    on.Box(x - 1, y - 1, w + 2, h + 2, Ink);
                    on.Box(x, y, w, h, Sight);
                }

                on.Box(aim, high, 1, 1, Sight);
                break;
            case "steam": // The posters of a cinema: one is lit and then the next
                on.Picture("escenas/steam");
                var poster = Posters[t / 26 % Posters.Length];
                on.Piece("escenas/steam-luz", poster - 2, 2, 26, 34);
                foreach (var (x, y, w, h) in new[] { (poster - 3, 1, 28, 1), (poster - 3, 36, 28, 1), (poster - 3, 1, 1, 36), (poster + 24, 1, 1, 36) })
                {
                    on.Box(x, y, w, h, Sight);
                }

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

        context.DrawImage(VeilOf((TryFindResource("Surface") as SolidColorBrush)?.Color ?? Colors.Black), new Rect(0, 0, SceneWidth * pixel, SceneTall * pixel));
    }

    private static readonly Dictionary<Color, BitmapSource> Veils = [];

    /// <summary>What joins the scene to its panel, in the colour of that panel.</summary>
    private static BitmapSource VeilOf(Color panel)
    {
        if (Veils.TryGetValue(panel, out var known))
        {
            return known;
        }

        var art = new FormatConvertedBitmap(PixelArt.Load("escenas/velo", 1)[0], PixelFormats.Bgra32, null, 0);
        var stride = art.PixelWidth * 4;
        var pixels = new byte[stride * art.PixelHeight];
        art.CopyPixels(pixels, stride, 0);
        for (var i = 0; i < pixels.Length; i += 4)
        {
            (pixels[i], pixels[i + 1], pixels[i + 2]) = (panel.B, panel.G, panel.R);
        }

        var veil = BitmapSource.Create(art.PixelWidth, art.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        veil.Freeze();
        return Veils[panel] = veil;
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
    private readonly struct Canvas(DrawingContext context, double pixel)
    {
        public void Picture(string name, int frames = 1, int frame = 0, int x = 0, int y = 0)
        {
            var art = PixelArt.Load(name, frames)[frame];
            context.DrawImage(art, new Rect(x * pixel, y * pixel, art.PixelWidth * pixel, art.PixelHeight * pixel));
        }

        /// <summary>Only that part of the picture, in its place.</summary>
        public void Piece(string name, int x, int y, int width, int height)
        {
            var area = new Rect(x * pixel, y * pixel, width * pixel, height * pixel);
            context.PushClip(new RectangleGeometry(area));
            Picture(name);
            context.Pop();
        }

        public void Box(int x, int y, int width, int height, Brush brush) =>
            context.DrawRectangle(brush, null, new Rect(x * pixel, y * pixel, width * pixel, height * pixel));
    }
}
