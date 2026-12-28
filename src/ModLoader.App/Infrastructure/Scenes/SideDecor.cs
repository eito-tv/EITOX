using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModLoader.App.Infrastructure.Scenes;

/// <summary>
/// The side menu dressed as a place: its wall, the light at the top and what hangs between the menu and the game. The
/// pictures come from scripts/arte/paredes.py; here is what moves, and it depends only on the time, like the scenes.
/// </summary>
public abstract class SideDecor(string id)
{
    /// <summary>Size of the picture that hangs. With the menu folded only its middle is seen.</summary>
    internal const int ThingWidth = 96, ThingHeight = 72;

    private SideArt? _art;

    internal SideArt Art => _art ??= SideArt.Read(id);

    /// <summary>How strong the light at the top is (0-1).</summary>
    internal virtual double Light(double t) => 1;

    /// <summary>Which picture of what hangs.</summary>
    internal virtual int Frame(double t) => 0;

    /// <summary>What happens on the wall, behind the menu.</summary>
    internal virtual void Wall(SideCanvas on, double t)
    {
    }

    /// <summary>What happens on what hangs, in the pixels of its picture.</summary>
    internal virtual void Thing(SideCanvas on, double t)
    {
    }

    /// <summary>Small things going down slowly (up, with a negative speed): straw, ash, confetti.</summary>
    private protected static void Drift(SideCanvas on, double t, int count, double speed, double sway, IReadOnlyList<Brush> brushes, int seed)
    {
        for (var k = 0; k < count; k++)
        {
            var y = Life.Loop((Life.Chance(seed + k) * 900) + (t * speed * (0.6 + (Life.Chance(seed + k + 30) * 0.8))), on.Height + 20) - 10;
            var x = (Life.Chance(seed + k + 60) * on.Width) + (Math.Sin((t * 0.8) + k) * sway);
            var turned = Math.Sin((t * 3) + k) > 0;
            on.Box(x, y, turned ? 2 : 1, turned ? 1 : 2, brushes[k % brushes.Count]);
        }
    }

    /// <summary>The same colour from faint to full.</summary>
    private protected static Brush[] Shades(string color, int steps, double strongest = 1)
    {
        var full = ((SolidColorBrush)PixelArt.Paint(color)).Color;
        return [.. Enumerable.Range(1, steps).Select(n =>
        {
            var brush = new SolidColorBrush(Color.FromArgb((byte)(255 * strongest * n / steps), full.R, full.G, full.B));
            brush.Freeze();
            return brush;
        })];
    }
}

/// <summary>The pictures of a wall, cut in their parts.</summary>
internal sealed class SideArt
{
    public const int Wide = 160, Edge = 4, TopRows = 40, TileRows = 128, FootRows = 40;

    private SideArt(BitmapSource wall, BitmapSource light, BitmapSource things)
    {
        Top = Cut(wall, 0, 0, Wide, TopRows);
        Tile = Cut(wall, 0, TopRows, Wide, TileRows);
        Foot = Cut(wall, 0, TopRows + TileRows, Wide, FootRows);
        Post = Cut(wall, Wide, TopRows, Edge, TileRows);
        Light = light;
        Things = [.. Enumerable.Range(0, things.PixelWidth / SideDecor.ThingWidth).Select(n => Cut(things, n * SideDecor.ThingWidth, 0, SideDecor.ThingWidth, SideDecor.ThingHeight))];
    }

    public BitmapSource Top { get; }

    /// <summary>Repeats down as far as the window goes.</summary>
    public BitmapSource Tile { get; }

    public BitmapSource Foot { get; }

    /// <summary>The right edge; it also repeats.</summary>
    public BitmapSource Post { get; }

    public BitmapSource Light { get; }

    public IReadOnlyList<BitmapSource> Things { get; }

    public static SideArt Read(string id) => new(Open(id, "pared"), Open(id, "pared-luz"), Open(id, "colgado"));

    private static BitmapImage Open(string id, string name)
    {
        var picture = new BitmapImage(new Uri($"pack://application:,,,/EITOX;component/Assets/Escenas/{id}/{name}.png"));
        picture.Freeze();
        return picture;
    }

    private static CroppedBitmap Cut(BitmapSource picture, int x, int y, int width, int height)
    {
        var part = new CroppedBitmap(picture, new Int32Rect(x, y, width, height));
        part.Freeze();
        return part;
    }
}

/// <summary>Draws in art pixels from a corner of the side menu.</summary>
internal readonly struct SideCanvas(DrawingContext context, double pixel, double left, double top, int width, int height)
{
    public int Width => width;
    public int Height => height;

    public void Picture(BitmapSource art, int x, int y, double opacity = 1)
    {
        if (opacity <= 0)
        {
            return;
        }

        var place = new Rect(left + (x * pixel), top + (y * pixel), art.PixelWidth * pixel, art.PixelHeight * pixel);
        if (opacity >= 1)
        {
            context.DrawImage(art, place);
            return;
        }

        context.PushOpacity(opacity);
        context.DrawImage(art, place);
        context.Pop();
    }

    public void Box(double x, double y, int w, int h, Brush brush) =>
        context.DrawRectangle(brush, null, new Rect(left + (Math.Floor(x) * pixel), top + (Math.Floor(y) * pixel), w * pixel, h * pixel));

    /// <summary>A line of single pixels, like the hand of a clock.</summary>
    public void Ray(double x, double y, double angle, int from, int to, Brush brush)
    {
        for (var r = from; r <= to; r++)
        {
            Box(x + (Math.Cos(angle) * r) + 0.5, y + (Math.Sin(angle) * r) + 0.5, 1, 1, brush);
        }
    }
}

