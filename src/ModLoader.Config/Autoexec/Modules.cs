namespace ModLoader.Config.Autoexec;

// Every variable below was checked against the cvar registrations in Left 4 Dead 2's binaries (name, default value,
// FCVAR flags). None is FCVAR_CHEAT. Variables that exist but are cheat-protected (cl_glow_brightness,
// cl_glow_blur_scale) or development-only are deliberately absent. See docs/herramientas-autoexec.md.

public enum GlowGroup
{
    Survivors,
    Health,
    Infected,
    Items,
}

/// <summary>One colour the game lets you change (three cvars _r/_g/_b with values 0–1; some also have a colour-blind twin).</summary>
public sealed record GlowColor(string Id, GlowGroup Group, string Label, string Detail, string BaseName, bool HasColorblind, double R, double G, double B)
{
    public string RName => BaseName + "_r";
    public string GName => BaseName + "_g";
    public string BName => BaseName + "_b";

    public IEnumerable<string> CvarNames(bool includeColorblind)
    {
        yield return RName;
        yield return GName;
        yield return BName;
        if (includeColorblind && HasColorblind)
        {
            yield return BaseName + "_colorblind_r";
            yield return BaseName + "_colorblind_g";
            yield return BaseName + "_colorblind_b";
        }
    }
}

/// <summary>A ready-made set of colours (0xRRGGBB) and effects for every situation.</summary>
public sealed record GlowLook(string Id, string Name, string Detail, IReadOnlyDictionary<string, int> Colors, IReadOnlyDictionary<string, GlowEffect> Effects);

/// <summary>Colours of the contours, and the ones that blink or go through the rainbow (<see cref="GlowScript"/>).</summary>
public sealed class GlowsModule : AutoexecModule
{
    /// <summary>«@luz:survivor»: the effect of a situation (<see cref="GlowEffect.Text"/>; empty, none).</summary>
    public const string EffectPrefix = "@luz:";

    /// <summary>The frames per second the effects are timed for: the console counts frames, not seconds.</summary>
    public const string EffectFps = "@luz_fps";

    public const string Pulse = "cl_glow_survivor_health_bleed_pulse";
    public const string PulseAmount = "cl_glow_survivor_health_bleed_pulse_amount";
    public const string PulseSpeed = "cl_glow_survivor_health_bleed_pulse_speed";
    public const string IncludeBuffer = "cl_glow_survivor_health_include_buffer";

    public static readonly IReadOnlyList<GlowColor> Colors =
    [
        new("survivor", GlowGroup.Survivors, "Compañeros", "Cuando están detrás de una pared.", "cl_glow_survivor", false, 0.3, 0.4, 1.0),
        new("hurt", GlowGroup.Survivors, "Compañero caído", "Está en el suelo y necesita ayuda.", "cl_glow_survivor_hurt", false, 1.0, 0.4, 0.0),
        new("ability", GlowGroup.Survivors, "Compañero atrapado", "Lo tiene un Hunter, Smoker, Jockey o Charger.", "cl_glow_ability", true, 1.0, 0.0, 0.0),
        new("survivor_vomit", GlowGroup.Survivors, "Compañero con bilis", "Le vomitó un Boomer.", "cl_glow_survivor_vomit", false, 1.0, 0.4, 0.0),
        new("health_high", GlowGroup.Health, "Vida alta", "Supervivientes con mucha vida.", "cl_glow_survivor_health_high", true, 0.039, 0.69, 0.196),
        new("health_med", GlowGroup.Health, "Vida media", "Supervivientes con vida media.", "cl_glow_survivor_health_med", true, 0.59, 0.48, 0.032),
        new("health_low", GlowGroup.Health, "Vida baja", "Supervivientes con poca vida.", "cl_glow_survivor_health_low", true, 0.70, 0.25, 0.0),
        new("health_crit", GlowGroup.Health, "Vida crítica", "Supervivientes a punto de caer.", "cl_glow_survivor_health_crit", true, 0.63, 0.098, 0.098),
        new("ghost", GlowGroup.Infected, "Compañero fantasma", "Un infectado de tu equipo que aún no ha aparecido.", "cl_glow_ghost_infected", false, 0.3, 0.4, 1.0),
        new("infected", GlowGroup.Infected, "Compañero infectado", "Un infectado de tu equipo ya en juego.", "cl_glow_infected", false, 0.3, 0.4, 1.0),
        new("infected_vomit", GlowGroup.Infected, "Superviviente con bilis", "Un superviviente cubierto de bilis, visto por los infectados.", "cl_glow_infected_vomit", false, 0.79, 0.07, 0.72),
        new("witch_idle", GlowGroup.Infected, "Witch tranquila", "La Witch antes de enfadarse.", "cl_witch_glow_idle", false, 0.2, 0.4, 0.2),
        new("witch_angry", GlowGroup.Infected, "Witch enfadada", "La Witch cuando ataca.", "cl_witch_glow_angry", false, 1.0, 0.0, 0.0),
        new("item", GlowGroup.Items, "Objetos y armas cercanos", "Armas, botiquines, munición y objetos que puedes coger.", "cl_glow_item", false, 0.7, 0.7, 1.0),
        new("item_far", GlowGroup.Items, "Objetos y armas lejanos", "Los mismos objetos vistos desde lejos.", "cl_glow_item_far", false, 0.3, 0.4, 1.0),
        new("thirdstrike", GlowGroup.Items, "Objetos en blanco y negro", "Cuando estás a una caída de morir (pantalla en blanco y negro).", "cl_glow_thirdstrike_item", true, 1.0, 0.0, 0.0),
    ];

