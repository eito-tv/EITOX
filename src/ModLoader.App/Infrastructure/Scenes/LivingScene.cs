namespace ModLoader.App.Infrastructure.Scenes;

/// <summary>
/// A place of a campaign that never stops: three layers of art (cielo, fondo, frente) and what happens between them.
/// The picture depends only on the time, so any moment can be drawn again (screenshots, tests).
/// Those with a sky also bring its clouds (nubes), which go by with the <see cref="Wind"/>.
/// To add one: its PNG in Assets/Escenas/&lt;id&gt;, a class here and a line in <see cref="LivingScenes"/>. Its wall in the
/// side menu (<see cref="Side"/>) can come later.
/// </summary>
public abstract class LivingScene
{
    private readonly Lock _loading = new();
    private SceneLayer? _sky, _clouds, _back, _front;
    private int _users;

    /// <summary>Folder of its art, and what the settings remember.</summary>
    public abstract string Id { get; }

    public abstract string Name { get; }

    /// <summary>Which of the game's menu songs goes with it (1-5, in the order of the campaigns).</summary>
    public abstract int Song { get; }

    /// <summary>The side menu while this is the place; null leaves it plain.</summary>
    public virtual SideDecor? Side => null;

    /// <summary>How fast the clouds go by, in art pixels a second; 0 when the place has none.</summary>
    protected virtual double Wind => 0;

    public bool IsReady => _front is not null;

    protected SceneLayer Back => _back!;
    protected SceneLayer Front => _front!;

    /// <summary>Reads the art, off the interface thread. Whoever shows the scene calls it once, and <see cref="Unload"/> when it is done.</summary>
    public void Load()
    {
        lock (_loading)
        {
            if (_users++ > 0)
            {
                return;
            }

            _sky = SceneArt.Layer(Id, "cielo");
            _clouds = Wind == 0 ? null : SceneArt.Layer(Id, "nubes");
            _back = SceneArt.Layer(Id, "fondo");
            LoadMore();
            _front = SceneArt.Layer(Id, "frente");
        }
    }

    /// <summary>One less shows it: the pixels go when nobody does.</summary>
    public void Unload()
    {
        lock (_loading)
        {
            if (--_users == 0)
            {
                _sky = _clouds = _back = _front = null;
            }
        }
    }

    public void Render(PixelCanvas art, double t)
    {
        ArgumentNullException.ThrowIfNull(art);
        if (_sky is null || _back is null || _front is null)
        {
            return;
        }

        _sky.Pixels.CopyTo(art.Pixels, 0);
        Sky(art, t);
        if (_clouds is not null)
        {
            art.Draw(_clouds, (int)Life.Loop(t * Wind, PixelCanvas.Width));
        }

        Far(art, t);
        art.Draw(_back);
        Middle(art, t);
        art.Draw(_front);
        Near(art, t);
    }

    /// <summary>Its own pictures.</summary>
    protected virtual void LoadMore()
    {
    }

    /// <summary>Behind the clouds.</summary>
    protected virtual void Sky(PixelCanvas art, double t)
    {
    }

    /// <summary>Between the sky and the buildings.</summary>
    protected virtual void Far(PixelCanvas art, double t)
    {
    }

    /// <summary>Between the buildings and what is close.</summary>
    protected virtual void Middle(PixelCanvas art, double t)
    {
    }

    /// <summary>In front of everything.</summary>
    protected virtual void Near(PixelCanvas art, double t)
    {
    }

    /// <summary>Darkens the lamps of a layer that are off now.</summary>
    internal static void Lamps(PixelCanvas art, SceneLayer layer, SceneLight light, Func<SceneLamp, int, bool> isOn)
    {
        ArgumentNullException.ThrowIfNull(art);
        ArgumentNullException.ThrowIfNull(layer);
        var lamps = layer.Lamps(light);
        for (var k = 0; k < lamps.Count; k++)
        {
            if (isOn(lamps[k], k))
            {
                continue;
            }

            for (var i = 0; i < lamps[k].Pixels.Length; i++)
            {
                art.Pixels[lamps[k].Pixels[i]] = lamps[k].Off[i];
            }
        }
    }

    /// <summary>Windows: now and then somebody turns a light off for a while.</summary>
    protected static void Windows(PixelCanvas art, SceneLayer layer, double t) =>
        Lamps(art, layer, SceneLight.Window, (_, k) => Life.Chance((k * 131) + (int)Math.Floor((t + (Life.Chance(k) * 17)) / 17)) > 0.16);

    /// <summary>Neon that fails for an instant.</summary>
    protected static void Neon(PixelCanvas art, SceneLayer layer, double t) =>
        Lamps(art, layer, SceneLight.Neon, (_, k) =>
        {
            var at = Life.Loop(t + (k * 3.7), 11 + (k % 3));
            return !(at < 0.08 || at is > 0.2 and < 0.28 || at is > 0.5 and < 0.53);
        });
}

/// <summary>Every scene, in the order they go by (DU36), and never two in a row with the same song.</summary>
public static class LivingScenes
{
    public static IReadOnlyList<LivingScene> All { get; } =
    [
        new NoMercyScene(), new ParishScene(), new DarkCarnivalScene(), new DeadCenterScene(), new SwampFeverScene(),
        new BloodHarvestScene(), new HardRainScene(), new LastStandScene(), new SubwayScene(), new DeadAirScene(),
    ];

    /// <summary>The scene with that id; the first one when it is unknown (a scene that no longer exists).</summary>
    public static LivingScene Get(string? id) => All.FirstOrDefault(s => s.Id == id) ?? All[0];

    public static IReadOnlyList<string> Ids { get; } = [.. All.Select(s => s.Id)];
}
