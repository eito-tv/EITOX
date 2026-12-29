using System.Globalization;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ModLoader.App.ViewModels;

/// <summary>A colour the pickers offer (0xRRGGBB).</summary>
/// <param name="IsNone">Black that means «nothing»: a contour of that colour is not seen. It is shown crossed out.</param>
public sealed record Swatch(string Name, int Rgb, bool IsNone = false)
{
    public static readonly Swatch Black = new("Negro", 0), NoContour = new("Sin contorno", 0, IsNone: true), GoesOff = new("Se apaga", 0, IsNone: true);

    /// <summary>The bright ones first and the soft ones below, in the order of the rainbow.</summary>
    public static readonly IReadOnlyList<Swatch> Bright =
    [
        new("Rojo", 0xFF0000), new("Naranja", 0xFF6A00), new("Ámbar", 0xFFB400), new("Amarillo", 0xFFFF00), new("Lima", 0xB4FF00),
        new("Verde", 0x00FF00), new("Menta", 0x00FF96), new("Cian", 0x00FFFF), new("Celeste", 0x00AAFF), new("Azul", 0x0040FF),
        new("Morado", 0x8000FF), new("Magenta", 0xFF00FF), new("Rosa", 0xFF0096), new("Blanco", 0xFFFFFF),
        new("Coral", 0xFF6B6B), new("Durazno", 0xFFA366), new("Crema", 0xFFD98A), new("Limón", 0xFFFF99), new("Pistache", 0xC8FF8C),
        new("Verde claro", 0x8CFF9E), new("Agua", 0x8CFFE1), new("Hielo", 0xB3F0FF), new("Azul claro", 0x8AB6DC), new("Lavanda", 0xB9A6FF),
        new("Lila", 0xE0A3FF), new("Rosa claro", 0xFFA6D9), new("Gris", 0x808080),
    ];

    public SolidColorBrush Brush { get; } = Paint(Rgb);

    public static SolidColorBrush Paint(int rgb)
    {
        var brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return brush;
    }

    public static string Hex(int rgb) => $"#{rgb:X6}";

    public static bool TryParseHex(string? text, out int rgb)
    {
        var t = (text ?? string.Empty).Trim().TrimStart('#');
        return int.TryParse(t, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb) && t.Length == 6;
    }
}

/// <summary>A colour the player chooses: one of the palette or their own.</summary>
public partial class ColorChoice : ObservableObject
{
    private readonly Action _changed;

    /// <param name="black">What black means here.</param>
    public ColorChoice(int rgb, Swatch black, Action changed)
    {
        _changed = changed;
        _rgb = rgb;
        _hexInput = Swatch.Hex(rgb);
        Palette = [.. Swatch.Bright, black];
    }

    public IReadOnlyList<Swatch> Palette { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Brush), nameof(Picked))]
    private int _rgb;

    [ObservableProperty]
    private string _hexInput;

    public SolidColorBrush Brush => Swatch.Paint(Rgb);

    /// <summary>The one of the palette it is; null for a colour of their own.</summary>
    public Swatch? Picked
    {
        get => Palette.FirstOrDefault(s => s.Rgb == Rgb);
        set => Rgb = value?.Rgb ?? Rgb;
    }

    partial void OnRgbChanged(int value)
    {
        HexInput = Swatch.Hex(value);
        _changed();
    }

    partial void OnHexInputChanged(string value)
    {
        if (Swatch.TryParseHex(value, out var rgb))
        {
            Rgb = rgb;
        }
    }
}
