using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure.Scenes;
using ModLoader.Config.Autoexec;
using ModLoader.Core;

namespace ModLoader.App.ViewModels;

public sealed record GlowTab(GlowGroup Group, string Title, string Explanation);

/// <summary>A colour of the palette inside the rainbow, with its turn.</summary>
public sealed partial class RainbowStep(Swatch swatch) : ObservableObject
{
    public Swatch Swatch { get; } = swatch;

    /// <summary>«1», «2»…; empty when the rainbow does not go through it.</summary>
    [ObservableProperty]
    private string _turn = string.Empty;
}

/// <summary>One situation with its contour: its colour and, if it moves, how.</summary>
public sealed partial class GlowItem : ColorChoice
{
    private static readonly int[] FirstRainbow = [0xFF0000, 0xFFFF00, 0x00FF00, 0x00FFFF, 0x0040FF, 0xFF00FF];
    private readonly Action _changed;

    public GlowItem(GlowColor def, Action changed)
        : base(Of(def.R, def.G, def.B), Swatch.NoContour, changed)
    {
        _changed = changed;
        Def = def;
        Other = new ColorChoice(0, Swatch.GoesOff, changed);
        Steps = [.. Other.Palette.Select(s => new RainbowStep(s))];
        _rainbow = FirstRainbow;
    }

    public GlowColor Def { get; }
    public string Label => Lang.T(Def.Label);
    public string Detail => Lang.T(Def.Detail);

    /// <summary>What it does: null, nothing; it stays with its colour.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Effect), nameof(Moves), nameof(IsBlinking), nameof(IsRainbow), nameof(ShowsColor))]
    private GlowMotion? _motion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Effect))]
    private GlowPace _pace = GlowPace.Normal;

    /// <summary>The colour the blink goes to.</summary>
    public ColorChoice Other { get; }

    /// <summary>The colours the rainbow can go through.</summary>
    public IReadOnlyList<RainbowStep> Steps { get; }

    private IReadOnlyList<int> _rainbow;

    public bool Moves => Motion is not null;
    public bool IsBlinking => Motion == GlowMotion.Blink;
    public bool IsRainbow => Motion == GlowMotion.Rainbow;

    /// <summary>In a rainbow its own colour is not seen, except where the server does not let it move.</summary>
    public bool ShowsColor => !IsRainbow;

    public GlowEffect? Effect => Motion switch
    {
        GlowMotion.Blink => GlowEffect.Blink(Pace, Other.Rgb),
        GlowMotion.Rainbow => GlowEffect.Rainbow(Pace, _rainbow),
        _ => null,
    };

    public void SetEffect(GlowEffect? effect)
    {
        if (effect is not null)
        {
            Pace = effect.Pace;
            if (effect.Motion == GlowMotion.Blink)
            {
                Other.Rgb = effect.Colors[0];
            }
            else
            {
                _rainbow = effect.Colors;
            }
        }

        Motion = effect?.Motion;
        Number();
    }

    partial void OnMotionChanged(GlowMotion? value)
    {
        Number();
        _changed();
    }

    partial void OnPaceChanged(GlowPace value) => _changed();

    /// <summary>Puts a colour at the end of the rainbow, or takes it out: always from two to eight.</summary>
    [RelayCommand]
    private void Toggle(RainbowStep step)
    {
        var next = _rainbow.Contains(step.Swatch.Rgb) ? _rainbow.Where(c => c != step.Swatch.Rgb).ToList() : [.. _rainbow, step.Swatch.Rgb];
        if (next.Count is >= 2 and <= GlowEffect.MostColors)
        {
            _rainbow = next;
            Number();
            _changed();
        }
    }

    private void Number()
    {
        foreach (var step in Steps)
        {
            var at = _rainbow.ToList().IndexOf(step.Swatch.Rgb);
            step.Turn = at < 0 ? string.Empty : $"{at + 1}";
        }
    }

    public static int Of(double r, double g, double b) => (Channel(r) << 16) | (Channel(g) << 8) | Channel(b);

    private static int Channel(double v) => (int)Math.Round(Math.Clamp(v, 0, 1) * 255);
}

