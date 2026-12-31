using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.App.Infrastructure.Scenes;
using ModLoader.Config;
using ModLoader.Config.Autoexec;
using ModLoader.Core;

namespace ModLoader.App.ViewModels;

public enum ToolTone
{
    Dim,
    Ok,
    Warn,
    Pending,
    Off,
}

/// <summary>
/// One theme of «Autoexec». Its controls edit a draft (the preview follows it at once) and nothing reaches the game until the
/// page saves. The easy view shows <see cref="Questions"/>; «Todas las opciones», every control. Both move the same draft.
/// </summary>
public abstract partial class ToolModuleViewModel : ObservableObject
{
    private bool _isOn;

    /// <param name="title">What it is, in a word or two: «Mira».</param>
    /// <param name="sprite">Its icon in Assets/Pixel/temas.</param>
    protected ToolModuleViewModel(ToolsViewModel page, string title, string sprite)
    {
        Page = page;
        Title = title;
        Sprite = "temas/" + sprite;
    }

    protected ToolsViewModel Page { get; }

    public string Title { get; }
    public string Sprite { get; }
    public abstract string Id { get; }

    public abstract string Summary { get; }

    /// <summary>What it asks in the easy view.</summary>
    public IReadOnlyList<EasyQuestion> Questions { get; protected init; } = [];

    /// <summary>What it puts inside the scene of the preview.</summary>
    public virtual ISceneGuest? Guest => null;

    /// <summary>Label of the preview.</summary>
    public virtual string PreviewNote => Lang.T("Así se verá");

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private string _stateText = Lang.T("Como viene");

    [ObservableProperty]
    private ToolTone _tone = ToolTone.Dim;

    [ObservableProperty]
    private bool _hasPending;

    /// <summary>Problems found in the file for this module.</summary>
    public ObservableCollection<string> Issues { get; } = [];

    /// <summary>Its lines were changed outside this page: EITOX respects them, and says so.</summary>
    public virtual bool ByHand => false;

    /// <summary>It has what the player chose, but the game skips it.</summary>
    public virtual bool IsSwitchedOff => false;

    /// <summary>There is something of this theme in the file to switch.</summary>
    public virtual bool CanSwitch => false;

    /// <summary>It can go back to what the game brings as one more change to save.</summary>
    public virtual bool CanReset => false;

    /// <summary>The on/off switch: its lines are active in the autoexec. Changing it asks the page to act.</summary>
    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (_isOn == value)
            {
                return;
            }

            Page.RequestToggle(this, value);
            // Show the real state again once the binding has finished (WPF ignores notifications raised mid-update).
            Application.Current?.Dispatcher.BeginInvoke(() => OnPropertyChanged(nameof(IsOn)), DispatcherPriority.Background);
        }
    }

    public void SetOn(bool value)
    {
        _isOn = value;
        OnPropertyChanged(nameof(IsOn));
    }

    [RelayCommand]
    private void ResetToGame() => LoadDefaults();

    public abstract void DiscardDraft();

    protected virtual void LoadDefaults()
    {
    }

    /// <summary>Settings to write (validated and applied by the service).</summary>
    public virtual IReadOnlyDictionary<string, string> Desired() => new Dictionary<string, string>();

    protected void RefreshQuestions()
    {
        foreach (var question in Questions)
        {
            question.Refresh();
        }
    }
}

/// <summary>A module backed by an <see cref="AutoexecModule"/>: keeps what the game has and the draft, and works out what changed.</summary>
public abstract class AutoexecToolModule : ToolModuleViewModel
{
    private ModuleState _state = ModuleState.NotConfigured;
    private bool _loading;

    protected AutoexecToolModule(ToolsViewModel page, AutoexecModule module, string sprite)
        : base(page, Lang.T(module.Name), sprite) => Module = module;

    public AutoexecModule Module { get; }
    public override string Id => Module.Id;
    public override string Summary => Lang.T(Module.Summary);

    public override bool ByHand => _state == ModuleState.ModifiedManually;
    public override bool IsSwitchedOff => _state == ModuleState.Disabled;
    public override bool CanSwitch => IsOn || IsSwitchedOff;
    public override bool CanReset => true;

    /// <summary>Values the file sets (only the ones it defines).</summary>
    protected IReadOnlyDictionary<string, string> FileValues { get; private set; } = new Dictionary<string, string>();

    /// <summary>What the game has now: the file and, where it says nothing, what the game remembers by itself (its own menu).</summary>
    protected IReadOnlyDictionary<string, string> Current { get; private set; } = new Dictionary<string, string>();

    /// <summary>The complete draft (every setting the module shows).</summary>
    protected abstract Dictionary<string, string> Draft();

