using System.Globalization;
using ModLoader.Backgrounds;
using ModLoader.Services.Editing;
using ModLoader.Sprays;

namespace ModLoader.Services.MenuArt;

/// <summary>One of the pictures of the game's menu, with the size it is made at.</summary>
/// <param name="Id">Names the folder of its design.</param>
/// <param name="HasMenu">The menu goes over it: it can be darkened and blurred so that it is read.</param>
public sealed record MenuArtPlace(string Id, string Name, int Width, int Height, bool HasMenu = false)
{
    /// <summary>The size a background is converted at (<see cref="StillPlan"/>), so nothing is scaled twice.</summary>
    private static readonly (int Width, int Height) Screen = StillPlan.OutputSize(StillPlan.MaxWidth, StillPlan.MaxWidth * 9 / 16);

    /// <param name="index">0 to 4.</param>
    public static MenuArtPlace Background(int index) =>
        new(string.Create(CultureInfo.InvariantCulture, $"fondo-{index + 1}"), string.Create(CultureInfo.CurrentCulture, $"Fondo {index + 1}"), Screen.Width, Screen.Height, HasMenu: true);

    public static MenuArtPlace Opening { get; } = new("abrir", "Imagen al abrir", 1920, 1080);

    /// <param name="original">The game's own: the new one has its size.</param>
    public static MenuArtPlace Icon(MenuIcon icon, VtfInfo original)
    {
        ArgumentNullException.ThrowIfNull(icon);
        ArgumentNullException.ThrowIfNull(original);
        return new($"icono-{icon.Id}", icon.Name, original.Width, original.Height);
    }

    public double Aspect => Width / (double)Height;
}

/// <param name="Color">Behind everything, 0xRRGGBB.</param>
/// <param name="Darken">0 to 100, as in <see cref="BackgroundEdits"/>.</param>
/// <param name="Blur">0 to 100, as in <see cref="BackgroundEdits"/>.</param>
public sealed record MenuArtState(int Color, int Darken, int Blur, IReadOnlyList<EditorLayer> Layers, string? SelectedId) : EditorState(Layers, SelectedId)
{
    public static readonly MenuArtState Empty = new(0x000000, 0, 0, [], null);
}

/// <summary>One of the pictures of the menu being made, on a canvas with its shape.</summary>
public sealed class MenuArtEditor(MenuArtPlace place) : LayerEditor(MenuArtState.Empty, place.Aspect)
{
    public MenuArtPlace Place { get; } = place;

    public new MenuArtState State => (MenuArtState)base.State;

    public void SetColor(int color) => Change(State with { Color = color }, "color");

    public void SetDarken(int amount) => Change(State with { Darken = Math.Clamp(amount, 0, 100) }, "darken");

    public void SetBlur(int amount) => Change(State with { Blur = Math.Clamp(amount, 0, 100) }, "blur");

    /// <summary>The same step for the whole drag of a slider or over the palette.</summary>
    private void Change(MenuArtState next, string kind)
    {
        if ((next.Color, next.Darken, next.Blur) != (State.Color, State.Darken, State.Blur))
        {
            Apply(next, kind);
        }
    }

    protected override bool SameDesign(EditorState a, EditorState b) =>
        a is MenuArtState x && b is MenuArtState y && (x.Color, x.Darken, x.Blur) == (y.Color, y.Darken, y.Blur) && base.SameDesign(a, b);
}

public static class MenuArtPainter
{
    /// <summary>How it is going, at the size it is shown.</summary>
    /// <param name="mark">The logo of the corner; null without it.</param>
    public static RgbaImage Preview(MenuArtState state, MenuArtPlace place, int height, RgbaImage? mark = null)
    {
        ArgumentNullException.ThrowIfNull(place);
        return Paint(state, Math.Max(1, (int)Math.Round(height * place.Aspect)), height, isFinal: false, mark);
    }

    /// <summary>The picture for the game. The logo of a background is put when it is converted, so it can be taken off later.</summary>
    public static RgbaImage Finish(MenuArtState state, MenuArtPlace place)
    {
        ArgumentNullException.ThrowIfNull(place);
        return Paint(state, place.Width, place.Height, isFinal: true, mark: null);
    }

    private static RgbaImage Paint(MenuArtState state, int width, int height, bool isFinal, RgbaImage? mark)
    {
        ArgumentNullException.ThrowIfNull(state);
        var image = LayerPainter.Paint(state, state.Color, width, height, isFinal);
        return state is { Darken: 0, Blur: 0 } && mark is null ? image
            : BackgroundRenderer.Render(image, new BackgroundEdits { Darken = state.Darken, Blur = state.Blur }, width, height, mark);
    }

    /// <summary>A picture adjusted before there were layers: the same frame, light and colours, to go on from there.</summary>
    public static MenuArtState From(RgbaImage picture, BackgroundEdits edits, MenuArtPlace place)
    {
        ArgumentNullException.ThrowIfNull(picture);
        ArgumentNullException.ThrowIfNull(edits);
        ArgumentNullException.ThrowIfNull(place);
        var (x, y, width, height) = edits.Frame(picture.Width, picture.Height, place.Width, place.Height);
        var changes = new ImageEdits { Brightness = edits.Brightness, Contrast = edits.Contrast, Saturation = edits.Saturation };
        // In shares of the height of the canvas; across, the frame is the whole width.
        var (across, down) = (place.Aspect / width, 1.0 / height);
        var layer = new EditorLayer(Guid.NewGuid().ToString("N"), picture, changes.Apply(picture), new DesignLayer
        {
            File = $"{Guid.NewGuid():N}.png",
            Edits = changes,
            X = -x * across,
            Y = -y * down,
            Width = picture.Width * across,
            Height = picture.Height * down,
        });
        return new MenuArtState(MenuArtState.Empty.Color, edits.Darken, edits.Blur, [layer], layer.Id);
    }
}
