using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// What is on the television of «Inicio»: the pictures of the menu of the game, one after another, with a moment of snow in
/// between. It goes over the sprite «objetos/tele», at the same size.
/// </summary>
public sealed class TvScreen : PixelElement
{
    public static readonly DependencyProperty ChannelsProperty = DependencyProperty.Register(nameof(Channels), typeof(IReadOnlyList<ImageSource>), typeof(TvScreen),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((TvScreen)d).UpdateClock()));

    /// <summary>Side of the sprite and its glass, in art pixels (scripts/arte/refugio.py, «tele»).</summary>
    private const int Side = 78, GlassX = 7, GlassY = 24, GlassWide = 64, GlassTall = 36;

    /// <summary>Twelfths of a second: how long each one stays, and the snow before the next.</summary>
    private const int Stay = 54, Snow = 4;

    private static readonly Brush Line = PixelArt.Paint("#2B000000"), Shine = PixelArt.Paint("#1EFFFFFF");
    private static readonly BitmapSource[] Noise = [.. Enumerable.Range(0, Snow).Select(MakeNoise)];

    private int _tick;

    public IReadOnlyList<ImageSource>? Channels
    {
        get => (IReadOnlyList<ImageSource>?)GetValue(ChannelsProperty);
        set => SetValue(ChannelsProperty, value);
    }

    protected override bool Moves => Channels is { Count: > 1 };

    protected override Size MeasureOverride(Size availableSize)
    {
        var side = Side * PixelArt.Snap(this, PixelArt.DefaultPixel);
        return new Size(side, side);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (Channels is not { Count: > 0 } channels)
        {
            return;
        }

        var pixel = PixelArt.Snap(this, PixelArt.DefaultPixel);
        Rect Art(double x, double y, double w, double h) => new((GlassX + x) * pixel, (GlassY + y) * pixel, w * pixel, h * pixel);
        var glass = new StreamGeometry();
        using (var g = glass.Open())
        {
            // The corners of the glass go in two steps.
            Point At(double x, double y) => new((GlassX + x) * pixel, (GlassY + y) * pixel);
            const int W = GlassWide, H = GlassTall;
            g.BeginFigure(At(2, 0), isFilled: true, isClosed: true);
            g.PolyLineTo([At(W - 2, 0), At(W - 2, 1), At(W - 1, 1), At(W - 1, 2), At(W, 2), At(W, H - 2), At(W - 1, H - 2), At(W - 1, H - 1), At(W - 2, H - 1), At(W - 2, H),
                At(2, H), At(2, H - 1), At(1, H - 1), At(1, H - 2), At(0, H - 2), At(0, 2), At(1, 2), At(1, 1), At(2, 1)], isStroked: false, isSmoothJoin: false);
        }

        glass.Freeze();
        drawingContext.PushClip(glass);
        var all = Art(0, 0, GlassWide, GlassTall);
        var (turn, moment) = (_tick / Stay, _tick % Stay);
        if (channels.Count > 1 && _tick >= Stay && moment < Snow)
        {
            drawingContext.DrawImage(Noise[moment], all);
        }
        else
        {
            var picture = channels[turn % channels.Count];
            var scale = Math.Max(all.Width / picture.Width, all.Height / picture.Height);
            var (w, h) = (picture.Width * scale, picture.Height * scale);
            drawingContext.DrawImage(picture, new Rect(all.X + ((all.Width - w) / 2), all.Y + ((all.Height - h) / 2), w, h));
        }

        for (var y = 0; y < GlassTall; y += 2)
        {
            drawingContext.DrawRectangle(Line, null, Art(0, y, GlassWide, 0.5));
        }

        for (var n = 0; n < 10; n++)
        {
            drawingContext.DrawRectangle(Shine, null, Art(4, 3 + n, 12 - n, 1));
        }

        drawingContext.Pop();
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == ChannelsProperty)
        {
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        }
    }

    protected override void Advance()
    {
        _tick++;
        if (_tick % Stay <= Snow)
        {
            InvalidateVisual();
        }
    }

    protected override void Still()
    {
        // The channel stays: only what moves stops.
        if (_tick % Stay < Snow && _tick >= Stay)
        {
            _tick += Snow;
            InvalidateVisual();
        }
    }

    private static BitmapSource MakeNoise(int seed)
    {
        uint state = (uint)(seed * 7919) + 1;
        byte[] tones = [0x1B, 0x5B, 0x94, 0xE9];
        var pixels = new byte[GlassWide * GlassTall];
        for (var i = 0; i < pixels.Length; i++)
        {
            state = (state * 1664525) + 1013904223;
            pixels[i] = tones[state >> 30];
        }

        var noise = BitmapSource.Create(GlassWide, GlassTall, 96, 96, PixelFormats.Gray8, null, pixels, GlassWide);
        noise.Freeze();
        return noise;
    }
}