    /// <summary>Puts values into the controls; missing ones take the game default.</summary>
    protected abstract void Fill(IReadOnlyDictionary<string, string> values);

    protected string Effective(string key) => Current.TryGetValue(key, out var v) ? v : GameDefault(key);

    protected string Normalize(string key, string raw) =>
        Module.FindCvar(key) is { } def && def.TryRead(raw, out var n, out _) ? def.Format(n) : raw;

    public virtual void Load(AutoexecSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var analysis = snapshot.Analysis[Module.Id];
        var draft = HasPending ? Draft() : null;
        FileValues = analysis.Reading.Values;
        var current = new Dictionary<string, string>(snapshot.Remembered.Where(r => Module.FindCvar(r.Key) is not null), StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in FileValues)
        {
            current[key] = value;
        }

        Current = current;
        _state = analysis.State;
        SetOn(analysis.State is ModuleState.Configured or ModuleState.Applied or ModuleState.ModifiedManually);
        OnPropertyChanged(nameof(ByHand));
        OnPropertyChanged(nameof(IsSwitchedOff));
        OnPropertyChanged(nameof(CanSwitch));
        Issues.Clear();
        foreach (var issue in analysis.Reading.Issues)
        {
            Issues.Add(Lang.Show(issue));
        }

        Put(draft ?? Current);
    }

    public override void DiscardDraft() => Put(Current);

    protected override void LoadDefaults() => Put(new Dictionary<string, string>());

    /// <summary>
    /// Only settings that matter: those the file already sets (kept or changed) and those that differ from what the game has. The
    /// rest are never written, so the autoexec does not fill up with noise.
    /// </summary>
    public override IReadOnlyDictionary<string, string> Desired() =>
        Draft().Where(d => FileValues.ContainsKey(d.Key) || d.Value != Effective(d.Key)).ToDictionary(d => d.Key, d => d.Value, StringComparer.OrdinalIgnoreCase);

    protected virtual string GameDefault(string key) => Module.FindCvar(key)?.GameDefault is { } d ? Normalize(key, d) : string.Empty;

    protected virtual bool ComputePending() => Draft().Any(d => d.Value != Effective(d.Key));

    /// <summary>Everything is as the game brings it.</summary>
    protected virtual bool ComputeUntouched() => Draft().All(d => d.Value == GameDefault(d.Key));

    /// <summary>Call after any control change.</summary>
    protected void Changed()
    {
        if (_loading)
        {
            return;
        }

        HasPending = ComputePending();
        (StateText, Tone) = HasPending ? (Lang.T("Falta guardar"), ToolTone.Pending)
            : IsSwitchedOff ? (Lang.T("Apagado"), ToolTone.Off)
            : ComputeUntouched() ? (Lang.T("Como viene"), ToolTone.Dim)
            : (Lang.T("A tu gusto"), ToolTone.Ok);
        OnDraftChanged();
        RefreshQuestions();
        Page.OnDraftChanged();
    }

    protected virtual void OnDraftChanged()
    {
    }

    /// <summary>Fills the controls as one single change.</summary>
    protected void Put(IReadOnlyDictionary<string, string> values) => AsOne(() => Fill(values));

    protected void AsOne(Action change)
    {
        _loading = true;
        try
        {
            change();
        }
        finally
        {
            _loading = false;
        }

        Changed();
    }

    /// <summary>An answer that leaves some settings with these values.</summary>
    protected static EasyOption Option(string label, string detail, params (SettingField Field, double Value)[] settings) =>
        new(label, detail, () => settings.All(s => s.Field.Text == s.Field.Def.Format(s.Value)), () =>
        {
            foreach (var (field, value) in settings)
            {
                field.Value = value;
            }
        });

    protected static string Percent(double v) => $"{v * 100:0} %";
}

/// <summary>A slider or switch bound to one cvar.</summary>
public sealed partial class SettingField : ObservableObject
{
    private readonly Action _changed;
    private readonly Func<double, string>? _display;

    public SettingField(CvarDef def, string label, string help, Action changed, double? step = null, Func<double, string>? display = null)
    {
        Def = def;
        Label = label;
        Help = help;
        _changed = changed;
        _display = display;
        Step = step ?? (def.Kind == SettingKind.Fractional ? Math.Pow(10, -Math.Min(def.Decimals, 2)) : 1);
        _value = def.DefaultNumber;
    }

