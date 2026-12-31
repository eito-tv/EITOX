using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ModLoader.App.Infrastructure;

public enum EdgeColors
{
    Rainbow,

    /// <summary>«Volver al juego original»: the lights of an ambulance.</summary>
    Alarm,

    /// <summary>«Revisar y arreglar»: the green of the health bar.</summary>
    Care,
}

/// <summary>The edge of «Jugar»: a rainbow in blocks that never stops going round, and hurries while <see cref="Running"/>.</summary>
public sealed class RainbowEdge : PixelElement
{
    public static readonly DependencyProperty RunningProperty = DependencyProperty.Register(nameof(Running), typeof(bool), typeof(RainbowEdge),
        new PropertyMetadata(false));

    /// <summary>Times the rainbow goes round the button, so the top and the bottom look the same.</summary>
    private const int Turns = 2;

    /// <summary>Seconds for a whole turn: at rest, and with the pointer on it.</summary>
    private const double Calm = 4, Hurried = 1.4;

    private static readonly Brush[] Colors =
        [PixelArt.Paint("#FF4D5E"), PixelArt.Paint("#FF8A3D"), PixelArt.Paint("#FFC93D"), PixelArt.Paint("#3DDC84"), PixelArt.Paint("#00E5FF"), PixelArt.Paint("#4D9DFF"), PixelArt.Paint("#8B7BFF"), PixelArt.Paint("#FF5CC8")];

    private static readonly Brush[] Alarm = [PixelArt.Paint("#FF4D5E"), PixelArt.Paint("#FF4D5E"), PixelArt.Paint("#FFFFFF"), PixelArt.Paint("#A32633")];
    private static readonly Brush[] Care = [PixelArt.Paint("#3DDC84"), PixelArt.Paint("#3DDC84"), PixelArt.Paint("#D8FFE6"), PixelArt.Paint("#1D8A50")];

    /// <summary>Which colours go round.</summary>
    public EdgeColors Palette { get; set; }

    /// <summary>How far round it is (0-1).</summary>
    private double _turn;

    /// <summary>The pointer or the keyboard is on the button.</summary>
    public bool Running
    {
        get => (bool)GetValue(RunningProperty);
        set => SetValue(RunningProperty, value);
    }

    protected override bool Moves => true;

    protected override void Advance()
    {
        _turn = (_turn + (1 / ((Running ? Hurried : Calm) * PixelClock.FramesPerSecond))) % 1;
        InvalidateVisual();
    }

    /// <summary>It stays where it stopped: jumping back to the first picture would be one more movement.</summary>
    protected override void Still()
    {
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        var block = PixelArt.Snap(this, PixelArt.DefaultPixel) * 2;
        var (columns, rows) = ((int)(ActualWidth / block), (int)(ActualHeight / block));
        var total = 2 * (columns + rows);
        if (columns < 2 || rows < 2)
        {
            return;
        }

        // The last column and row reach the edge even when the button is not a whole number of blocks.
        var (right, bottom) = (ActualWidth - block, ActualHeight - block);
        var start = (int)(_turn * total);
        var colors = Palette switch { EdgeColors.Alarm => Alarm, EdgeColors.Care => Care, _ => Colors };
        for (var n = 0; n < total; n++)
        {
            var color = colors[PixelArt.Wrap(n - start, total) * colors.Length * Turns / total % colors.Length];
            var corner = n < columns ? new Point(n * block, 0)
                : n < columns + rows ? new Point(right, (n - columns) * block)
                : n < (2 * columns) + rows ? new Point(right - ((n - columns - rows) * block), bottom)
                : new Point(0, bottom - ((n - (2 * columns) - rows) * block));
            // Half a block longer covers the gap that a fraction of a block would leave.
            var along = n < columns || (n >= columns + rows && n < (2 * columns) + rows);
            drawingContext.DrawRectangle(color, null, new Rect(corner, new Size(along ? block * 1.5 : block, along ? block : block * 1.5)));
        }
    }
}

/// <summary>Shell casings that jump out of the notice when a package gets into the game: it is loaded.</summary>
public sealed class CasingBurst : PixelElement
{
    private const int Casings = 20, Life = 40;
    private const double Gravity = 1.3;

    /// <summary>Art pixels from the bottom right corner to the middle of the notice, and from the floor to its top.</summary>
    private const int NoticeMiddle = 110, NoticeTop = 34;

    private int _age = Life;

    protected override bool Moves => _age < Life;

    /// <summary>One burst. With fewer animations, nothing.</summary>
    public void Fire()
    {
        if (UiPrefs.Current.Animate)
        {
            _age = 0;
            UpdateClock();
        }
    }

    protected override void Advance()
    {
        _age++;
        InvalidateVisual();
        UpdateClock();
    }

    protected override void Still()
    {
        _age = Life;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (_age >= Life)
        {
            return;
        }

        var pixel = PixelArt.Snap(this, PixelArt.DefaultPixel);
        for (var n = 0; n < Casings; n++)
        {
            // Two per frame, like a burst of fire; each one with its own strength and side.
            var age = _age - (n / 2);
            var (up, side) = (9 + (n * 7 % 6), (n * 5 % 11) - 6);
            if (age < 0 || Above(age, up) is not { } height)
            {
                continue;
            }

            var frames = PixelArt.Load("vida/casquillo");
            var x = ActualWidth - ((NoticeMiddle - (n * 13 % 60) + 30 - (side * age * 0.7)) * pixel);
            var y = ActualHeight - ((height + frames[0].PixelHeight) * pixel);
            drawingContext.DrawImage(frames[(age + n) % frames.Count], new Rect(Math.Round(x / pixel) * pixel, Math.Round(y / pixel) * pixel, frames[0].PixelWidth * pixel, frames[0].PixelHeight * pixel));
        }
    }

    /// <summary>Art pixels over the floor after <paramref name="age"/> frames, with one small bounce. Null when it is gone.</summary>
    private static double? Above(int age, double up)
    {
        var lands = (up + Math.Sqrt((up * up) + (2 * Gravity * NoticeTop))) / Gravity;
        if (age < lands)
        {
            return NoticeTop + (up * age) - (Gravity * age * age / 2);
        }

        var (after, bounce) = (age - lands, up * 0.45);
        var height = (bounce * after) - (Gravity * after * after / 2);
        return height >= 0 ? height : null;
    }
}
