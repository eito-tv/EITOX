using System.Runtime.CompilerServices;
using ModLoader.Sprays;

namespace ModLoader.Services.Editing;

/// <summary>Puts the layers of a design over each other, for every editor whose canvas is a whole picture («Steam», «Menú del juego»).</summary>
public static class LayerPainter
{
    /// <summary>A layer is shown from a copy of this side while it is being made: moving a big photo would not be smooth.</summary>
    private const int ShownSide = 1280;

    /// <summary>A picture enlarged more than this looks blurry.</summary>
    private const double MostEnlarged = 1.5;

    private static readonly ConditionalWeakTable<RgbaImage, RgbaImage> Reduced = [];

    public static bool IsEmpty(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return !state.Layers.Any(l => l.Design.Visible);
    }

    /// <summary>Some picture is much smaller than the place it fills. Texts and shapes are drawn, not enlarged.</summary>
    /// <param name="height">Of the finished picture.</param>
    public static bool IsBlurry(EditorState state, int height)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Layers.Any(l => l.Design is { Visible: true, File: not null, IsPixelArt: false } d && Math.Max(d.Width * height / l.Picture.Width, d.Height * height / l.Picture.Height) > MostEnlarged);
    }

    /// <param name="color">Behind everything, 0xRRGGBB; null leaves it transparent.</param>
    /// <param name="isFinal">With the pictures as they are; if not, with smaller copies of them.</param>
    public static RgbaImage Paint(EditorState state, int? color, int width, int height, bool isFinal)
    {
        ArgumentNullException.ThrowIfNull(state);
        var canvas = color is { } c ? RgbaImage.Solid(width, height, (byte)(c >> 16), (byte)(c >> 8), (byte)c) : new RgbaImage(width, height);
        foreach (var layer in state.Layers.Where(l => l.Design is { Visible: true, Width: > 0, Height: > 0 }))
        {
            var (picture, d) = (isFinal ? layer.Picture : Small(layer.Picture), layer.Design);
            canvas = ImageOps.Over(canvas, ImageOps.Place(picture, width, height, d.Width * height / picture.Width, d.Height * height / picture.Height, d.X * height, d.Y * height));
        }

        return canvas;
    }

    private static RgbaImage Small(RgbaImage picture)
    {
        var side = Math.Max(picture.Width, picture.Height);
        return side <= ShownSide ? picture : Reduced.GetValue(picture, p => ImageOps.Fit(p, Math.Max(1, p.Width * ShownSide / side), Math.Max(1, p.Height * ShownSide / side), FitMode.Stretch));
    }
}