    public CvarDef Def { get; }
    public string Name => Def.Name;
    public string Label { get; }
    public string Help { get; }
    public double Min => Def.Min;
    public double Max => Def.Max;
    public double Step { get; }
    public bool IsToggle => Def.Kind == SettingKind.Toggle;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Display), nameof(IsOn), nameof(Text))]
    private double _value;

    partial void OnValueChanged(double value) => _changed();

    public bool IsOn
    {
        get => Value >= 0.5;
        set => Value = value ? 1 : 0;
    }

    public string Text => Def.Format(Value);
    public string Display => IsToggle ? (IsOn ? Lang.T("Sí") : Lang.T("No")) : _display?.Invoke(Value) ?? Text;

    public void Set(IReadOnlyDictionary<string, string> values) =>
        Value = values.TryGetValue(Name, out var raw) && Def.TryRead(raw, out var v, out _) ? v : Def.DefaultNumber;
}

// ======================================================================= Crosshair

public sealed partial class CrosshairToolModule : AutoexecToolModule
{
    private const int GameColor = 0x8AB6DC;
    private readonly DispatcherTimer _shot;
    private double _shotPhase;

    public CrosshairToolModule(ToolsViewModel page, CrosshairModule module)
        : base(page, module, "mira")
    {
        Visible = new SettingField(module.FindCvar("crosshair")!, Lang.T("Mostrar mira"), Lang.T("Apágala para jugar sin mira."), Changed);
        Alpha = new SettingField(module.FindCvar("cl_crosshair_alpha")!, Lang.T("Fuerza"), Lang.T("Más bajo, más transparente."), Changed, 5, v => Percent(v / 255));
        Thickness = new SettingField(module.FindCvar("cl_crosshair_thickness")!, Lang.T("Grosor"), Lang.T("Qué tan gruesas son las líneas."), Changed, 0.5, v => CfgSyntax.FormatNumber(v, 1) + " px");
        Dynamic = new SettingField(module.FindCvar("cl_crosshair_dynamic")!, Lang.T("Se mueve al disparar"), Lang.T("Se abre al correr y disparar."), Changed);
        Color = new ColorChoice(GameColor, Swatch.Black, Changed);
        Questions =
        [
            new(Lang.T("¿De qué color la quieres?")) { Color = Color, Applies = () => Visible.IsOn },
            new(Lang.T("¿Qué tan gruesa?"), Option(Lang.T("Fina"), "", (Thickness, 1)), Option(Lang.T("Normal"), "", (Thickness, 2)), Option(Lang.T("Gruesa"), "", (Thickness, 3.5)))
            {
                Value = () => Thickness.Display,
                Applies = () => Visible.IsOn,
            },
            new(Lang.T("¿Se abre al disparar?"), Option(Lang.T("Sí, como siempre"), "", (Dynamic, 1)), Option(Lang.T("No, quieta"), "", (Dynamic, 0))) { Applies = () => Visible.IsOn },
            new(Lang.T("¿Quieres ver la mira?"), Option(Lang.T("Sí"), "", (Visible, 1)), Option(Lang.T("No, sin mira"), "", (Visible, 0))),
        ];
        // Created stopped (that constructor overload starts the timer at once): «Probar un disparo» starts it and ShotTick stops it.
        _shot = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
        _shot.Tick += (_, _) => ShotTick();
    }

    public SettingField Visible { get; }
    public SettingField Alpha { get; }
    public SettingField Thickness { get; }
    public SettingField Dynamic { get; }
    public ColorChoice Color { get; }

    /// <summary>The one of «Mira» or of a mod that is seen instead; null while it is the game's own.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    private string? _instead;

    public override string Summary => Instead is null ? base.Summary : Lang.F($"Ahora se ve «{Instead}», y la del juego está apagada. Para volver a esta, ve a «Mira».");

    /// <summary>Extra gap while the shot runs.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LeftArm), nameof(RightArm), nameof(TopArm), nameof(BottomArm))]
    private double _spread;

    [ObservableProperty]
    private bool _isShooting;

    public double Strength => Alpha.Value / 255;
    public double LineThickness => Math.Max(1, Thickness.Value * 1.5);
    private double Gap => ((7 + Spread) * 2) + 18;
    public Thickness LeftArm => new(0, 0, Gap, 0);
    public Thickness RightArm => new(Gap, 0, 0, 0);
    public Thickness TopArm => new(0, 0, 0, Gap);
    public Thickness BottomArm => new(0, Gap, 0, 0);

    [RelayCommand]
    private void Shoot()
    {
        _shotPhase = 0;
        IsShooting = true;
        _shot.Start();
    }

    private void ShotTick()
    {
        _shotPhase += 0.04;
        Spread = Dynamic.IsOn ? Math.Sin(Math.Min(_shotPhase, 1) * Math.PI) * 14 : 0;
        if (_shotPhase >= 0.2)
        {
            IsShooting = false;
        }

        if (_shotPhase >= 1)
        {
            _shot.Stop();
            Spread = 0;
        }
    }