/// <summary>A part of the side menu that shows the <see cref="SideDecor"/> of the scene; another one breaks in by blocks.</summary>
public abstract class SideElement : PixelElement
{
    public static readonly DependencyProperty DecorProperty = DependencyProperty.Register(nameof(Decor), typeof(SideDecor), typeof(SideElement),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((SideElement)d).Change(e.OldValue as SideDecor)));

    private SideDecor? _leaving;
    private double _changedAt;

    protected SideElement() => ClipToBounds = true;

    /// <summary>Null: a scene without a wall of its own; the menu keeps its plain colour.</summary>
    public SideDecor? Decor
    {
        get => (SideDecor?)GetValue(DecorProperty);
        set => SetValue(DecorProperty, value);
    }

    protected override bool Moves => Decor is not null;

    private protected abstract void Paint(SideDecor decor, DrawingContext context, double t);

    protected override void Advance() => InvalidateVisual();

    protected override void Still() => InvalidateVisual();

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        var t = SceneView.Now;
        if (Decor is { } decor)
        {
            Paint(decor, drawingContext, t);
        }

        if (_leaving is null)
        {
            return;
        }

        var gone = (t - _changedAt) / SceneView.Melt;
        if (gone >= 1 || !UiPrefs.Current.Animate)
        {
            _leaving = null;
            return;
        }

        drawingContext.PushClip(Remains(RenderSize, gone));
        Paint(_leaving, drawingContext, t);
        drawingContext.Pop();
    }

    private void Change(SideDecor? before)
    {
        _leaving = UiPrefs.Current.Animate && double.IsNaN(SceneView.FrozenAt) ? before : null;
        _changedAt = SceneView.Now;
        UpdateClock();
    }

    /// <summary>The blocks that still show the previous wall.</summary>
    private static StreamGeometry Remains(Size size, double gone)
    {
        const double Block = 20;
        var blocks = new StreamGeometry();
        using (var draw = blocks.Open())
        {
            for (double y = 0, n = 0; y < size.Height; y += Block)
            {
                for (double x = 0; x < size.Width; x += Block, n++)
                {
                    if ((y / size.Height * 0.6) + (Life.Chance((int)n) * 0.4) > gone)
                    {
                        draw.BeginFigure(new Point(x, y), true, true);
                        draw.PolyLineTo([new(x + Block, y), new(x + Block, y + Block), new(x, y + Block)], false, false);
                    }
                }
            }
        }

        blocks.Freeze();
        return blocks;
    }
}

/// <summary>The wall of the side menu, behind everything in it.</summary>
public sealed class SideWall : SideElement
{
    /// <summary>Art pixels at the top that keep their colour, under the logo.</summary>
    private const int Clear = 36;

    /// <summary>The wall is in the shade, so what stands out is the menu (Eito, 28 Dec 2026).</summary>
    private static readonly Brush Shade = PixelArt.Paint("#7605070D");

    /// <summary>From the colour of the top to the shade.</summary>
    private static readonly Brush IntoShade = Fade();

    private protected override void Paint(SideDecor decor, DrawingContext context, double t)
    {
        ArgumentNullException.ThrowIfNull(decor);
        var pixel = PixelArt.Snap(this, PixelArt.DefaultPixel);
        int width = (int)Math.Ceiling(ActualWidth / pixel), height = (int)Math.Ceiling(ActualHeight / pixel);
        var on = new SideCanvas(context, pixel, 0, 0, width, height);
        var art = decor.Art;
        for (var y = SideArt.TopRows; y < height - SideArt.FootRows; y += SideArt.TileRows)
        {
            on.Picture(art.Tile, 0, y);
        }

        on.Picture(art.Top, 0, 0);
        on.Picture(art.Foot, 0, height - SideArt.FootRows);
        on.Picture(art.Light, 0, 0, decor.Light(t));
        decor.Wall(on, t);
        on.Box(0, 0, width, Clear, IntoShade);
        on.Box(0, Clear, width, height - Clear, Shade);
        for (var y = 0; y < height; y += SideArt.TileRows)
        {
            on.Picture(art.Post, width - SideArt.Edge, y);
        }
    }

    private static LinearGradientBrush Fade()
    {
        var brush = new LinearGradientBrush(Color.FromArgb(0x18, 0x05, 0x07, 0x0D), ((SolidColorBrush)Shade).Color, 90);
        brush.Freeze();
        return brush;
    }
}

/// <summary>What hangs from the wall, in the middle of the gap the menu leaves. When it does not fit whole, nothing hangs.</summary>
public sealed class SideThing : SideElement
{
    private protected override void Paint(SideDecor decor, DrawingContext context, double t)
    {
        ArgumentNullException.ThrowIfNull(decor);
        var pixel = PixelArt.Snap(this, PixelArt.DefaultPixel);
        int width = (int)(ActualWidth / pixel), height = (int)(ActualHeight / pixel);
        if (height < SideDecor.ThingHeight)
        {
            return;
        }

        var on = new SideCanvas(context, pixel, (width - SideDecor.ThingWidth) / 2 * pixel, (height - SideDecor.ThingHeight) / 2 * pixel, SideDecor.ThingWidth, SideDecor.ThingHeight);
        on.Picture(decor.Art.Things[decor.Frame(t)], 0, 0);
        decor.Thing(on, t);
    }
}
