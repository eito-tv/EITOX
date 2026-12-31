using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace ModLoader.Tests.App;

/// <summary>A drawing inside a box of a fixed size smaller than itself comes out cut on the screen, and nothing complains.</summary>
public sealed class PixelArtFitsTests
{
    private const double DefaultPixel = 2;

    [Fact]
    public void No_drawing_is_in_a_box_smaller_than_itself()
    {
        var app = Path.Combine(Root(), "src", "ModLoader.App");
        var sprites = Directory.EnumerateFiles(app, "*.xaml", SearchOption.AllDirectories)
            .SelectMany(file => XDocument.Load(file).Descendants().Where(e => e.Name.LocalName == "PixelSprite").Select(e => (File: Path.GetFileName(file), Sprite: e)))
            .Where(s => s.Sprite.Attribute("Source")?.Value is { Length: > 0 } source && !source.StartsWith('{'))
            .ToList();

        var cut = sprites.Where(s => IsCut(s.Sprite, app)).Select(s => $"{s.File}: {s.Sprite.Attribute("Source")!.Value}").ToList();

        Assert.NotEmpty(sprites);
        Assert.True(cut.Count == 0, "Dibujos más grandes que su hueco:\n" + string.Join('\n', cut));
    }

    private static bool IsCut(XElement sprite, string app)
    {
        var (width, height) = Cell(Path.Combine(app, "Assets", "Pixel", sprite.Attribute("Source")!.Value + ".png"), Number(sprite, "Frames"));
        var pixel = Number(sprite, "Pixel") ?? DefaultPixel;
        return new[] { sprite, sprite.Parent! }.Any(box => Number(box, "Width") < width * pixel || Number(box, "Height") < height * pixel);
    }

    /// <summary>The size of one frame: the strips are frames in a row, square unless the page says how many there are.</summary>
    private static (double Width, double Height) Cell(string png, double? frames)
    {
        Span<byte> head = stackalloc byte[24];
        using var file = File.OpenRead(png);
        file.ReadExactly(head);
        int width = BinaryPrimitives.ReadInt32BigEndian(head[16..]), height = BinaryPrimitives.ReadInt32BigEndian(head[20..]);
        return (width / (frames ?? Math.Max(1, width / height)), height);
    }

    private static double? Number(XElement element, string name) =>
        double.TryParse(element.Attribute(name)?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static string Root([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", ".."));
}