    protected override void OnDraftChanged()
    {
        OnPropertyChanged(nameof(Strength));
        OnPropertyChanged(nameof(LineThickness));
    }

    protected override void Fill(IReadOnlyDictionary<string, string> values)
    {
        int Get(string name) => (int)double.Parse(Normalize(name, values.TryGetValue(name, out var raw) ? raw : GameDefault(name)), CultureInfo.InvariantCulture);
        Color.Rgb = (Get("cl_crosshair_red") << 16) | (Get("cl_crosshair_green") << 8) | Get("cl_crosshair_blue");
        Visible.Set(values);
        Alpha.Set(values);
        Thickness.Set(values);
        Dynamic.Set(values);
    }

    protected override Dictionary<string, string> Draft() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["crosshair"] = Visible.Text,
        ["cl_crosshair_red"] = Channel(16),
        ["cl_crosshair_green"] = Channel(8),
        ["cl_crosshair_blue"] = Channel(0),
        ["cl_crosshair_alpha"] = Alpha.Text,
        ["cl_crosshair_thickness"] = Thickness.Text,
        ["cl_crosshair_dynamic"] = Dynamic.Text,
    };

    private string Channel(int at) => ((Color.Rgb >> at) & 0xFF).ToString(CultureInfo.InvariantCulture);
}

// ======================================================================= LERP

public sealed partial class LerpChoice : ObservableObject
{
    public LerpChoice(LerpPreset? preset) => Preset = preset;

    public LerpPreset? Preset { get; }
    public string Name => Preset is { } p ? Lang.T(p.Name) : Lang.T("A mano");
    public string Tagline => Preset is { } p ? Lang.T(p.Tagline) : Lang.T("A tu gusto");
    public string Explanation => Preset is { } p ? Lang.T(p.Explanation) : Lang.T("Mueve tú los valores. Solo si sabes lo que haces.");
    public bool IsRecommended => Preset?.Id == "balanced";

    [ObservableProperty]
    private bool _isSelected;
}

public sealed record LerpBar(string Server, double Ms, double Width)
{
    public string Text => $"{Ms:0} ms";
}

public sealed partial class LerpToolModule : AutoexecToolModule
{
    private readonly DelayedRunner _runner = new();
    private bool _byHand;
    private string _filledUpdate = string.Empty;
    private string _filledCmd = string.Empty;
    private int _rate;

    public LerpToolModule(ToolsViewModel page, LerpModule module)
        : base(page, module, "linea")
    {
        Choices = [.. LerpModule.Presets.Select(p => new LerpChoice(p)), new LerpChoice(null)];
        InterpMs = new SettingField(new CvarDef("@interp_ms", SettingKind.Whole, 0, 100, "100"), Lang.T("Margen fijo (cl_interp)"), Lang.T("0: lo decide el servidor. Más alto: más suave, pero con más retraso."), Changed, 1, v => $"{v:0} ms");
        Ratio = new SettingField(module.FindCvar(LerpModule.Ratio)!, Lang.T("Margen (cl_interp_ratio)"), Lang.T("1: menos retraso. 2: aguanta mejor los cortes."), Changed, 1, v => v.ToString("0", CultureInfo.InvariantCulture));
        UpdateRate = new SettingField(module.FindCvar(LerpModule.UpdateRate)!, Lang.T("Avisos por segundo (cl_updaterate)"), Lang.T("Más es mejor. Cada servidor pone su máximo."), Changed, 10, v => v.ToString("0", CultureInfo.InvariantCulture));
        Questions =
        [
            new(Lang.T("¿Los demás se mueven raro o a saltos?"),
                new EasyOption(Lang.T("Como viene"), Lang.T("Los ves un poco tarde"), () => ComputeUntouched(), LoadDefaults),
                Preset("balanced", Lang.T("Arreglarlo"), Lang.T("Recomendado para casi todos")),
                Preset("smooth", Lang.T("Mi internet falla"), Lang.T("Aguanta mejor los cortes")))
            {
                Value = () => LerpModule.Match(Draft()) is { } p ? Lang.T(p.Name).ToLower(CultureInfo.CurrentCulture) : Lang.F($"{Delay(60):0} ms de retraso"),
            },
        ];
    }

