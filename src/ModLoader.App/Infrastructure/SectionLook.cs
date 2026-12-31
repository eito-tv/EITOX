using System.Windows;
using System.Windows.Media;
using ModLoader.App.Infrastructure.Scenes;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// The colour and the place of a section: its panels, frames and marks take the colour, and the campaign is behind them
/// (DU40). The pages ask for the theme brushes as dynamic resources; <see cref="OfProperty"/> gives the open page its own.
/// </summary>
/// <param name="Tint">The colour of what is chosen; at least 4.5:1 over the panels, that are made of it too.</param>
/// <param name="Place">Id of the <see cref="LivingScene"/> behind the page; empty for the pages that bring their own.</param>
public sealed record SectionLook(string Tint, string Place)
{
    public static readonly SectionLook Plain = new("#00E5FF", string.Empty);

    /// <summary>The look of the page shown inside the element.</summary>
    public static readonly DependencyProperty OfProperty = DependencyProperty.RegisterAttached("Of", typeof(SectionLook), typeof(SectionLook),
        new PropertyMetadata(null, (d, e) => ((FrameworkElement)d).Resources = ((SectionLook?)e.NewValue ?? Plain).Brushes));

    private static readonly Color Coal = Hex("#0E0E13"), Ash = Hex("#17171E"), Smoke = Hex("#21212A"), Iron = Hex("#2E2E39"), Steel = Hex("#7A7A8A");

    private ResourceDictionary? _brushes;

    public LivingScene? Scene => Place.Length == 0 ? null : LivingScenes.Get(Place);

    public Brush Mark => (Brush)Brushes["Accent"];

    /// <summary>The brushes of the theme that change with the section, by their key in Theme.xaml.</summary>
    public ResourceDictionary Brushes => _brushes ??= Make(Hex(Tint));

    public static SectionLook? GetOf(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (SectionLook?)element.GetValue(OfProperty);
    }

    public static void SetOf(DependencyObject element, SectionLook? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(OfProperty, value);
    }

    private static ResourceDictionary Make(Color tint)
    {
        var surface = Mix(Coal, tint, 0.055);
        return new ResourceDictionary
        {
            ["Accent"] = Solid(tint),
            ["AccentHover"] = Solid(Mix(tint, Colors.White, 0.5)),
            ["AccentSoft"] = Solid(Mix(Coal, tint, 0.2)),
            ["Surface"] = Solid(surface),
            ["Surface2"] = Solid(Mix(Ash, tint, 0.075)),
            ["Surface3"] = Solid(Mix(Smoke, tint, 0.1)),
            ["Border"] = Solid(Mix(Iron, tint, 0.2)),
            ["ControlBorder"] = Solid(Mix(Steel, tint, 0.25)),
            ["OverScene"] = Solid(Color.FromArgb(0xF2, surface.R, surface.G, surface.B)),
            ["FadeToSurface"] = Fade(surface),
            ["Panel"] = Panel(surface, tint),
        };
    }

    /// <summary>A panel with its awning: the colour of the section hangs from the top and breaks up in pixels.</summary>
    private static DrawingBrush Panel(Color surface, Color tint)
    {
        const double Far = 6000;
        var dither = new DrawingBrush(new GeometryDrawing(Solid(tint), null, Geometry.Parse("M0,0 H4 V4 H0 Z M4,4 H8 V8 H4 Z")))
        {
            TileMode = TileMode.Tile,
            ViewportUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(0, 0, 8, 8),
            ViewboxUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, 8, 8),
        };
        dither.Freeze();
        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing(Solid(Color.FromArgb(0xF2, surface.R, surface.G, surface.B)), null, new RectangleGeometry(new Rect(0, 0, Far, Far))));
        drawing.Children.Add(new GeometryDrawing(Solid(tint), null, new RectangleGeometry(new Rect(0, 0, Far, 4))));
        drawing.Children.Add(new GeometryDrawing(dither, null, new RectangleGeometry(new Rect(0, 4, Far, 8))));
        var panel = new DrawingBrush(drawing) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };
        panel.Freeze();
        return panel;
    }

    private static LinearGradientBrush Fade(Color surface)
    {
        var fade = new LinearGradientBrush(Color.FromArgb(0, surface.R, surface.G, surface.B), Color.FromArgb(0xF0, surface.R, surface.G, surface.B), new Point(0, 0), new Point(0, 1));
        fade.Freeze();
        return fade;
    }

    private static Color Hex(string text) => (Color)ColorConverter.ConvertFromString(text);

    private static Color Mix(Color a, Color b, double share) => Color.FromRgb(Part(a.R, b.R, share), Part(a.G, b.G, share), Part(a.B, b.B, share));

    private static byte Part(byte a, byte b, double share) => (byte)Math.Round(a + ((b - a) * share));

    private static SolidColorBrush Solid(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}

/// <summary>One look for each section, and the same one for the windows it opens.</summary>
public static class SectionLooks
{
    public static readonly SectionLook Mods = new("#FF9A62", "blood_harvest"), Packages = new("#C9A2FF", "the_parish"), Sprays = new("#FF77D0", "el_metro"),
        Flashlight = new("#FFD95A", "last_stand"), Crosshair = new("#FF8A7A", "dead_air"), Menu = new("#5FE3C8", "dark_carnival"), Tools = new("#00E5FF", "dead_center"),
        Steam = new("#6CC4F7", "no_mercy"), Repair = new("#7FE0A0", "no_mercy"), Rate = new("#FFC94D", "swamp_fever"), Settings = new("#FFB86B", "hard_rain"), Feedback = new("#A6E36B", "swamp_fever");

    /// <summary>The parts of «Menú del juego»: the same panel, each with its own colour.</summary>
    public static readonly SectionLook MenuOpening = new("#FFB86B", "dark_carnival"), MenuIcons = new("#C9A2FF", "dark_carnival"), MenuSong = new("#FF77D0", "dark_carnival"), MenuSounds = new("#FFD95A", "dark_carnival");
}