/// <summary>
/// «Contornos»: the figures of a group with their contour, live, and what can be done with the chosen one. The controls are the
/// same in both views: there is nothing here that a new player cannot see before saving.
/// </summary>
public sealed partial class GlowsToolModule : AutoexecToolModule
{
    private static readonly int[] UsualFps = [60, 75, 120, 144, 165, 240, 300];
    private readonly GlowCast _stage = new();
    private readonly SettingField[] _pulse;

    public GlowsToolModule(ToolsViewModel page, GlowsModule module)
        : base(page, module, "contornos")
    {
        Items = [.. GlowsModule.Colors.Select(c => new GlowItem(c, Changed))];
        PulseEnabled = new SettingField(module.FindCvar(GlowsModule.Pulse)!, Lang.T("Late cuando se desangra"), Lang.T("El juego lo trae así."), Changed);
        PulseAmount = new SettingField(module.FindCvar(GlowsModule.PulseAmount)!, Lang.T("Fuerza del latido"), Lang.T("Cuánto se apaga en cada latido."), Changed, 0.05, Percent);
        PulseSpeed = new SettingField(module.FindCvar(GlowsModule.PulseSpeed)!, Lang.T("Velocidad del latido"), Lang.T("Más alto, más rápido."), Changed, 1, v => $"{v:0}");
        IncludeBuffer = new SettingField(module.FindCvar(GlowsModule.IncludeBuffer)!, Lang.T("Contar pastillas y adrenalina"), Lang.T("El color tiene en cuenta esa vida extra."), Changed);
        _pulse = [PulseEnabled, PulseAmount, PulseSpeed, IncludeBuffer];
        _selectedTab = Tabs[0];
        _selected = Items[0];
        Looks = new EasyQuestion(Lang.T("Elige un estilo, o toca una figura y dale el suyo"),
            [.. GlowsModule.Looks.Select(look => new EasyOption(Lang.T(look.Name), Lang.T(look.Detail), () => Wears(look), () => Wear(look)))]);
        Motion = new EasyQuestion(Lang.T("¿Qué hace?"), Does(Lang.T("Fijo"), Lang.T("Siempre igual"), null), Does(Lang.T("Parpadea"), Lang.T("Cambia entre dos colores"), GlowMotion.Blink), Does(Lang.T("Arcoíris"), Lang.T("Pasa por varios colores"), GlowMotion.Rainbow));
        Pace = new EasyQuestion(Lang.T("¿Qué tan rápido?"), Goes(Lang.T("Lento"), GlowPace.Slow), Goes(Lang.T("Normal"), GlowPace.Normal), Goes(Lang.T("Rápido"), GlowPace.Fast)) { Applies = () => Selected.Moves };
        FpsAnswer = new EasyQuestion(Lang.T("¿A cuántos FPS te va el juego?"),
            [.. UsualFps.Select(fps => new EasyOption($"{fps}", string.Empty, () => Fps == fps, () => Fps = fps))])
        {
            Help = Lang.T("El juego cuenta imágenes, no segundos: así el ritmo sale como lo ves aquí. Con pocos FPS va más lento, para no cansar ni dañar la vista."),
            Applies = () => Items.Any(i => i.Moves),
            Value = () => $"{Fps}",
        };
        Questions = [Looks, Motion, Pace, FpsAnswer];
    }

    public override ISceneGuest Guest => _stage;
    public IReadOnlyList<GlowItem> Items { get; }
    public EasyQuestion Looks { get; }
    public EasyQuestion Motion { get; }
    public EasyQuestion Pace { get; }
    public EasyQuestion FpsAnswer { get; }