    private static readonly int[] RainbowColors = [0xFF0000, 0xFFFF00, 0x00FF00, 0x00FFFF, 0x0040FF, 0xFF00B4];

    /// <summary>Ready-made looks. Whoever needs help keeps a colour of alarm in all of them.</summary>
    public static readonly IReadOnlyList<GlowLook> Looks =
    [
        Look("game", "Como viene", "Los colores del juego.", [.. Colors.Select(c => (Rgb(c.R) << 16) | (Rgb(c.G) << 8) | Rgb(c.B))]),
        Look("vivid", "Más vivos", "Se notan de lejos.",
            [0x00FF5A, 0xFF8000, 0xFF0000, 0xB4FF00, 0x00FF00, 0xFFFF00, 0xFF8000, 0xFF0000, 0x40A0FF, 0x00C8FF, 0xFF30E0, 0x00FF80, 0xFF0000, 0x00E5FF, 0x0080FF, 0xFF0000]),
        Look("contrast", "Alto contraste", "Fáciles de distinguir.",
            [0xFFE600, 0xFF6A00, 0xFF0000, 0xFFFFFF, 0x00FFFF, 0xFFFF00, 0xFF8000, 0xFF0040, 0xFFFFFF, 0x00FFFF, 0xFF00FF, 0xFFFFFF, 0xFF0000, 0xFFE600, 0xFFFFFF, 0xFF0000]),
        Look("neon", "Neón", "Rosa, cian y violeta.",
            [0xFF3DAE, 0xFF7A00, 0xFF0033, 0xB4FF39, 0x39FF14, 0xFAFF00, 0xFF7A00, 0xFF1744, 0x7DF9FF, 0xB026FF, 0xFF3DAE, 0x39FF14, 0xFF0033, 0x00E5FF, 0xB026FF, 0xFF0033]),
        Look("rainbow", "Arcoíris", "Todo cambia de color.",
            [0xFF3DAE, 0xFFB400, 0xFF0000, 0xB4FF00, 0x00FF00, 0xFFFF00, 0xFF8000, 0xFF0000, 0x40A0FF, 0x00C8FF, 0xFF30E0, 0x00FF80, 0xFF0000, 0x00E5FF, 0x0080FF, 0xFF0000],
            moving: ["survivor", "survivor_vomit", "ghost", "infected", "witch_idle", "item", "item_far"],
            alarm: ["hurt", "ability", "health_crit", "witch_angry", "thirdstrike"]),
    ];

    private static readonly IReadOnlyList<CvarDef> AllCvars = BuildCvars();

    public override string Id => "glows";
    public override string Name => "Contornos";
    public override string Summary => "El color que rodea a tu equipo, a los infectados y a los objetos (glows).";
    public override IReadOnlyList<CvarDef> Cvars => AllCvars;

