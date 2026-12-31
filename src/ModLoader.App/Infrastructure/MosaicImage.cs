using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// A picture that arrives like in an old game: a few big blocks that get smaller until it is sharp. <see cref="Covered"/>
/// takes it back to blocks and then hides it. With animations off it is simply there, or not. A <see cref="File"/> is read
/// aside, so a list with many of them opens at once and they come as they are ready.
/// </summary>
public sealed class MosaicImage : FrameworkElement
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(nameof(Source), typeof(ImageSource), typeof(MosaicImage),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((MosaicImage)d).Arrive(e.OldValue is null)));

    public static readonly DependencyProperty FileProperty = DependencyProperty.Register(nameof(File), typeof(string), typeof(MosaicImage),
        new PropertyMetadata(null, (d, _) => ((MosaicImage)d).Read()));

    public static readonly DependencyProperty CoveredProperty = DependencyProperty.Register(nameof(Covered), typeof(bool), typeof(MosaicImage),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((MosaicImage)d).Move((bool)e.NewValue ? 0 : 1)));

    /// <summary>It covers all its space, cut in the middle, instead of being seen whole.</summary>
    public static readonly DependencyProperty FillsProperty = DependencyProperty.Register(nameof(Fills), typeof(bool), typeof(MosaicImage),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>As wide as its place and as tall as its own shape asks for, up to its MaxHeight: seen whole.</summary>
    public static readonly DependencyProperty KeepsShapeProperty = DependencyProperty.Register(nameof(KeepsShape), typeof(bool), typeof(MosaicImage),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>0 hidden, 1 sharp; in between, the size of the blocks.</summary>
    private static readonly DependencyProperty DetailProperty = DependencyProperty.Register("Detail", typeof(double), typeof(MosaicImage),
        new PropertyMetadata(1d, (d, e) => ((MosaicImage)d).Step((double)e.NewValue)));

    /// <summary>Blocks across the picture in each step.</summary>
    private static readonly int[] Blocks = [4, 7, 12, 22, 40];

    private int _step = Blocks.Length;
    private double _wait;
    private double _shape = 9 / 16d;

    public MosaicImage() => RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);

    public ImageSource? Source
    {
        get => (ImageSource?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public bool Covered
    {
        get => (bool)GetValue(CoveredProperty);
        set => SetValue(CoveredProperty, value);
    }

    public bool Fills
    {
        get => (bool)GetValue(FillsProperty);
        set => SetValue(FillsProperty, value);
    }

    public bool KeepsShape
    {
        get => (bool)GetValue(KeepsShapeProperty);
        set => SetValue(KeepsShapeProperty, value);
    }

    /// <summary>A picture of the disk (the preview of a mod) instead of a <see cref="Source"/>.</summary>
    public string? File
    {
        get => (string?)GetValue(FileProperty);
        set => SetValue(FileProperty, value);
    }

    /// <summary>Screen pixels across a <see cref="File"/> is read at.</summary>
    public int ReadAt { get; set; } = 400;

    /// <summary>It arrives (again) after some seconds, so the ones of a list come one after another.</summary>
    public void Reveal(double wait)
    {
        _wait = wait;
        if (Source is not null)
        {
            Arrive(first: true);
        }
    }

    private async void Read()
    {
        var file = File;
        InvalidateMeasure();
        if (string.IsNullOrEmpty(file))
        {
            Source = null;
        }
        else if (Pictures.Cached(file, ReadAt) is { } ready)
        {
            Source = ready;
            Finish(1); // it was seen a moment ago: scrolling back shows it as it was
        }
        else
        {
            Source = null;
            var picture = await Task.Run(() => Pictures.Read(file, ReadAt));
            if (File == file)
            {
                Source = picture;
            }
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (!KeepsShape || string.IsNullOrEmpty(File) || !double.IsFinite(availableSize.Width))
        {
            return base.MeasureOverride(availableSize);
        }

        // While the next one is read, the place of the last one: what is under it does not jump up and down.
        _shape = Source is { Width: > 0, Height: > 0 } picture ? picture.Height / picture.Width : _shape;
        return new Size(availableSize.Width, Math.Min(availableSize.Width * _shape, availableSize.Height));
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (Source is not { Width: > 0, Height: > 0 } picture || _step < 0 || RenderSize is not { Width: > 0, Height: > 0 } size)
        {
            return;
        }

        var (byWidth, byHeight) = (size.Width / picture.Width, size.Height / picture.Height);
        var scale = Fills ? Math.Max(byWidth, byHeight) : Math.Min(byWidth, byHeight);
        var place = new Rect((size.Width - (picture.Width * scale)) / 2, (size.Height - (picture.Height * scale)) / 2, picture.Width * scale, picture.Height * scale);
        if (Fills)
        {
            drawingContext.PushClip(new RectangleGeometry(new Rect(size)));
        }

        drawingContext.DrawImage(_step < Blocks.Length && picture is BitmapSource bitmap ? InBlocks(bitmap, Blocks[_step]) : picture, place);
    }

    private static TransformedBitmap InBlocks(BitmapSource picture, int across)
    {
        var scale = Math.Min(1, (double)across / Math.Max(picture.PixelWidth, picture.PixelHeight));
        return new TransformedBitmap(picture, new ScaleTransform(scale, scale));
    }

    private void Arrive(bool first)
    {
        if (Source is not null && !Covered && first)
        {
            Finish(0);
            Move(1);
        }
        else
        {
            Move(Covered ? 0 : 1);
        }
    }

    private void Move(double detail)
    {
        if (!Motion.Allowed || Source is null)
        {
            Finish(detail);
            return;
        }

        BeginAnimation(DetailProperty, new DoubleAnimation(detail, TimeSpan.FromSeconds(0.4)) { BeginTime = TimeSpan.FromSeconds(detail > 0 ? _wait : 0) });
        _wait = 0;
    }

    private void Finish(double detail)
    {
        BeginAnimation(DetailProperty, null);
        SetValue(DetailProperty, detail);
    }

    private void Step(double detail)
    {
        var step = detail >= 1 ? Blocks.Length : detail <= 0 ? -1 : (int)(detail * Blocks.Length);
        if (step == _step)
        {
            return;
        }

        _step = step;
        RenderOptions.SetBitmapScalingMode(this, step < Blocks.Length ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
        InvalidateVisual();
    }
}