    public IReadOnlyList<GlowTab> Tabs { get; } =
    [
        new(GlowGroup.Survivors, Lang.T("Tu equipo"), Lang.T("Cuando juegas como superviviente.")),
        new(GlowGroup.Health, Lang.T("Vida"), Lang.T("Como infectado, el color te dice cuánta vida les queda.")),
        new(GlowGroup.Infected, Lang.T("Infectados"), Lang.T("Tu equipo cuando eres infectado, y la Witch.")),
        new(GlowGroup.Items, Lang.T("Objetos"), Lang.T("Las armas y los objetos comparten color.")),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibleItems), nameof(IsHealthTab), nameof(Chosen))]
    private GlowTab _selectedTab;

    /// <summary>The figure being changed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Chosen))]
    private GlowItem _selected;

    /// <summary>The same for the list of figures, which has none for a moment when it changes of group.</summary>
    public GlowItem? Chosen
    {
        get => Selected;
        set => Selected = value ?? Selected;
    }

    /// <summary>Frames per second the movement is timed for.</summary>
    [ObservableProperty]
    private int _fps;

    /// <summary>Also write the colour-blind twins (used with the game's colour-blind mode), so the colours are the same in both modes.</summary>
    [ObservableProperty]
    private bool _sameInColorblind = true;

    public IReadOnlyList<GlowItem> VisibleItems => [.. Items.Where(c => c.Def.Group == SelectedTab.Group)];
    public bool IsHealthTab => SelectedTab.Group == GlowGroup.Health;
    public SettingField PulseEnabled { get; }
    public SettingField PulseAmount { get; }
    public SettingField PulseSpeed { get; }
    public SettingField IncludeBuffer { get; }

    partial void OnSelectedTabChanged(GlowTab value) => Selected = VisibleItems[0];

    partial void OnSelectedChanged(GlowItem value)
    {
        ShowStage();
        RefreshQuestions();
    }

    partial void OnFpsChanged(int value) => Changed();

    partial void OnSameInColorblindChanged(bool value) => Changed();

    private EasyOption Does(string label, string detail, GlowMotion? motion) => new(label, detail, () => Selected.Motion == motion, () => Selected.Motion = motion);

    private EasyOption Goes(string label, GlowPace pace) => new(label, string.Empty, () => Selected.Pace == pace, () => Selected.Pace = pace);

    private bool Wears(GlowLook look) => Items.All(i => i.Rgb == look.Colors[i.Def.Id] && Equals(i.Effect, look.Effects.GetValueOrDefault(i.Def.Id)));

    private void Wear(GlowLook look) => AsOne(() =>
    {
        foreach (var item in Items)
        {
            item.Rgb = look.Colors[item.Def.Id];
            item.SetEffect(look.Effects.GetValueOrDefault(item.Def.Id));
        }
    });

    /// <summary>The whole group like the chosen one.</summary>
    [RelayCommand]
    private void Spread() => AsOne(() =>
    {
        foreach (var item in VisibleItems.Where(i => i != Selected))
        {
            item.Rgb = Selected.Rgb;
            item.SetEffect(Selected.Effect);
        }
    });

    /// <summary>The chosen one as the game brings it.</summary>
    [RelayCommand]
    private void ResetOne() => AsOne(() =>
    {
        Selected.Rgb = GlowItem.Of(Selected.Def.R, Selected.Def.G, Selected.Def.B);
        Selected.SetEffect(null);
    });

    private void ShowStage() =>
        _stage.Show([.. VisibleItems.Select(item => new GlowActor(item.Def.Id, t => (item.Effect?.ColorAt(item.Rgb, t, Fps) ?? item.Rgb, Strength(item, t))))], VisibleItems.ToList().IndexOf(Selected));

    /// <summary>The beat of the game for those who bleed (approximate rhythm).</summary>
    private double Strength(GlowItem item, double t) => item.Def.Id != "health_crit" || !PulseEnabled.IsOn ? 1
        : 1 - (PulseAmount.Value * (Math.Sin(t * Math.Max(0.2, PulseSpeed.Value / 10) * Math.PI * 2) + 1) / 2);

    protected override void OnDraftChanged() => _stage.Refresh();

    protected override void Fill(IReadOnlyDictionary<string, string> values)
    {
        foreach (var item in Items)
        {
            double Get(string name, double own) => values.TryGetValue(name, out var raw) && CfgSyntax.TryParseNumber(raw, out var v) ? v : own;
            item.Rgb = GlowItem.Of(Get(item.Def.RName, item.Def.R), Get(item.Def.GName, item.Def.G), Get(item.Def.BName, item.Def.B));
            item.SetEffect(GlowEffect.Parse(values.GetValueOrDefault(GlowsModule.EffectPrefix + item.Def.Id)));
        }

        foreach (var field in _pulse)
        {
            field.Set(values);
        }

        Fps = values.TryGetValue(GlowsModule.EffectFps, out var fps) && CfgSyntax.TryParseNumber(fps, out var f) ? (int)f : Page.LikelyFps;
        ShowStage();
    }

    protected override Dictionary<string, string> Draft()
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Items)
        {
            WriteColor(d, item);
            d[GlowsModule.EffectPrefix + item.Def.Id] = item.Effect?.Text ?? string.Empty;
        }

        foreach (var f in _pulse)
        {
            d[f.Name] = f.Text;
        }

        d[GlowsModule.EffectFps] = $"{Fps}";
        return d;
    }

    private void WriteColor(Dictionary<string, string> d, GlowItem item)
    {
        foreach (var name in item.Def.CvarNames(SameInColorblind))
        {
            d[name] = CfgSyntax.FormatNumber(((item.Rgb >> (name[^1] switch { 'r' => 16, 'g' => 8, _ => 0 })) & 0xFF) / 255.0, 3);
        }
    }

    /// <summary>
    /// Only what the player changed. Colours go through 8-bit pickers, so writing an untouched colour back would round values such
    /// as 0.25 to 0.251: untouched colours are left exactly as the file has them.
    /// </summary>
    public override IReadOnlyDictionary<string, string> Desired()
    {
        var desired = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Items.Where(HasNewColor))
        {
            WriteColor(desired, item);
        }

        var moved = Items.Where(HasNewEffect).ToList();
        foreach (var item in moved)
        {
            desired[GlowsModule.EffectPrefix + item.Def.Id] = item.Effect?.Text ?? string.Empty;
        }

        if (moved.Count > 0 || HasNewFps)
        {
            desired[GlowsModule.EffectFps] = $"{Fps}";
        }

        foreach (var f in _pulse.Where(f => f.Text != Effective(f.Name)))
        {
            desired[f.Name] = f.Text;
        }

        return desired;
    }

    protected override bool ComputePending() => Items.Any(i => HasNewColor(i) || HasNewEffect(i)) || HasNewFps || _pulse.Any(f => f.Text != Effective(f.Name));

    protected override bool ComputeUntouched() => Wears(GlowsModule.Looks[0]) && _pulse.All(f => f.Text == GameDefault(f.Name));

    private bool HasNewColor(GlowItem item) => item.Rgb != GlowItem.Of(Number(item.Def.RName), Number(item.Def.GName), Number(item.Def.BName));

    private bool HasNewEffect(GlowItem item) => (item.Effect?.Text ?? string.Empty) != Current.GetValueOrDefault(GlowsModule.EffectPrefix + item.Def.Id, string.Empty);

    private bool HasNewFps => Items.Any(i => i.Moves) && Current.TryGetValue(GlowsModule.EffectFps, out var fps) && fps != $"{Fps}";

    private double Number(string name) => CfgSyntax.TryParseNumber(Effective(name), out var v) ? v : 0;
}