    private static List<CvarDef> BuildCvars()
    {
        var list = new List<CvarDef>();
        foreach (var c in Colors)
        {
            list.Add(Color(c.RName, Fmt(c.R)));
            list.Add(Color(c.GName, Fmt(c.G)));
            list.Add(Color(c.BName, Fmt(c.B)));
        }

        // Colour-blind twins (cl_colorblind 2). Game defaults taken from client.dll.
        list.AddRange(
        [
            Color("cl_glow_ability_colorblind_r", "0.3"), Color("cl_glow_ability_colorblind_g", "1.0"), Color("cl_glow_ability_colorblind_b", "1.0"),
            Color("cl_glow_survivor_health_high_colorblind_r", "0.047"), Color("cl_glow_survivor_health_high_colorblind_g", "0.694"), Color("cl_glow_survivor_health_high_colorblind_b", "0.392"),
            Color("cl_glow_survivor_health_med_colorblind_r", "0.694"), Color("cl_glow_survivor_health_med_colorblind_g", "0.573"), Color("cl_glow_survivor_health_med_colorblind_b", "0.098"),
            Color("cl_glow_survivor_health_low_colorblind_r", "0.047"), Color("cl_glow_survivor_health_low_colorblind_g", "0.807"), Color("cl_glow_survivor_health_low_colorblind_b", "0.807"),
            Color("cl_glow_survivor_health_crit_colorblind_r", "0.047"), Color("cl_glow_survivor_health_crit_colorblind_g", "0.807"), Color("cl_glow_survivor_health_crit_colorblind_b", "0.807"),
            Color("cl_glow_thirdstrike_item_colorblind_r", "0.3"), Color("cl_glow_thirdstrike_item_colorblind_g", "1.0"), Color("cl_glow_thirdstrike_item_colorblind_b", "1.0"),
        ]);
        list.Add(new CvarDef(Pulse, SettingKind.Toggle, 0, 1, "1"));
        list.Add(new CvarDef(PulseAmount, SettingKind.Fractional, 0, 1, "0.3", 2));
        list.Add(new CvarDef(PulseSpeed, SettingKind.Fractional, 1, 50, "10", 1));
        list.Add(new CvarDef(IncludeBuffer, SettingKind.Toggle, 0, 1, "1"));
        return list;
    }

    private static string Fmt(double v) => CfgSyntax.FormatNumber(v, 3);

    private static int Rgb(double channel) => (int)Math.Round(channel * 255);

    private static GlowLook Look(string id, string name, string detail, int[] colors, string[]? moving = null, string[]? alarm = null) =>
        new(id, name, detail, Colors.Select((c, i) => (c.Id, Color: colors[i])).ToDictionary(c => c.Id, c => c.Color),
            (moving ?? []).Select(m => (Id: m, Effect: GlowEffect.Rainbow(GlowPace.Normal, RainbowColors)))
                .Concat((alarm ?? []).Select(a => (Id: a, Effect: GlowEffect.Blink(GlowPace.Fast))))
                .ToDictionary(e => e.Id, e => e.Effect));

    public override bool Owns(CfgCommand command) => base.Owns(command) || GlowScript.Owns(command);

    public override ModuleReading Read(AutoexecDocument doc)
    {
        var reading = base.Read(doc);
        var (effects, fps) = GlowScript.Read(doc);
        if (effects.Count == 0)
        {
            return reading;
        }

        var values = new Dictionary<string, string>(reading.Values, StringComparer.OrdinalIgnoreCase)
        {
            [EffectFps] = CfgSyntax.FormatNumber(fps ?? GlowScript.DefaultFps, 0),
        };
        foreach (var (id, effect) in effects)
        {
            values[EffectPrefix + id] = effect.Text;
        }

        var written = doc.Commands().Where(GlowScript.Owns).Select(c => c.Line.Text.Trim()).Distinct();
        var issues = GlowScript.Write(effects, fps ?? GlowScript.DefaultFps, name => Value(reading.Values, name)).Distinct().SequenceEqual(written)
            ? reading.Issues
            : [.. reading.Issues, "Los contornos que parpadean se cambiaron a mano. Al guardar aquí se vuelven a escribir bien."];
        return new ModuleReading(values, issues);
    }

