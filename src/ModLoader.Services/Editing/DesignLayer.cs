using ModLoader.Services.Flashlight;
using ModLoader.Sprays;

namespace ModLoader.Services.Editing;

/// <summary>A picture, a text or a ready-made shape of a design. The place is in shares of the height of the canvas.</summary>
public sealed record DesignLayer
{
    /// <summary>The picture, in the folder of the design; null for a text or a shape.</summary>
    public string? File { get; init; }

    /// <summary>Drawn pixel by pixel and already enlarged: it is not blurry however big it is.</summary>
    public bool IsPixelArt { get; init; }

    public string? Text { get; init; }

    public LightShape? Shape { get; init; }

    /// <summary>Of the text or the shape, 0xRRGGBB.</summary>
    public int Color { get; init; } = 0xFFFFFF;

    /// <summary>What was changed of the picture, which is kept as it came.</summary>
    public ImageEdits Edits { get; init; } = ImageEdits.None;

    public double X { get; init; }
    public double Y { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public bool Visible { get; init; } = true;
}

/// <summary>A picture and where it goes, in shares of the height of the canvas; it can stick out.</summary>
public sealed record PlacedPicture(RgbaImage Picture, double X, double Y, double Width, double Height);
