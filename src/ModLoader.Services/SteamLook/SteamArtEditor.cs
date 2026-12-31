using ModLoader.Services.Editing;
using ModLoader.Sprays;
using ModLoader.Steam;

namespace ModLoader.Services.SteamLook;

/// <param name="Color">Behind everything, 0xRRGGBB. A logo has nothing behind.</param>
public sealed record SteamArtState(int Color, IReadOnlyList<EditorLayer> Layers, string? SelectedId) : EditorState(Layers, SelectedId)
{
    public static readonly SteamArtState Empty = new(0x000000, [], null);
}

/// <summary>One of the pictures of Steam being made, on a canvas with its shape.</summary>
public sealed class SteamArtEditor(SteamArtKind kind) : LayerEditor(SteamArtState.Empty, SteamArtPainter.Aspect(kind))
{
    public new SteamArtState State => (SteamArtState)base.State;

    /// <summary>The same one for every step of a drag over the palette.</summary>
    public void SetColor(int color, string kind = "color")
    {
        if (color != State.Color)
        {
            Apply(State with { Color = color }, kind);
        }
    }

    /// <summary>A logo is a figure: what is cut of it is missed.</summary>
    protected override bool PhotosFill => kind is not SteamArtKind.Logo;

    protected override bool SameDesign(EditorState a, EditorState b) => a is SteamArtState x && b is SteamArtState y && x.Color == y.Color && base.SameDesign(a, b);
}

/// <summary>Paints them with the measures that Valve asks for (partner.steamgames.com › «Library assets»).</summary>
public static class SteamArtPainter
{
    public static (int Width, int Height) SizeOf(SteamArtKind kind) => kind switch
    {
        SteamArtKind.Cover => (600, 900),
        SteamArtKind.Hero => (3840, 1240),
        SteamArtKind.Logo => (1280, 720),
        _ => (920, 430),
    };

    public static double Aspect(SteamArtKind kind) => SizeOf(kind) is var (w, h) ? w / (double)h : 1;

    public static bool IsEmpty(SteamArtState state) => LayerPainter.IsEmpty(state);

    /// <summary>Some picture is much smaller than the place it fills.</summary>
    public static bool IsBlurry(SteamArtState state, SteamArtKind kind) => LayerPainter.IsBlurry(state, SizeOf(kind).Height);

    /// <summary>Some picture is a whole square, without anything transparent.</summary>
    public static bool IsSolid(SteamArtState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Layers.Any(l => l.Design is { Visible: true, File: not null } && !l.Picture.HasTransparency());
    }

    /// <summary>How it is going, at the size it is shown.</summary>
    /// <param name="mark">The logo of the corner; null without it. A logo of the game never has it.</param>
    public static RgbaImage Preview(SteamArtState state, SteamArtKind kind, int height, RgbaImage? mark = null) => Marked(Paint(state, kind, height, isFinal: false), kind, mark);

    /// <summary>The picture for Steam. A logo goes without its empty edges: Steam puts it in a corner by them.</summary>
    public static RgbaImage Finish(SteamArtState state, SteamArtKind kind, RgbaImage? mark = null)
    {
        var image = Paint(state, kind, SizeOf(kind).Height, isFinal: true);
        return kind is SteamArtKind.Logo ? Trimmed(image) : Marked(image, kind, mark);
    }

    private static RgbaImage Marked(RgbaImage image, SteamArtKind kind, RgbaImage? mark) => mark is null || kind is SteamArtKind.Logo ? image : Watermark.Put(image, mark);

    /// <summary>Without what is empty around it; the same one when nothing is seen.</summary>
    public static RgbaImage Trimmed(RgbaImage image) =>
        ImageOps.VisibleBounds(image) is { } b && (b.Width < image.Width || b.Height < image.Height) ? ImageOps.Crop(image, b.X, b.Y, b.Width, b.Height) : image;

    private static RgbaImage Paint(SteamArtState state, SteamArtKind kind, int height, bool isFinal)
    {
        ArgumentNullException.ThrowIfNull(state);
        return LayerPainter.Paint(state, kind is SteamArtKind.Logo ? null : state.Color, Math.Max(1, (int)Math.Round(height * Aspect(kind))), height, isFinal);
    }
}