    public override IReadOnlyList<string> Validate(IReadOnlyDictionary<string, string> desired)
    {
        ArgumentNullException.ThrowIfNull(desired);
        var problems = base.Validate(desired.Where(d => !IsEffect(d.Key)).ToDictionary(d => d.Key, d => d.Value, StringComparer.OrdinalIgnoreCase)).ToList();
        foreach (var (key, value) in desired.Where(d => IsEffect(d.Key)))
        {
            var valid = key.Equals(EffectFps, StringComparison.OrdinalIgnoreCase)
                ? CfgSyntax.TryParseNumber(value, out var fps) && fps is >= GlowScript.LeastFps and <= GlowScript.MostFps
                : Colors.Any(c => c.Id == key[EffectPrefix.Length..]) && (value.Length == 0 || GlowEffect.Parse(value) is not null);
            if (!valid)
            {
                problems.Add($"«{key} {value}» no es un efecto que EITOX sepa poner.");
            }
        }

        return problems;
    }

    public override void Apply(AutoexecDocument doc, IReadOnlyDictionary<string, string> desired)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(desired);
        base.Apply(doc, desired);
        var (effects, fps) = GlowScript.Read(doc);
        foreach (var (key, value) in desired.Where(d => d.Key.StartsWith(EffectPrefix, StringComparison.OrdinalIgnoreCase)))
        {
            if (GlowEffect.Parse(value) is { } effect)
            {
                effects[key[EffectPrefix.Length..]] = effect;
            }
            else
            {
                effects.Remove(key[EffectPrefix.Length..]);
            }
        }

        fps = desired.TryGetValue(EffectFps, out var asked) ? (int)double.Parse(asked, System.Globalization.CultureInfo.InvariantCulture) : fps ?? GlowScript.DefaultFps;
        var values = base.Read(doc).Values;
        var script = GlowScript.Write(effects, fps.Value, name => Value(values, name));
        if (script.SequenceEqual(doc.Commands().Where(GlowScript.Owns).Select(c => c.Line.Text)))
        {
            return;
        }

        doc.RemoveLines(GlowScript.Owns);
        script.ForEach(line => doc.AppendToBlock(Id, line));
    }

    private static bool IsEffect(string key) =>
        key.StartsWith(EffectPrefix, StringComparison.OrdinalIgnoreCase) || key.Equals(EffectFps, StringComparison.OrdinalIgnoreCase);

    /// <summary>What a variable is worth with these values: theirs or the one the game brings.</summary>
    private string Value(IReadOnlyDictionary<string, string> values, string name) =>
        values.TryGetValue(name, out var value) ? value : FindCvar(name) is { } def ? def.Format(def.DefaultNumber) : string.Empty;
}

public sealed class CrosshairModule : AutoexecModule
{
    private static readonly IReadOnlyList<CvarDef> AllCvars =
    [
        new("crosshair", SettingKind.Toggle, 0, 1, "1", Archived: true),
        new("cl_crosshair_red", SettingKind.Whole, 0, 255, "138", Archived: true),
        new("cl_crosshair_green", SettingKind.Whole, 0, 255, "182", Archived: true),
        new("cl_crosshair_blue", SettingKind.Whole, 0, 255, "220", Archived: true),
        new("cl_crosshair_alpha", SettingKind.Whole, 0, 255, "255", Archived: true),
        new("cl_crosshair_thickness", SettingKind.Fractional, 0.5, 5, "2", 1, Archived: true),
        new("cl_crosshair_dynamic", SettingKind.Toggle, 0, 1, "1", Archived: true),
    ];

    public override string Id => "crosshair";
    public override string Name => "Mira del juego";
    public override string Summary => "Su color, su grosor y si se abre al disparar (crosshair).";
    public override IReadOnlyList<CvarDef> Cvars => AllCvars;
}

/// <summary>A ready-made network/interpolation setting explained in plain words.</summary>
public sealed record LerpPreset(string Id, string Name, string Tagline, string Explanation, IReadOnlyDictionary<string, string> Values);

public sealed class LerpModule : AutoexecModule
{
    public const string Interp = "cl_interp";
    public const string Ratio = "cl_interp_ratio";
    public const string UpdateRate = "cl_updaterate";
    public const string CmdRate = "cl_cmdrate";
    public const string Rate = "rate";

    private static readonly IReadOnlyList<CvarDef> AllCvars =
    [
        new(Interp, SettingKind.Fractional, 0, 0.5, "0.1", 4, Archived: true),
        new(Ratio, SettingKind.Whole, 1, 5, "2", Archived: true),
        new(UpdateRate, SettingKind.Whole, 10, 100, "20", Archived: true),
        new(CmdRate, SettingKind.Whole, 10, 100, "30", Archived: true),
        new(Rate, SettingKind.Whole, 10000, 100000, "10000", Archived: true),
    ];