    public ObservableCollection<LerpChoice> Choices { get; }
    public SettingField InterpMs { get; }
    public SettingField Ratio { get; }
    public SettingField UpdateRate { get; }
    public override ISceneGuest Guest => _runner;
    public override string PreviewNote => Lang.T("La línea: dónde está. El cuerpo: dónde lo ves.");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustom), nameof(Explanation))]
    private LerpChoice? _selected;

    public bool IsCustom => Selected is { Preset: null };
    public string Explanation => Selected?.Explanation ?? Lang.T("Así viene en el juego. Elige una: «Equilibrado» va bien para casi todos.");

    public ObservableCollection<LerpBar> Bars { get; } = [];

    [ObservableProperty]
    private string _valuesText = string.Empty;

    private EasyOption Preset(string id, string label, string detail) =>
        new(label, detail, () => LerpModule.Match(Draft())?.Id == id, () => Choose(Choices.First(c => c.Preset?.Id == id)));

    [RelayCommand]
    private void Choose(LerpChoice choice)
    {
        if (choice.Preset is { } preset)
        {
            Put(preset.Values);
        }
        else
        {
            _byHand = true;
            Changed();
        }
    }

    private double Delay(int tick) => LerpModule.EffectiveLerpMs(InterpMs.Value / 1000, Ratio.Value, UpdateRate.Value, tick);

    protected override void OnDraftChanged()
    {
        Bars.Clear();
        foreach (var tick in new[] { 30, 60, 100 })
        {
            Bars.Add(new LerpBar(Lang.F($"Servidor de {tick} tick"), Delay(tick), Math.Clamp(Delay(tick) / 110 * 260, 6, 260)));
        }

        _runner.DelayMs = Delay(60);
        var draft = Draft();
        ValuesText = string.Join("   ", draft.Select(kv => $"{kv.Key} {kv.Value}"));
        // None is marked while everything is as the game brings it, so no technical control shows until somebody asks for it.
        var preset = _byHand ? null : LerpModule.Match(draft);
        Selected = preset is null && !_byHand && ComputeUntouched() ? null : Choices.First(c => c.Preset == preset);
        foreach (var c in Choices)
        {
            c.IsSelected = c == Selected;
        }
    }

    protected override void Fill(IReadOnlyDictionary<string, string> values)
    {
        string Get(string name) => Normalize(name, values.TryGetValue(name, out var raw) ? raw : GameDefault(name));
        InterpMs.Value = Math.Clamp(Math.Round(double.Parse(Get(LerpModule.Interp), CultureInfo.InvariantCulture) * 1000), 0, 100);
        Ratio.Set(values);
        UpdateRate.Set(values);
        // One control moves both rates, but the game starts with 20 and 30: until the player moves it, cl_cmdrate stays as it was
        // (otherwise the page said «Falta guardar» to somebody who had not touched anything).
        _filledUpdate = UpdateRate.Text;
        _filledCmd = Get(LerpModule.CmdRate);
        _rate = (int)double.Parse(Get(LerpModule.Rate), CultureInfo.InvariantCulture);
        _byHand = false;
    }

    protected override Dictionary<string, string> Draft() => new(StringComparer.OrdinalIgnoreCase)
    {
        [LerpModule.Interp] = Module.FindCvar(LerpModule.Interp)!.Format(InterpMs.Value / 1000),
        [LerpModule.Ratio] = Ratio.Text,
        [LerpModule.UpdateRate] = UpdateRate.Text,
        [LerpModule.CmdRate] = UpdateRate.Text == _filledUpdate ? _filledCmd : UpdateRate.Text,
        [LerpModule.Rate] = _rate.ToString(CultureInfo.InvariantCulture),
    };
}

// ======================================================================= Simple modules

/// <summary>A module that is just a list of fields (FPS, Imagen, Audio, part of Controles).</summary>
public abstract class FieldsToolModule : AutoexecToolModule
{
    protected FieldsToolModule(ToolsViewModel page, AutoexecModule module, string sprite)
        : base(page, module, sprite)
    {
    }

    public ObservableCollection<SettingField> Fields { get; } = [];

    protected SettingField Add(string cvar, string label, string help, double? step = null, Func<double, string>? display = null)
    {
        var f = new SettingField(Module.FindCvar(cvar)!, label, help, Changed, step, display);
        Fields.Add(f);
        return f;
    }

    protected override void Fill(IReadOnlyDictionary<string, string> values)
    {
        foreach (var f in Fields)
        {
            f.Set(values);
        }
    }

    protected override Dictionary<string, string> Draft() => Fields.ToDictionary(f => f.Name, f => f.Text, StringComparer.OrdinalIgnoreCase);
}

public sealed record FpsChoice(string Label, int Value, string Hint);

public sealed partial class FpsToolModule : FieldsToolModule
{
    private readonly int _screen = Screens.RefreshRate();

