using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ModLoader.Services.Sounds;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// The top of every page: its name, one line that says what it is for, and a place of the campaigns behind (<see cref="PixelScene"/>).
/// The content goes on the right: the page's main buttons. The look is in Theme.xaml.
/// </summary>
public sealed class SectionHeader : ContentControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(SectionHeader), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(SectionHeader), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty TallProperty = DependencyProperty.Register(nameof(Tall), typeof(double), typeof(SectionHeader), new PropertyMetadata(88d));
    public static readonly DependencyProperty SceneProperty = DependencyProperty.Register(nameof(Scene), typeof(string), typeof(SectionHeader), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty LightProperty = DependencyProperty.Register(nameof(Light), typeof(ImageSource), typeof(SectionHeader), new PropertyMetadata(null));

    /// <summary>The player's flashlight, that goes along it (<see cref="LightSweep"/>).</summary>
    public ImageSource? Light
    {
        get => (ImageSource?)GetValue(LightProperty);
        set => SetValue(LightProperty, value);
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>Height of the picture: 88 shows it whole; the pages with a lot of work inside use 64.</summary>
    public double Tall
    {
        get => (double)GetValue(TallProperty);
        set => SetValue(TallProperty, value);
    }

    /// <summary>Which <see cref="PixelScene.Place"/> is behind: «mods».</summary>
    public string Scene
    {
        get => (string)GetValue(SceneProperty);
        set => SetValue(SceneProperty, value);
    }
}

/// <summary>
/// «Abasteciendo el refugio» (DU10): while a package is made, the shelf of the safe room fills up. How many things are on it
/// is the real progress; each one drops in with the sound of loading a shell.
/// </summary>
public sealed class SupplyShelf : PixelElement
{
    public static readonly DependencyProperty PercentProperty = DependencyProperty.Register(nameof(Percent), typeof(double), typeof(SupplyShelf),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((SupplyShelf)d).OnPercentChanged((double)e.OldValue, (double)e.NewValue)));

    private static readonly string[] Supplies = ["objetos/botiquin", "objetos/municion", "objetos/pastillas", "objetos/molotov", "objetos/bomba"];

    /// <summary>Art pixels above its place in each tick of the fall.</summary>
    private static readonly int[] Fall = [14, 8, 3, 0];
    private const int Gap = 8, Tall = 84, Plank = 5;

    private static readonly Brush Wood = PixelArt.Paint("#6B4A2E"), WoodLight = PixelArt.Paint("#8C6440"), WoodDark = PixelArt.Paint("#3A2718");
    private int _falling = Fall.Length;

    /// <summary>0–100.</summary>
    public double Percent
    {
        get => (double)GetValue(PercentProperty);
        set => SetValue(PercentProperty, value);
    }

    protected override bool Moves => _falling < Fall.Length;

    private static int CountAt(double percent) => Math.Clamp((int)Math.Floor(percent / 100 * Supplies.Length) + 1, 1, Supplies.Length);

    private void OnPercentChanged(double before, double now)
    {
        if (IsVisible && CountAt(now) > CountAt(before))
        {
            Sfx.Play(UiSound.Load);
            _falling = UiPrefs.Current.Animate ? 0 : Fall.Length;
            UpdateClock();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var pixel = PixelArt.Snap(this, PixelArt.DefaultPixel);
        return new Size((Supplies.Sum(s => PixelArt.Load(s)[0].PixelWidth) + (Gap * (Supplies.Length + 1))) * pixel, (Tall + Plank) * pixel);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        var pixel = PixelArt.Snap(this, PixelArt.DefaultPixel);
        var count = CountAt(Percent);
        var x = Gap;
        for (var i = 0; i < Supplies.Length; i++)
        {
            var art = PixelArt.Load(Supplies[i])[0];
            if (i < count)
            {
                var above = i == count - 1 && Moves ? Fall[_falling] : 0;
                drawingContext.DrawImage(art, new Rect(x * pixel, (Tall - art.PixelHeight - above) * pixel, art.PixelWidth * pixel, art.PixelHeight * pixel));
            }

            x += art.PixelWidth + Gap;
        }

        drawingContext.DrawRectangle(WoodLight, null, new Rect(0, Tall * pixel, x * pixel, pixel));
        drawingContext.DrawRectangle(Wood, null, new Rect(0, (Tall + 1) * pixel, x * pixel, 3 * pixel));
        drawingContext.DrawRectangle(WoodDark, null, new Rect(0, (Tall + 4) * pixel, x * pixel, pixel));
    }

    protected override void Advance()
    {
        _falling++;
        InvalidateVisual();
        UpdateClock();
    }

    protected override void Still()
    {
        _falling = Fall.Length;
        InvalidateVisual();
    }
}