    // cl_interp 0 lets cl_interp_ratio / cl_updaterate decide, so the buffer adapts to each server's tick rate.
    // Rates of 100 are clamped by every server to its own maximum (sv_maxupdaterate / sv_maxcmdrate / sv_maxrate).
    public static readonly IReadOnlyList<LerpPreset> Presets =
    [
        new("fast", "Respuesta rápida", "Competitivo",
            "Lo que ves va casi al momento. Si tu internet falla, verás tirones.",
            Values("0", "1", "100", "100", "100000")),
        new("balanced", "Equilibrado", "Recomendado",
            "Responde bien y se mueve estable. Va bien para casi todos.",
            Values("0", "2", "100", "100", "100000")),
        new("smooth", "Suave", "Visual",
            "Todo se mueve muy suave, con un poco más de retraso.",
            Values("0.1", "2", "100", "100", "100000")),
    ];

    public override string Id => "lerp";
    public override string Name => "En línea";
    public override string Summary => "Que los demás se muevan bien cuando juegas con gente (lerp).";
    public override IReadOnlyList<CvarDef> Cvars => AllCvars;

    /// <summary>Interpolation delay the engine uses on a server sending <paramref name="serverTick"/> updates per second.</summary>
    public static double EffectiveLerpMs(double interp, double ratio, double updateRate, double serverTick)
    {
        var rate = Math.Max(1, Math.Min(updateRate, serverTick));
        return Math.Max(interp, ratio / rate) * 1000;
    }

    /// <summary>The preset these values match, or null («Personalizado»).</summary>
    public static LerpPreset? Match(IReadOnlyDictionary<string, string> values) =>
        Presets.FirstOrDefault(p => p.Values.All(kv => values.TryGetValue(kv.Key, out var v) && Same(v, kv.Value)));

    private static bool Same(string a, string b) =>
        CfgSyntax.TryParseNumber(a, out var x) && CfgSyntax.TryParseNumber(b, out var y) ? Math.Abs(x - y) < 1e-6 : a == b;

    private static Dictionary<string, string> Values(string interp, string ratio, string update, string cmd, string rate) => new(StringComparer.OrdinalIgnoreCase)
    {
        [Interp] = interp,
        [Ratio] = ratio,
        [UpdateRate] = update,
        [CmdRate] = cmd,
        [Rate] = rate,
    };
}

public sealed class FpsModule : AutoexecModule
{
    private static readonly IReadOnlyList<CvarDef> AllCvars =
    [
        new("fps_max", SettingKind.Whole, 0, 1000, "300"),
        new("cl_showfps", SettingKind.Whole, 0, 2, "0"),
    ];

    public override string Id => "fps";
    public override string Name => "Fluidez";
    public override string Summary => "Cuántas imágenes por segundo hace el juego (FPS).";
    public override IReadOnlyList<CvarDef> Cvars => AllCvars;
}

public sealed class ImageModule : AutoexecModule
{
    private static readonly IReadOnlyList<CvarDef> AllCvars =
    [
        new("mat_monitorgamma", SettingKind.Fractional, 1.6, 2.6, "2.2", 2, Archived: true),
        new("fov_desired", SettingKind.Whole, 75, 120, "90", Archived: true),
        new("cl_viewmodelfovsurvivor", SettingKind.Whole, 45, 90, "51", Archived: true),
    ];

    public override string Id => "image";
    public override string Name => "Vista";
    public override string Summary => "Cuánto ves a los lados, el brillo y el arma (FOV).";
    public override IReadOnlyList<CvarDef> Cvars => AllCvars;
}

public sealed class AudioModule : AutoexecModule
{
    private static readonly IReadOnlyList<CvarDef> AllCvars =
    [
        new("volume", SettingKind.Fractional, 0, 1, "1.0", 2, Archived: true),
        new("snd_musicvolume", SettingKind.Fractional, 0, 1, "1.0", 2, Archived: true),
        new("voice_enable", SettingKind.Toggle, 0, 1, "1", Archived: true),
        new("voice_scale", SettingKind.Fractional, 0, 1, "0.7", 2, Archived: true),
    ];

    public override string Id => "audio";
    public override string Name => "Sonido";
    public override string Summary => "El volumen, la música y las voces.";
    public override IReadOnlyList<CvarDef> Cvars => AllCvars;
}