    public FpsToolModule(ToolsViewModel page, FpsModule module)
        : base(page, module, "fluidez")
    {
        FpsMax = Add("fps_max", Lang.T("Límite de FPS"), Lang.T("Más de lo que da tu monitor no se nota, y calienta la PC."), 1, v => v == 0 ? Lang.T("Sin límite") : $"{v:0} FPS");
        ShowFps = Add("cl_showfps", Lang.T("Ver los FPS"), Lang.T("Salen arriba, a la izquierda."), 1, v => v switch { 0 => Lang.T("Oculto"), 1 => Lang.T("Normal"), _ => Lang.T("Suave") });
        Questions =
        [
            new(Lang.T("¿Qué prefieres?"), Option(Lang.T("Como viene"), "", (FpsMax, 300)), Option(Lang.T("PC más fresca"), Lang.T("Menos calor y ruido"), (FpsMax, _screen)),
                Option(Lang.T("Lo más fluido"), Lang.T("Para PC potentes"), (FpsMax, 0)))
            {
                Help = Lang.F($"Tu pantalla enseña {_screen} imágenes por segundo: con «PC más fresca», el juego hace las que se ven."),
                Value = () => FpsMax.Display,
            },
            new(Lang.T("¿Quieres ver los FPS mientras juegas?"), Option(Lang.T("No"), "", (ShowFps, 0)), Option(Lang.T("Sí"), Lang.T("Arriba, a la izquierda"), (ShowFps, 1))) { Value = () => ShowFps.Display },
        ];
    }

    public override string PreviewNote => Lang.T("Esto se nota al jugar");
    public SettingField FpsMax { get; }
    public SettingField ShowFps { get; }

    /// <summary>The images per second of the preview.</summary>
    public string Shown => FpsMax.Value == 0 ? Lang.T("Sin límite") : $"{FpsMax.Value:0}";

    /// <summary>How much the PC works, 0-100 (to compare the answers, not a measurement).</summary>
    public double Heat => FpsMax.Value == 0 ? 100 : Math.Clamp(FpsMax.Value / 300 * 85, 15, 100);

    /// <summary>The FPS the game probably runs at: its limit, when it is a sensible one.</summary>
    public int Likely => FpsMax.Value is >= 30 and < 300 ? (int)FpsMax.Value : 120;

    public IReadOnlyList<FpsChoice> Limits { get; } =
    [
        new("60", 60, Lang.T("Portátiles, menos calor")),
        new("144", 144, Lang.T("Monitores de 144 Hz")),
        new("240", 240, Lang.T("Monitores de 240 Hz")),
        new("300", 300, Lang.T("Valor del juego")),
        new(Lang.T("Sin límite"), 0, Lang.T("Máximo que dé tu PC")),
    ];

    [RelayCommand]
    private void SetLimit(FpsChoice choice) => FpsMax.Value = choice.Value;

    /// <summary>Common «FPS boost» commands EITOX leaves out, and why.</summary>
    public IReadOnlyList<string> LeftOut { get; } =
    [
        Lang.T("Trucos de memoria e hilos (mat_queue_mode, cl_forcepreload…): en muchas PC causan tirones."),
        Lang.T("Quitar sombras, agua o cielo: cambia cómo se ve el juego y casi nunca ayuda."),
        Lang.T("Si ya tenías tus propios comandos, se quedan como están."),
    ];

    protected override void OnDraftChanged()
    {
        OnPropertyChanged(nameof(Shown));
        OnPropertyChanged(nameof(Heat));
    }
}

public sealed class ImageToolModule : FieldsToolModule
{
    public ImageToolModule(ToolsViewModel page, ImageModule module)
        : base(page, module, "vista")
    {
        Gamma = Add("mat_monitorgamma", Lang.T("Brillo"), Lang.T("Más bajo, más claro."), 0.05, v => CfgSyntax.FormatNumber(v, 2));
        Fov = Add("fov_desired", Lang.T("Campo de visión"), Lang.T("Más alto, ves más a los lados."), 1, v => $"{v:0}°");
        Weapon = Add("cl_viewmodelfovsurvivor", Lang.T("Distancia del arma"), Lang.T("Más alto, el arma se ve más lejos."), 1, v => $"{v:0}");
        Questions =
        [
            new(Lang.T("¿Cuánto quieres ver a los lados?"), Option(Lang.T("Como viene"), "", (Fov, 90)), Option(Lang.T("Un poco más"), "", (Fov, 105)), Option(Lang.T("Mucho más"), "", (Fov, 120))) { Value = () => Fov.Display },
            new(Lang.T("¿El juego se ve oscuro?"), Option(Lang.T("Está bien"), "", (Gamma, 2.2)), Option(Lang.T("Más claro"), "", (Gamma, 1.9)), Option(Lang.T("Muy claro"), "", (Gamma, 1.6))) { Value = () => Gamma.Display },
            new(Lang.T("¿El arma te tapa?"), Option(Lang.T("Está bien"), "", (Weapon, 51)), Option(Lang.T("Un poco más lejos"), "", (Weapon, 65)), Option(Lang.T("Muy lejos"), "", (Weapon, 80))) { Value = () => Weapon.Display },
        ];
    }

