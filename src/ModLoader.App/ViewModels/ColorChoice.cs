using System.Globalization;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using ModLoader.Core;

namespace ModLoader.App.ViewModels;

/// <summary>A colour the pickers offer (0xRRGGBB).</summary>
/// <param name="IsNone">Black that means «nothing»: a contour of that colour is not seen. It is shown crossed out.</param>
public sealed record Swatch(string Name, int Rgb, bool IsNone = false)
{
    public static readonly Swatch Black = new(Lang.T("Negro"), 0), NoContour = new(Lang.T("Sin contorno"), 0, IsNone: true), GoesOff = new(Lang.T("Se apaga"), 0, IsNone: true);

    /// <summary>The bright ones first and the soft ones below, in the order of the rainbow.</summary>
    public static readonly IReadOnlyList<Swatch> Bright =
    [
        new(Lang.T("Rojo"), 0xFF0000), new(Lang.T("Naranja"), 0xFF6A00), new(Lang.T("Ámbar"), 0xFFB400), new(Lang.T("Amarillo"), 0xFFFF00), new(Lang.T("Lima"), 0xB4FF00),
        new(Lang.T("Verde"), 0x00FF00), new(Lang.T("Menta"), 0x00FF96), new(Lang.T("Cian"), 0x00FFFF), new(Lang.T("Celeste"), 0x00AAFF), new(Lang.T("Azul"), 0x0040FF),
        new(Lang.T("Morado"), 0x8000FF), new(Lang.T("Magenta"), 0xFF00FF), new(Lang.T("Rosa"), 0xFF0096), new(Lang.T("Blanco"), 0xFFFFFF),
        new(Lang.T("Coral"), 0xFF6B6B), new(Lang.T("Durazno"), 0xFFA366), new(Lang.T("Crema"), 0xFFD98A), new(Lang.T("Limón"), 0xFFFF99), new(Lang.T("Pistache"), 0xC8FF8C),
        new(Lang.T("Verde claro"), 0x8CFF9E), new(Lang.T("Agua"), 0x8CFFE1), new(Lang.T("Hielo"), 0xB3F0FF), new(Lang.T("Azul claro"), 0x8AB6DC), new(Lang.T("Lavanda"), 0xB9A6FF),
        new(Lang.T("Lila"), 0xE0A3FF), new(Lang.T("Rosa claro"), 0xFFA6D9), new(Lang.T("Gris"), 0x808080),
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