/// <summary>
/// Mouse input and null movement. Null movement is the widely used alias script: when two opposite movement keys are
/// held, the last one pressed wins instead of both cancelling out; releasing it resumes the other direction.
/// </summary>
public sealed class ControlsModule : AutoexecModule
{
    public const string NullMovement = "@null_movement";
    private const string NormalMarker = "// EITOX: movimiento normal";

    private static readonly IReadOnlyList<CvarDef> AllCvars =
    [
        new("m_rawinput", SettingKind.Toggle, 0, 1, "0", Archived: true),
        new("sensitivity", SettingKind.Fractional, 0.1, 20, "3", 2, Archived: true),
    ];

    /// <summary>(alias used by the script, normal command, default key).</summary>
    public static readonly IReadOnlyList<(string Alias, string Normal, string Key)> Directions =
    [
        ("+mfwd", "+forward", "w"),
        ("+mback", "+back", "s"),
        ("+mleft", "+moveleft", "a"),
        ("+mright", "+moveright", "d"),
    ];

    /// <summary>The script, exactly as the community version (and the user's own autoexec) writes it.</summary>
    public static readonly IReadOnlyList<(string Name, string Body)> ScriptAliases =
    [
        ("+mfwd", "-back; +forward; alias checkfwd +forward"),
        ("+mback", "-forward; +back; alias checkback +back"),
        ("+mleft", "-moveright; +moveleft; alias checkleft +moveleft"),
        ("+mright", "-moveleft; +moveright; alias checkright +moveright"),
        ("-mfwd", "-forward; checkback; alias checkfwd none"),
        ("-mback", "-back; checkfwd; alias checkback none"),
        ("-mleft", "-moveleft; checkright; alias checkleft none"),
        ("-mright", "-moveright; checkleft; alias checkright none"),
        ("checkfwd", "none"),
        ("checkback", "none"),
        ("checkleft", "none"),
        ("checkright", "none"),
        ("none", string.Empty),
    ];