    public SettingField Gamma { get; }
    public SettingField Fov { get; }
    public SettingField Weapon { get; }

    /// <summary>How close the preview looks: 1 with the widest view (120°).</summary>
    public double Zoom => Closer(Fov.Value, 120);

    /// <summary>The brightness of the preview (the one the game brings: 1).</summary>
    public double Light => Gamma.Value / 2.2;

    /// <summary>Size of the weapon in the preview (as the game brings it: 1).</summary>
    public double WeaponScale => Closer(Weapon.Value, 51);

    private static double Closer(double angle, double than) => Math.Tan(than * Math.PI / 360) / Math.Tan(angle * Math.PI / 360);

    protected override void OnDraftChanged()
    {
        OnPropertyChanged(nameof(Zoom));
        OnPropertyChanged(nameof(Light));
        OnPropertyChanged(nameof(WeaponScale));
    }
}

public sealed class AudioToolModule : FieldsToolModule
{
    public AudioToolModule(ToolsViewModel page, AudioModule module)
        : base(page, module, "sonido")
    {
        Volume = Add("volume", Lang.T("Volumen general"), Lang.T("El mismo del menú del juego."), 0.05, Percent);
        Music = Add("snd_musicvolume", Lang.T("Música"), Lang.T("La música del juego."), 0.05, Percent);
        VoiceOn = Add("voice_enable", Lang.T("Chat de voz"), Lang.T("Oír y hablar con otros jugadores."));
        Voice = Add("voice_scale", Lang.T("Volumen de voz"), Lang.T("Qué tan fuerte oyes a los demás."), 0.05, Percent);
        Questions =
        [
            new(Lang.T("¿Qué quieres oír más?"), Option(Lang.T("Como viene"), "", (Music, 1), (Voice, 0.7)), Option(Lang.T("Los pasos y ruidos"), Lang.T("Baja la música"), (Music, 0.2), (Voice, 0.7)),
                Option(Lang.T("A mi equipo"), Lang.T("Sube las voces"), (Music, 0.4), (Voice, 1)))
            {
                Value = () => Lang.F($"música {Music.Display}, voces {Voice.Display}"),
            },
            new(Lang.T("¿Qué tan fuerte suena el juego?")) { Slider = new EasySlider(Volume, Lang.T("Bajito"), Lang.T("A tope"), 0, 1) },
            new(Lang.T("¿Quieres oír hablar a los demás?"), Option(Lang.T("Sí"), "", (VoiceOn, 1)), Option(Lang.T("No"), Lang.T("Quita el chat de voz"), (VoiceOn, 0))),
        ];
    }

    public override string PreviewNote => Lang.T("Esto se nota al jugar");
    public SettingField Volume { get; }
    public SettingField Music { get; }
    public SettingField VoiceOn { get; }
    public SettingField Voice { get; }

    /// <summary>The three meters of the preview, 0-100.</summary>
    public double Steps => Volume.Value * 100;

    public double Songs => Volume.Value * Music.Value * 100;
    public double Voices => VoiceOn.IsOn ? Volume.Value * Voice.Value * 100 : 0;

    protected override void OnDraftChanged()
    {
        OnPropertyChanged(nameof(Steps));
        OnPropertyChanged(nameof(Songs));
        OnPropertyChanged(nameof(Voices));
    }
}

public sealed partial class ControlsToolModule : FieldsToolModule
{
    public ControlsToolModule(ToolsViewModel page, ControlsModule module)
        : base(page, module, "raton")
    {
        RawInput = Add("m_rawinput", Lang.T("Ratón sin aceleración"), Lang.T("Se mueve igual siempre, sin ayuda de Windows."));
        Sensitivity = Add("sensitivity", Lang.T("Sensibilidad"), Lang.T("La misma del menú del juego."), 0.05, v => CfgSyntax.FormatNumber(v, 2));
        Questions =
        [
            new(Lang.T("¿Qué tan rápido giras?")) { Slider = new EasySlider(Sensitivity, Lang.T("Más lento"), Lang.T("Más rápido"), 0.5, 8), Help = Lang.T("El juego viene en 3.") },
            new(Lang.T("¿Ignorar los ajustes de ratón de Windows?"), Option(Lang.T("No"), "", (RawInput, 0)), Option(Lang.T("Sí"), Lang.T("Se mueve siempre igual"), (RawInput, 1))),
        ];
    }

    public SettingField RawInput { get; }
    public SettingField Sensitivity { get; }
    public override string PreviewNote => Lang.T("Así de rápido giras");

