namespace ModLoader.Sprays;

/// <summary>A small logo in the bottom right corner of a picture. The player takes it off with one click, and it does not come back.</summary>
public static class Watermark
{
    /// <summary>Of the shortest side of the picture.</summary>
    private const double Share = 0.13;

    private const double Opacity = 0.9;

    /// <summary>Where it goes, in the units of the picture.</summary>
    public static (double X, double Y, double Side) Place(double width, double height)
    {
        var side = Math.Min(width, height) * Share;
        var gap = side * 0.3;
        return (width - side - gap, height - side - gap, side);
    }

    /// <summary>Draws it over <paramref name="picture"/>, which changes. Too small a picture stays as it is.</summary>
    public static RgbaImage Put(RgbaImage picture, RgbaImage logo)
    {
        ArgumentNullException.ThrowIfNull(picture);
        ArgumentNullException.ThrowIfNull(logo);
        var (x, y, size) = Place(picture.Width, picture.Height);
        var (left, top, side) = ((int)Math.Round(x), (int)Math.Round(y), (int)Math.Round(size));
        if (side < 8)
        {
            return picture;
        }

        var small = ImageOps.Fit(logo, side, side, FitMode.Contain);
        for (var row = 0; row < side && top + row < picture.Height; row++)
        {
            for (var column = 0; column < side && left + column < picture.Width; column++)
            {
                var from = ((row * side) + column) * 4;
                var to = (((top + row) * picture.Width) + left + column) * 4;
                var over = small.Pixels[from + 3] / 255.0 * Opacity;
                var under = picture.Pixels[to + 3] / 255.0 * (1 - over);
                var total = over + under;
                if (total <= 0)
                {
                    continue;
                }

                for (var c = 0; c < 3; c++)
                {
                    picture.Pixels[to + c] = ImageOps.ClampByte(((small.Pixels[from + c] * over) + (picture.Pixels[to + c] * under)) / total);
                }

                picture.Pixels[to + 3] = ImageOps.ClampByte(total * 255);
            }
        }

        return picture;
    }
}