    private static readonly HashSet<string> ScriptNames = ScriptAliases.Select(a => a.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public override string Id => "controls";
    public override string Name => "Ratón";
    public override string Summary => "Qué tan rápido giras y cómo te mueves.";
    public override IReadOnlyList<CvarDef> Cvars => AllCvars;

    public override bool Owns(CfgCommand command)
    {
        if (base.Owns(command))
        {
            return true;
        }

        if (command.AliasName is { } alias)
        {
            return ScriptNames.Contains(alias);
        }

        return command.BindCommand is { } bound && Directions.Any(d => d.Alias.Equals(bound.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Keys bound to each direction of the script (W/S/A/D by default).</summary>
    public static IReadOnlyDictionary<string, string> MovementKeys(AutoexecDocument doc)
    {
        var keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (alias, normal, key) in Directions)
        {
            var found = doc.Commands().Where(c => c.BindKey is not null && c.BindCommand is { } b && (b.Equals(alias, StringComparison.OrdinalIgnoreCase) || b.Equals(normal, StringComparison.OrdinalIgnoreCase)))
                .Select(c => c.BindKey!).LastOrDefault();
            keys[alias] = found ?? key;
        }

        return keys;
    }

    public static bool IsNullMovementActive(AutoexecDocument doc)
    {
        var aliases = doc.Commands().Select(c => c.AliasName).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        return ScriptNames.All(aliases.Contains)
            && Directions.All(d => doc.Commands().Any(c => c.BindCommand is { } b && b.Trim().Equals(d.Alias, StringComparison.OrdinalIgnoreCase)
                                                          && doc.GetEffectiveBind(c.BindKey!) is { } eff && eff.Trim().Equals(d.Alias, StringComparison.OrdinalIgnoreCase)));
    }

    public override ModuleReading Read(AutoexecDocument doc)
    {
        var reading = base.Read(doc);
        var values = new Dictionary<string, string>(reading.Values, StringComparer.OrdinalIgnoreCase);
        var issues = reading.Issues.ToList();
        var anyScript = doc.Commands().Any(c => c.AliasName is { } a && ScriptNames.Contains(a));
        if (IsNullMovementActive(doc))
        {
            values[NullMovement] = "1";
        }
        else if (anyScript)
        {
            values[NullMovement] = "0";
            if (Directions.Any(d => doc.Commands().Any(c => c.BindCommand is { } b && b.Trim().Equals(d.Alias, StringComparison.OrdinalIgnoreCase))))
            {
                issues.Add("El script de null movement está incompleto: alguna tecla o alias no coincide. Actívalo de nuevo para repararlo.");
            }
        }

        return new ModuleReading(values, issues);
    }

    public override IReadOnlyList<string> Validate(IReadOnlyDictionary<string, string> desired)
    {
        var rest = desired.Where(kv => kv.Key != NullMovement).ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
        var problems = base.Validate(rest).ToList();
        if (desired.TryGetValue(NullMovement, out var nm) && nm is not ("0" or "1"))
        {
            problems.Add("Null movement solo admite activado o desactivado.");
        }

        return problems;
    }

    public override void Apply(AutoexecDocument doc, IReadOnlyDictionary<string, string> desired)
    {
        base.Apply(doc, desired);
        if (!desired.TryGetValue(NullMovement, out var nm))
        {
            return;
        }

        var keys = MovementKeys(doc);
        if (nm == "1")
        {
            var defined = doc.AliasNames();
            foreach (var (name, body) in ScriptAliases.Where(a => !defined.Contains(a.Name)))
            {
                doc.AppendToBlock(Id, $"alias {CfgSyntax.Quote(name)} {CfgSyntax.Quote(body)}");
            }

            foreach (var (alias, _, _) in Directions)
            {
                doc.SetBind(Id, keys[alias], alias);
            }

            doc.RemoveFromBlock(Id, l => l.Text.Contains(NormalMarker, StringComparison.Ordinal));
        }
        else if (Read(doc).Values.ContainsKey(NullMovement))
        {
            // config.cfg keeps the keys bound to the script; without its aliases they would do nothing.
            foreach (var (alias, normal, _) in Directions)
            {
                doc.SetBind(Id, keys[alias], normal);
            }
        }
    }

    public override void OnDisabled(AutoexecDocument doc, AutoexecDocument before)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(before);
        if (!IsNullMovementActive(before))
        {
            return;
        }

        // The game remembers W→+mfwd in config.cfg: put the normal movement back so the keys keep working.
        var keys = MovementKeys(before);
        foreach (var (alias, normal, _) in Directions)
        {
            doc.AppendToBlock(Id, $"bind {CfgSyntax.Quote(keys[alias])} {CfgSyntax.Quote(normal)} {NormalMarker}");
        }
    }

    public override void OnEnabled(AutoexecDocument doc) =>
        doc.RemoveFromBlock(Id, l => l.Text.Contains(NormalMarker, StringComparison.Ordinal));
}

/// <summary>One bind as the builder shows it.</summary>
public enum BindAction
{
    TeamMessage,
    AllMessage,
    ThirdPerson,
    Command,
}

public sealed record BindEntry(string Key, BindAction Action, string Text)
{
    public string Command => Action switch
    {
        BindAction.TeamMessage => "say_team " + Text,
        BindAction.AllMessage => "say " + Text,
        BindAction.ThirdPerson => "thirdpersonshoulder",
        _ => Text,
    };

    public static BindEntry FromCommand(string key, string command)
    {
        var c = command.Trim();
        if (c.StartsWith("say_team ", StringComparison.OrdinalIgnoreCase))
        {
            return new BindEntry(key, BindAction.TeamMessage, c[9..].Trim());
        }

        if (c.StartsWith("say ", StringComparison.OrdinalIgnoreCase))
        {
            return new BindEntry(key, BindAction.AllMessage, c[4..].Trim());
        }

        return c.Equals("thirdpersonshoulder", StringComparison.OrdinalIgnoreCase)
            ? new BindEntry(key, BindAction.ThirdPerson, string.Empty)
            : new BindEntry(key, BindAction.Command, c);
    }
}

/// <summary>Every «bind» not claimed by another module. Settings are «bind:&lt;key&gt;» → command.</summary>
public sealed class BindsModule : AutoexecModule
{
    public const string Prefix = "bind:";

    public override string Id => "binds";
    public override string Name => "Frases";
    public override string Summary => "Cosas que decir o hacer con una sola tecla (binds).";

    public override bool Owns(CfgCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return command.Line.Block == AutoexecDocument.EitoxPrefix + Id || command.Name == "bind";
    }

    public override ModuleReading Read(AutoexecDocument doc)
    {
        ArgumentNullException.ThrowIfNull(doc);
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var issues = new List<string>();
        var controls = new ControlsModule();
        foreach (var key in doc.Commands().Select(c => c.BindKey).OfType<string>().Distinct())
        {
            var all = doc.FindBind(key);
            var last = all[^1];
            if (controls.Owns(last))
            {
                continue;
            }

            if (doc.GetEffectiveBind(key) is { } command)
            {
                values[Prefix + key] = command;
            }

            var different = doc.FindBind(key).Select(c => c.BindCommand).Distinct().Count();
            if (different > 1)
            {
                issues.Add($"La tecla {SourceKeys.Display(key)} se asigna {doc.FindBind(key).Count} veces en el archivo; cuenta la última.");
            }

            if (!SourceKeys.IsValid(key))
            {
                issues.Add($"«{key}» no es un nombre de tecla que reconozca el juego.");
            }
        }

        return new ModuleReading(values, issues);
    }

    public override IReadOnlyList<string> Validate(IReadOnlyDictionary<string, string> desired)
    {
        ArgumentNullException.ThrowIfNull(desired);
        var problems = new List<string>();
        foreach (var (k, command) in desired)
        {
            var key = k.StartsWith(Prefix, StringComparison.Ordinal) ? k[Prefix.Length..] : k;
            if (!SourceKeys.IsValid(key))
            {
                problems.Add($"«{key}» no es una tecla válida.");
            }

            if (string.IsNullOrWhiteSpace(command) || !CfgSyntax.IsSafeQuotedText(command))
            {
                problems.Add($"El bind de {SourceKeys.Display(key)} está vacío o contiene comillas o saltos de línea.");
            }
            else if (BindEntry.FromCommand(key, command) is { Action: BindAction.TeamMessage or BindAction.AllMessage } msg && msg.Text.Contains(';', StringComparison.Ordinal))
            {
                problems.Add($"El mensaje de {SourceKeys.Display(key)} no puede llevar «;» (el juego lo ejecutaría como otro comando).");
            }
        }

        return problems;
    }

    public override void Apply(AutoexecDocument doc, IReadOnlyDictionary<string, string> desired)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(desired);
        var current = Read(doc).Values;
        foreach (var gone in current.Keys.Where(k => !desired.ContainsKey(k)).ToList())
        {
            doc.RemoveBind(gone[Prefix.Length..]);
        }

        foreach (var (k, command) in desired)
        {
            if (!current.TryGetValue(k, out var now) || now != command)
            {
                doc.SetBind(Id, k[Prefix.Length..], command);
            }
        }
    }

    /// <summary>
    /// The game writes every key in config.cfg when it closes, so one taken out of the autoexec would keep doing the same. It is
    /// freed here («unbind», with what it did as a comment) while the game remembers exactly that. Once it forgets, or the player
    /// gives the key another use in the game's menu, the line goes: the key is theirs again.
    /// </summary>
    /// <param name="before">The keys the file had until now.</param>
    /// <param name="gameKeys">What config.cfg says of each key.</param>
    public void Release(AutoexecDocument doc, IReadOnlyDictionary<string, string> before, IReadOnlyDictionary<string, string> gameKeys)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(gameKeys);
        var freed = doc.Commands().Where(IsRelease).ToDictionary(c => c.Statement.Tokens[1].Value.ToLowerInvariant(), Did, StringComparer.OrdinalIgnoreCase);
        doc.RemoveLines(IsRelease);
        foreach (var (key, command) in before.Select(b => (KeyOf(b.Key), b.Value)).Where(b => !freed.ContainsKey(b.Item1)))
        {
            freed[key] = command;
        }

        foreach (var (key, command) in freed.Where(f => doc.GetEffectiveBind(f.Key) is null && gameKeys.TryGetValue(f.Key, out var now) && now == f.Value))
        {
            doc.AppendToBlock(Id, $"unbind {CfgSyntax.Quote(key)} // {command}");
        }

        bool IsRelease(CfgCommand c) => c.Name == "unbind" && c.Line.Block == AutoexecDocument.EitoxPrefix + Id && c.Statement.Tokens.Count == 2;

        static string Did(CfgCommand c) => c.Line.CommentStart < 0 ? string.Empty : c.Line.Text[(c.Line.CommentStart + 2)..].Trim();
    }

    public static string KeyOf(string setting) => setting.StartsWith(Prefix, StringComparison.Ordinal) ? setting[Prefix.Length..] : setting;
}