    /// <summary>How fast the preview looks around (as the game brings it: 1).</summary>
    public double Turning => Math.Min(3, Sensitivity.Value / 3);

    [ObservableProperty]
    private bool _nullMovement;

    [ObservableProperty]
    private string _keysText = "W · A · S · D";

    partial void OnNullMovementChanged(bool value) => Changed();

    public override void Load(AutoexecSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var keys = ControlsModule.MovementKeys(snapshot.Document);
        KeysText = string.Join(" · ", ControlsModule.Directions.Select(d => Lang.T(SourceKeys.Display(keys[d.Alias]))));
        base.Load(snapshot);
    }

    protected override void Fill(IReadOnlyDictionary<string, string> values)
    {
        base.Fill(values);
        NullMovement = values.TryGetValue(ControlsModule.NullMovement, out var on) && on == "1";
    }

    protected override Dictionary<string, string> Draft()
    {
        var d = base.Draft();
        d[ControlsModule.NullMovement] = NullMovement ? "1" : "0";
        return d;
    }

    protected override string GameDefault(string key) => key == ControlsModule.NullMovement ? "0" : base.GameDefault(key);
}

// ======================================================================= Infected vision

public sealed record VisionFileRow(string Name, string StateText);

public sealed partial class InfectedVisionToolModule : ToolModuleViewModel
{
    private static readonly InfectedEyes Eyes = new();

    public InfectedVisionToolModule(ToolsViewModel page)
        : base(page, Lang.T("Sin filtro naranja"), "filtro")
    {
        Questions =
        [
            new(Lang.T("¿Cómo quieres ver cuando eres infectado?"),
                new EasyOption(Lang.T("Como viene"), Lang.T("Todo se pone naranja"), () => HasFilter, () => _ = Restore()),
                new EasyOption(Lang.T("Sin filtro"), Lang.T("Los colores normales del mapa"), () => !HasFilter, () => _ = RemoveFilter()))
            {
                Help = Lang.T("Solo cambia lo que ves tú. Se aplica al momento y se puede deshacer."),
            },
        ];
    }

    public override string Id => "vision";
    public override string Summary => Lang.T("Juega como infectado con los colores normales del mapa.");
    public override string PreviewNote => Lang.T("Así ves siendo infectado");
    public override ISceneGuest? Guest => HasFilter ? Eyes : null;

    public ObservableCollection<VisionFileRow> Files { get; } = [];

    [ObservableProperty]
    private string _folder = string.Empty;

    [ObservableProperty]
    private string _detail = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFilter), nameof(Guest))]
    [NotifyCanExecuteChangedFor(nameof(RemoveFilterCommand), nameof(RestoreCommand))]
    private InfectedVisionState _visionState;

    [ObservableProperty]
    private string _modsNote = string.Empty;

    public bool HasFilter => VisionState != InfectedVisionState.FilterRemoved;

    private bool CanRemove => VisionState is InfectedVisionState.Original or InfectedVisionState.Partial;

    private bool CanRestore => VisionState is InfectedVisionState.FilterRemoved or InfectedVisionState.Partial;

    [RelayCommand(CanExecute = nameof(CanRemove))]
    private Task RemoveFilter() => CanRemove ? Page.SetVisionAsync(remove: true) : Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private Task Restore() => CanRestore ? Page.SetVisionAsync(remove: false) : Task.CompletedTask;

    public void Show(InfectedVisionStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        VisionState = status.State;
        Folder = status.Folder;
        Files.Clear();
        foreach (var t in status.Tables)
        {
            Files.Add(new VisionFileRow(t.Name, t.Present ? Lang.T("Original") : t.RenamedPath is { } r ? Lang.F($"Apartado: {System.IO.Path.GetFileName(r)}") : Lang.T("No existe")));
        }

        (StateText, Tone, Detail) = status.State switch
        {
            InfectedVisionState.Original => (Lang.T("Como viene"), ToolTone.Dim, Lang.T("El juego pinta todo de naranja cuando eres infectado.")),
            InfectedVisionState.FilterRemoved => (Lang.T("Quitado"), ToolTone.Ok, Lang.T("Ves los colores normales del mapa.")),
            InfectedVisionState.Partial => (Lang.T("A medias"), ToolTone.Warn, Lang.T("Quítalo otra vez o vuelve al original para arreglarlo.")),
            _ => (Lang.T("No disponible"), ToolTone.Warn, Lang.T("Al juego le faltan estos archivos. Verifícalo en Steam.")),
        };
        ModsNote = status.ModsOverriding.Count > 0 ? Lang.T("Uno de tus mods también cambia estos colores, y manda el mod.") : string.Empty;
        SetOn(!HasFilter);
        RefreshQuestions();
    }

    public override void DiscardDraft()
    {
    }
}
