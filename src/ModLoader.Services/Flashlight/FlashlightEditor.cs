using ModLoader.Services.Editing;
using ModLoader.Sprays;

namespace ModLoader.Services.Flashlight;

/// <param name="LightPicture">The one of <see cref="LightKind.Picture"/>.</param>
public sealed record FlashlightState(FlashlightLook Look, RgbaImage? LightPicture, string? LightFile, IReadOnlyList<EditorLayer> Layers, string? SelectedId) : EditorState(Layers, SelectedId)
{
    public static readonly FlashlightState Empty = new(new FlashlightLook(), null, null, [], null);
}

/// <summary>The flashlight being made: layers over a light. The size of the light is already in the places the player sees.</summary>
public sealed class FlashlightEditor() : LayerEditor(FlashlightState.Empty)
{
    public new FlashlightState State => (FlashlightState)base.State;

    /// <param name="kind">The same one for every step of a slider.</param>
    public void SetLook(Func<FlashlightLook, FlashlightLook> change, string kind = "")
    {
        ArgumentNullException.ThrowIfNull(change);
        var look = change(State.Look);
        if (look != State.Look)
        {
            Apply(State with { Look = look }, kind);
        }
    }

    /// <summary>The game's own light, or the one of a mod, behind everything.</summary>
    public void SetLightPicture(RgbaImage picture)
    {
        ArgumentNullException.ThrowIfNull(picture);
        Apply(State with { LightPicture = picture, LightFile = NewFile(), Look = State.Look with { Light = LightKind.Picture } });
    }

    public Painted Paint(int side, double gameLight) => Paint(State, side, gameLight);

    /// <summary>It does not touch the editor: it can work outside the interface.</summary>
    public static Painted Paint(FlashlightState state, int side, double gameLight)
    {
        ArgumentNullException.ThrowIfNull(state);
        return FlashlightPainter.Paint(state.Look, state.LightPicture,
            [.. state.Layers.Where(l => l.Design.Visible).Select(l => new PlacedPicture(l.Picture, l.Design.X, l.Design.Y, l.Design.Width, l.Design.Height))], side, gameLight);
    }

    protected override double Scale => Math.Clamp(State.Look.Size, 10, FlashlightPainter.MostSize) / 100.0;

    /// <summary>Whole inside the circle.</summary>
    protected override double WholeScale(double width, double height) => 0.84 / Math.Sqrt((width * width) + (height * height));

    protected override bool SameDesign(EditorState a, EditorState b) =>
        a is FlashlightState x && b is FlashlightState y && x.Look == y.Look && x.LightFile == y.LightFile && base.SameDesign(a, b);
}
