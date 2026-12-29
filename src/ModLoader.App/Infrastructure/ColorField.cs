using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// Any colour, in blocks: the tones side by side (the last column is grey), soft above and dark below. The pointer picks the
/// one under it, also while it moves pressed, and the arrows go from one to the next.
/// </summary>
public sealed class ColorField : FrameworkElement
{
    private const int Tones = 24, Columns = Tones + 1, Rows = 8;

    public static readonly DependencyProperty RgbProperty = DependencyProperty.Register(nameof(Rgb), typeof(int), typeof(ColorField),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault | FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly int[] Blocks = [.. Enumerable.Range(0, Columns * Rows).Select(i => ColorAt(i % Columns, i / Columns))];
    private static readonly BitmapSource Picture = Draw();

    public ColorField()
    {
        Focusable = true;
        Cursor = Cursors.Cross;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        SetResourceReference(FocusVisualStyleProperty, "FocusRing");
    }

    /// <summary>0xRRGGBB.</summary>
    public int Rgb
    {
        get => (int)GetValue(RgbProperty);
        set => SetValue(RgbProperty, value);
    }

    private static int ColorAt(int column, int row)
    {
        if (column == Tones)
        {
            return 0x010101 * (255 - (row * 255 / (Rows - 1)));
        }

        // Pure in the middle, with more white above and more black below.
        double full = Math.Min(1, (row + 1) / 4.0), light = Math.Min(1, 1 - ((row - 3) * 0.19)), hue = column * 6.0 / Tones;
        return (Channel(5) << 16) | (Channel(3) << 8) | Channel(1);

        int Channel(int n)
        {
            var k = (n + hue) % 6;
            return (int)Math.Round(255 * light * (1 - (full * Math.Clamp(Math.Min(k, 4 - k), 0, 1))));
        }
    }

    private static BitmapSource Draw()
    {
        var picture = BitmapSource.Create(Columns, Rows, 96, 96, PixelFormats.Bgr32, null, Blocks, Columns * 4);
        picture.Freeze();
        return picture;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? Columns * 14 : availableSize.Width;
        return new Size(width, double.IsInfinity(availableSize.Height) ? Rows * 18 : availableSize.Height);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        drawingContext.DrawImage(Picture, new Rect(RenderSize));
        if (Array.IndexOf(Blocks, Rgb) is var at and >= 0)
        {
            double w = RenderSize.Width / Columns, h = RenderSize.Height / Rows;
            var block = new Rect(at % Columns * w, at / Columns * h, w, h);
            drawingContext.DrawRectangle(null, new Pen(Brushes.Black, 4), block);
            drawingContext.DrawRectangle(null, new Pen(Brushes.White, 2), block);
        }
    }

    private void Pick(Point at) => Take((int)(at.X / RenderSize.Width * Columns), (int)(at.Y / RenderSize.Height * Rows));

    private void Take(int column, int row) => SetCurrentValue(RgbProperty, Blocks[(Math.Clamp(row, 0, Rows - 1) * Columns) + Math.Clamp(column, 0, Columns - 1)]);

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        Focus();
        CaptureMouse();
        Pick(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (IsMouseCaptured)
        {
            Pick(e.GetPosition(this));
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        ReleaseMouseCapture();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        (int X, int Y)? step = e.Key switch { Key.Left => (-1, 0), Key.Right => (1, 0), Key.Up => (0, -1), Key.Down => (0, 1), _ => null };
        if (step is { } to)
        {
            // From a colour that is none of the blocks, it starts at the pure red.
            var at = Array.IndexOf(Blocks, Rgb) is var now and >= 0 ? now : 3 * Columns;
            Take((at % Columns) + to.X, (at / Columns) + to.Y);
            e.Handled = true;
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);
}
