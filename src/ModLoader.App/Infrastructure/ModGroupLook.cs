using System.Windows.Media;
using ModLoader.Services;

namespace ModLoader.App.Infrastructure;

/// <summary>The drawing and the colour of each kind of mod, to know it without reading.</summary>
/// <param name="Sprite">A strip of Assets/Pixel/clases.</param>
public sealed record ModGroupLook(string Name, string Sprite, Brush Mark)
{
    private static readonly Dictionary<ModGroup, ModGroupLook> All = new()
    {
        [ModGroup.Weapons] = Make(ModGroup.Weapons, "armas", "#FF9A4D"),
        [ModGroup.Characters] = Make(ModGroup.Characters, "personajes", "#6FB8FF"),
        [ModGroup.Infected] = Make(ModGroup.Infected, "infectados", "#6FDD7A"),
        [ModGroup.Textures] = Make(ModGroup.Textures, "aspecto", "#FF8AD4"),
        [ModGroup.Models] = Make(ModGroup.Models, "objetos", "#FFC94D"),
        [ModGroup.Sounds] = Make(ModGroup.Sounds, "sonidos", "#C29BFF"),
        [ModGroup.Interface] = Make(ModGroup.Interface, "pantalla", "#4DE1E8"),
        [ModGroup.Effects] = Make(ModGroup.Effects, "efectos", "#FF7A85"),
        [ModGroup.Maps] = Make(ModGroup.Maps, "mapas", "#A4DD55"),
        [ModGroup.Scripts] = Make(ModGroup.Scripts, "reglas", "#B4BDCC"),
        [ModGroup.Other] = Make(ModGroup.Other, "otros", "#D2A67E"),
    };

    public static ModGroupLook Of(ModGroup group) => All[group];

    private static ModGroupLook Make(ModGroup group, string sprite, string color) => new(ModPresentation.GroupLabel(group), $"clases/{sprite}", PixelArt.Paint(color));
}
