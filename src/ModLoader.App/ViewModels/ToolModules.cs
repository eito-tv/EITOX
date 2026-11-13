using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.Config;
using ModLoader.Config.Autoexec;

namespace ModLoader.App.ViewModels;

public enum ToolTone
{
    Dim,
    Info,
    Ok,
    Warn,
    Pending,
    Off,
}

/// <summary>A colour the pickers offer.</summary>
public sealed record Swatch(string Name, Color Color)
{
    public SolidColorBrush Brush { get; } = Freeze(new SolidColorBrush(Color));

    public static readonly IReadOnlyList<Swatch> Palette =
    [
        new("Verde", Color.FromRgb(0, 255, 0)),
        new("Rojo", Color.FromRgb(255, 0, 0)),
        new("Amarillo", Color.FromRgb(255, 255, 0)),
        new("Naranja", Color.FromRgb(255, 128, 0)),
        new("Cian", Color.FromRgb(0, 255, 255)),
        new("Azul", Color.FromRgb(0, 64, 255)),
        new("Morado", Color.FromRgb(160, 0, 255)),
        new("Rosa", Color.FromRgb(255, 0, 180)),
        new("Blanco", Color.FromRgb(255, 255, 255)),
    ];

    private static SolidColorBrush Freeze(SolidColorBrush b)
    {
        b.Freeze();
        return b;
    }

    public static bool TryParseHex(string? text, out Color color)
    {
        color = default;
        var t = (text ?? string.Empty).Trim().TrimStart('#');
        if (t.Length != 6 || !int.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
        {
            return false;
        }

        color = Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }

    public static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
}

/// <summary>
/// One module card of Herramientas. The controls edit a draft (the preview follows it instantly); nothing reaches
/// the autoexec until «Aplicar». «Cancelar cambios» goes back to what the file says.
/// </summary>
public abstract partial class ToolModuleViewModel : ObservableObject
{
    private bool _isOn;

    protected ToolModuleViewModel(ToolsViewModel page) => Page = page;

    protected ToolsViewModel Page { get; }

    public abstract string Id { get; }
    public abstract string Name { get; }
    public abstract string Summary { get; }
    public abstract string Glyph { get; }
    public virtual bool UsesCrosshairIcon => false;

    /// <summary>False for modules that change game files instead of the autoexec («Visión de infectado»).</summary>
    public virtual bool IsAutoexecModule => true;

    public virtual string ApplyLabel => "Aplicar " + ShortName;
    public virtual string ShortName => Name;

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private string _stateText = "No configurado";

    [ObservableProperty]
    private ToolTone _tone = ToolTone.Dim;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand), nameof(CancelCommand))]
    private bool _hasPending;

    /// <summary>Problems found in the file for this module, or problems with the draft.</summary>
    public ObservableCollection<string> Issues { get; } = [];

    [ObservableProperty]
    private string _footnote = string.Empty;

    /// <summary>The on/off switch: lines active in the autoexec. Changing it asks the page to act.</summary>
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

    [RelayCommand(CanExecute = nameof(HasPending))]
    private Task Apply() => Page.ApplyModuleAsync(this);

    [RelayCommand(CanExecute = nameof(HasPending))]
    private void Cancel() => DiscardDraft();

    [RelayCommand]
    private void ResetToGame() => LoadDefaults();

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;

    public abstract void DiscardDraft();

    protected virtual void LoadDefaults()
    {
    }

    /// <summary>Settings to write (validated and applied by the service).</summary>
    public virtual IReadOnlyDictionary<string, string> Desired() => new Dictionary<string, string>();

    public virtual void Load(AutoexecSnapshot snapshot)
    {
    }

    protected void ShowState(ModuleState state, int disabledLines)
    {
        if (HasPending)
        {
            (StateText, Tone) = ("Cambios pendientes", ToolTone.Pending);
        }
        else
        {
            (StateText, Tone) = state switch
            {
                ModuleState.Configured => ("Configurado", ToolTone.Info),
                ModuleState.Applied => ("Aplicado", ToolTone.Ok),
                ModuleState.ModifiedManually => ("Modificado manualmente", ToolTone.Warn),
                ModuleState.Disabled => ($"Desactivado ({disabledLines} línea{(disabledLines == 1 ? string.Empty : "s")})", ToolTone.Off),
                _ => ("No configurado", ToolTone.Dim),
            };
        }
    }
}

/// <summary>A module backed by an <see cref="AutoexecModule"/>: keeps the file values and the draft, and works out what changed.</summary>
public abstract class AutoexecToolModule : ToolModuleViewModel
{
    private ModuleState _state = ModuleState.NotConfigured;
    private int _disabled;

    protected AutoexecToolModule(ToolsViewModel page, AutoexecModule module)
        : base(page)
    {
        Module = module;
        if (module.KeepsValuesInConfig)
        {
            Footnote = "El juego también guarda estos ajustes en config.cfg: si desactivas el módulo se mantienen los últimos valores. Para volver a los de fábrica usa «Valores del juego» y aplica.";
        }
    }

    public AutoexecModule Module { get; }
    public override string Id => Module.Id;
    public override string Name => Module.Name;
    public override string Summary => Module.Summary;
    public override string Glyph => Module.Glyph;

    /// <summary>Values the file sets right now (only the ones it defines).</summary>
    protected IReadOnlyDictionary<string, string> FileValues { get; private set; } = new Dictionary<string, string>();

    /// <summary>True while the controls are being filled from a reading (no change notifications).</summary>
    protected bool Loading { get; private set; }

    /// <summary>The complete draft (every setting the module shows).</summary>
    protected abstract Dictionary<string, string> Draft();

    /// <summary>Puts values into the controls; missing ones take the game default.</summary>
    protected abstract void Fill(IReadOnlyDictionary<string, string> values);

    protected string Effective(string key) =>
        FileValues.TryGetValue(key, out var v) ? v : Module.FindCvar(key)?.GameDefault is { } d ? Normalize(key, d) : string.Empty;

    protected string Normalize(string key, string raw) =>
        Module.FindCvar(key) is { } def && def.TryRead(raw, out var n, out _) ? def.Format(n) : raw;

    public override void Load(AutoexecSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var analysis = snapshot.Analysis[Module.Id];
        var keepDraft = HasPending;
        var draft = keepDraft ? Draft() : null;
        FileValues = analysis.Reading.Values;
        _state = analysis.State;
        _disabled = analysis.DisabledLines;
        SetOn(analysis.State is ModuleState.Configured or ModuleState.Applied or ModuleState.ModifiedManually);
        Issues.Clear();
        foreach (var issue in analysis.Reading.Issues)
        {
            Issues.Add(issue);
        }

        WithoutNotifications(() => Fill(draft ?? FileValues));
        Changed();
    }

    public override void DiscardDraft()
    {
        WithoutNotifications(() => Fill(FileValues));
        Changed();
    }

    protected override void LoadDefaults()
    {
        WithoutNotifications(() => Fill(new Dictionary<string, string>()));
        Changed();
    }

    /// <summary>
    /// Only settings that matter: those the file already sets (kept or changed) and those that differ from the game
    /// default. Unchanged defaults are never written, so the autoexec does not fill up with noise.
    /// </summary>
    public override IReadOnlyDictionary<string, string> Desired()
    {
        var desired = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in Draft())
        {
            if (FileValues.ContainsKey(k) || v != GameDefault(k))
            {
                desired[k] = v;
            }
        }

        return desired;
    }

    protected virtual string GameDefault(string key) => Module.FindCvar(key)?.GameDefault is { } d ? Normalize(key, d) : string.Empty;

    protected virtual bool ComputePending() => Draft().Any(kv => kv.Value != Effective(kv.Key));

    /// <summary>Call after any control change.</summary>
    protected void Changed()
    {
        if (Loading)
        {
            return;
        }

        HasPending = ComputePending();
        ShowState(_state, _disabled);
        OnDraftChanged();
        Page.OnDraftChanged();
    }

    protected virtual void OnDraftChanged()
    {
    }

    protected void WithoutNotifications(Action fill)
    {
        Loading = true;
        try
        {
            fill();
        }
        finally
        {
            Loading = false;
        }
    }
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
    public string Display => _display?.Invoke(Value) ?? Text;

    public void Set(IReadOnlyDictionary<string, string> values) =>
        Value = values.TryGetValue(Name, out var raw) && Def.TryRead(raw, out var v, out _) ? v : Def.DefaultNumber;
}

// ======================================================================= Glows

public sealed partial class GlowColorItem : ObservableObject
{
    private readonly Action _changed;

    public GlowColorItem(GlowColor def, Action changed)
    {
        Def = def;
        _changed = changed;
        _color = ToColor(def.R, def.G, def.B);
        _hexInput = Swatch.Hex(_color);
    }

    public GlowColor Def { get; }
    public string Label => Def.Label;
    public string Detail => Def.Detail;
    public string Cvar => Def.BaseName + "_r/_g/_b";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Brush), nameof(Hex))]
    private Color _color;

    [ObservableProperty]
    private string _hexInput;

    [ObservableProperty]
    private bool _isModified;

    public SolidColorBrush Brush
    {
        get
        {
            var b = new SolidColorBrush(Color);
            b.Freeze();
            return b;
        }
    }

    public string Hex => Swatch.Hex(Color);

    partial void OnColorChanged(Color value)
    {
        HexInput = Swatch.Hex(value);
        _changed();
    }

    partial void OnHexInputChanged(string value)
    {
        if (Swatch.TryParseHex(value, out var c) && c != Color)
        {
            Color = c;
        }
    }

    [RelayCommand]
    private void Pick(Swatch swatch) => Color = swatch.Color;

    public static Color ToColor(double r, double g, double b) =>
        Color.FromRgb((byte)Math.Round(Math.Clamp(r, 0, 1) * 255), (byte)Math.Round(Math.Clamp(g, 0, 1) * 255), (byte)Math.Round(Math.Clamp(b, 0, 1) * 255));

    public static string Channel(byte v) => CfgSyntax.FormatNumber(v / 255.0, 3);
}

public sealed record GlowTab(GlowGroup Group, string Title, string Explanation);

public sealed partial class GlowsToolModule : AutoexecToolModule
{
    private readonly DispatcherTimer _pulseTimer;
    private DateTime _pulseStart = DateTime.Now;

    public GlowsToolModule(ToolsViewModel page, GlowsModule module)
        : base(page, module)
    {
        foreach (var c in GlowsModule.Colors)
        {
            Colors.Add(new GlowColorItem(c, Changed));
        }

        PulseEnabled = new SettingField(module.FindCvar(GlowsModule.Pulse)!, "Pulso al desangrarse", "El contorno late mientras un superviviente pierde vida temporal (lo hace el juego).", Changed);
        PulseAmount = new SettingField(module.FindCvar(GlowsModule.PulseAmount)!, "Intensidad del pulso", "Cuánto se apaga el contorno en cada latido.", Changed, 0.05, v => $"{v * 100:0} %");
        PulseSpeed = new SettingField(module.FindCvar(GlowsModule.PulseSpeed)!, "Velocidad del pulso", "Más alto = late más rápido.", Changed, 1, v => v.ToString("0", CultureInfo.InvariantCulture));
        IncludeBuffer = new SettingField(module.FindCvar(GlowsModule.IncludeBuffer)!, "Contar la vida temporal", "El color de vida incluye la vida temporal (pastillas, adrenalina).", Changed);
        SelectedTab = Tabs[0];
        // Created stopped: it only runs while Herramientas is on screen (the constructor overload with a callback starts at once).
        _pulseTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        _pulseTimer.Tick += (_, _) => Tick();
    }

    /// <summary>The «Vida» preview pulses only while the page is visible; off screen the timer is stopped (it ran forever before).</summary>
    public void SetAnimating(bool on)
    {
        if (on)
        {
            _pulseTimer.Start();
        }
        else
        {
            _pulseTimer.Stop();
            PulseOpacity = 1;
        }
    }

    public override string ShortName => "Glows";

    public ObservableCollection<GlowColorItem> Colors { get; } = [];

    public IReadOnlyList<GlowTab> Tabs { get; } =
    [
        new(GlowGroup.Survivors, "Supervivientes", "Lo que ves jugando como superviviente."),
        new(GlowGroup.Health, "Vida (como infectado)", "Cómo ves a los supervivientes según su vida cuando juegas como infectado."),
        new(GlowGroup.Infected, "Infectados", "Lo que ves jugando como infectado: tu equipo, la bilis y la Witch."),
        new(GlowGroup.Items, "Armas y objetos", "El juego usa los mismos colores para armas y objetos: no se pueden separar."),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibleColors), nameof(IsHealthTab), nameof(IsItemsTab))]
    private GlowTab _selectedTab;

    public IEnumerable<GlowColorItem> VisibleColors => Colors.Where(c => c.Def.Group == SelectedTab.Group);
    public bool IsHealthTab => SelectedTab.Group == GlowGroup.Health;
    public bool IsItemsTab => SelectedTab.Group == GlowGroup.Items;
    public IReadOnlyList<Swatch> Palette => Swatch.Palette;

    public SettingField PulseEnabled { get; }
    public SettingField PulseAmount { get; }
    public SettingField PulseSpeed { get; }
    public SettingField IncludeBuffer { get; }

    /// <summary>Also write the colour-blind twins (used with the game's colour-blind mode), so the colours are the same in both modes.</summary>
    [ObservableProperty]
    private bool _sameInColorblind = true;

    partial void OnSameInColorblindChanged(bool value) => Changed();

    /// <summary>Opacity of the «Vida» preview while pulsing (approximate rhythm).</summary>
    [ObservableProperty]
    private double _pulseOpacity = 1;

    private void Tick()
    {
        if (!IsExpanded || !IsHealthTab || !PulseEnabled.IsOn)
        {
            if (PulseOpacity != 1)
            {
                PulseOpacity = 1;
            }

            return;
        }

        var hz = Math.Max(0.2, PulseSpeed.Value / 10.0);
        var t = (DateTime.Now - _pulseStart).TotalSeconds;
        var wave = (Math.Sin(t * hz * Math.PI * 2) + 1) / 2;
        PulseOpacity = 1 - (PulseAmount.Value * wave);
    }

    protected override void Fill(IReadOnlyDictionary<string, string> values)
    {
        foreach (var item in Colors)
        {
            double Get(string name, double def) => values.TryGetValue(name, out var raw) && CfgSyntax.TryParseNumber(raw, out var v) ? v : def;
            item.Color = GlowColorItem.ToColor(Get(item.Def.RName, item.Def.R), Get(item.Def.GName, item.Def.G), Get(item.Def.BName, item.Def.B));
        }

        PulseEnabled.Set(values);
        PulseAmount.Set(values);
        PulseSpeed.Set(values);
        IncludeBuffer.Set(values);
        _pulseStart = DateTime.Now;
    }

    protected override Dictionary<string, string> Draft()
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Colors)
        {
            var (r, g, b) = (GlowColorItem.Channel(item.Color.R), GlowColorItem.Channel(item.Color.G), GlowColorItem.Channel(item.Color.B));
            d[item.Def.RName] = r;
            d[item.Def.GName] = g;
            d[item.Def.BName] = b;
            if (SameInColorblind && item.Def.HasColorblind)
            {
                d[item.Def.BaseName + "_colorblind_r"] = r;
                d[item.Def.BaseName + "_colorblind_g"] = g;
                d[item.Def.BaseName + "_colorblind_b"] = b;
            }
        }

        foreach (var f in new[] { PulseEnabled, PulseAmount, PulseSpeed, IncludeBuffer })
        {
            d[f.Name] = f.Text;
        }

        return d;
    }

    /// <summary>A colour counts as changed only when its three channels differ from the file (rounding to 1/255).</summary>
    protected override bool ComputePending()
    {
        foreach (var item in Colors)
        {
            var file = GlowColorItem.ToColor(Num(Effective(item.Def.RName)), Num(Effective(item.Def.GName)), Num(Effective(item.Def.BName)));
            item.IsModified = file != item.Color;
        }

        var pulseChanged = new[] { PulseEnabled, PulseAmount, PulseSpeed, IncludeBuffer }.Any(f => f.Text != Effective(f.Name));
        return Colors.Any(c => c.IsModified) || pulseChanged;
    }

    /// <summary>
    /// Only what the user changed. Colours go through 8-bit pickers, so writing an untouched colour back would round
    /// values such as 0.25 to 0.251: untouched colours are left exactly as the file has them.
    /// </summary>
    public override IReadOnlyDictionary<string, string> Desired()
    {
        var all = Draft();
        var desired = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Colors.Where(c => c.IsModified))
        {
            foreach (var n in item.Def.CvarNames(SameInColorblind).Where(all.ContainsKey))
            {
                desired[n] = all[n];
            }
        }

        foreach (var f in new[] { PulseEnabled, PulseAmount, PulseSpeed, IncludeBuffer }.Where(f => f.Text != Effective(f.Name)))
        {
            desired[f.Name] = f.Text;
        }

        return desired;
    }

    private static double Num(string s) => CfgSyntax.TryParseNumber(s, out var v) ? v : 0;
}

// ======================================================================= Crosshair

public sealed partial class CrosshairToolModule : AutoexecToolModule
{
    private readonly DispatcherTimer _shot;
    private double _shotPhase;

    public CrosshairToolModule(ToolsViewModel page, CrosshairModule module)
        : base(page, module)
    {
        Visible = new SettingField(module.FindCvar("crosshair")!, "Mostrar mira", "Desactívala si prefieres jugar sin mira.", Changed);
        Alpha = new SettingField(module.FindCvar("cl_crosshair_alpha")!, "Opacidad", "0 = invisible, 255 = sólida.", Changed, 5, v => $"{v / 255 * 100:0} %");
        Thickness = new SettingField(module.FindCvar("cl_crosshair_thickness")!, "Grosor", "Grosor de las líneas en píxeles.", Changed, 0.5, v => CfgSyntax.FormatNumber(v, 1) + " px");
        Dynamic = new SettingField(module.FindCvar("cl_crosshair_dynamic")!, "Mira dinámica", "Se abre al moverte y disparar, y se cierra al apuntar quieto.", Changed);
        _color = Color.FromRgb(138, 182, 220);
        _hexInput = Swatch.Hex(_color);
        // Created stopped (that constructor overload starts the timer at once): «Simular disparo» starts it and ShotTick stops it.
        _shot = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
        _shot.Tick += (_, _) => ShotTick();
    }

    public override string ShortName => "Crosshair";
    public override bool UsesCrosshairIcon => true;
    public IReadOnlyList<Swatch> Palette => Swatch.Palette;

    public SettingField Visible { get; }
    public SettingField Alpha { get; }
    public SettingField Thickness { get; }
    public SettingField Dynamic { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewBrush))]
    private Color _color;

    [ObservableProperty]
    private string _hexInput;

    /// <summary>Extra gap while the «disparo» preview runs.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LeftArm), nameof(RightArm), nameof(TopArm), nameof(BottomArm))]
    private double _spread;

    partial void OnColorChanged(Color value)
    {
        HexInput = Swatch.Hex(value);
        Changed();
    }

    partial void OnHexInputChanged(string value)
    {
        if (Swatch.TryParseHex(value, out var c) && c != Color)
        {
            Color = c;
        }
    }

    public SolidColorBrush PreviewBrush
    {
        get
        {
            var b = new SolidColorBrush(Color.FromArgb((byte)Math.Clamp(Alpha.Value, 0, 255), Color.R, Color.G, Color.B));
            b.Freeze();
            return b;
        }
    }

    public double LineThickness => Math.Max(1, Thickness.Value * 1.5);
    private double Gap => 7 + Spread;
    public Thickness LeftArm => new(0, 0, Gap * 2 + 18, 0);
    public Thickness RightArm => new(Gap * 2 + 18, 0, 0, 0);
    public Thickness TopArm => new(0, 0, 0, Gap * 2 + 18);
    public Thickness BottomArm => new(0, Gap * 2 + 18, 0, 0);
    public bool ShowsCrosshair => Visible.IsOn;

    [RelayCommand]
    private void Pick(Swatch swatch) => Color = swatch.Color;

    [RelayCommand]
    private void SimulateShot()
    {
        _shotPhase = 0;
        _shot.Start();
    }

    private void ShotTick()
    {
        _shotPhase += 0.04;
        Spread = Dynamic.IsOn ? Math.Sin(Math.Min(_shotPhase, 1) * Math.PI) * 14 : 0;
        if (_shotPhase >= 1)
        {
            _shot.Stop();
            Spread = 0;
        }
    }

    protected override void OnDraftChanged()
    {
        OnPropertyChanged(nameof(PreviewBrush));
        OnPropertyChanged(nameof(LineThickness));
        OnPropertyChanged(nameof(ShowsCrosshair));
    }

    protected override void Fill(IReadOnlyDictionary<string, string> values)
    {
        byte Get(string n, byte d) => values.TryGetValue(n, out var raw) && CfgSyntax.TryParseNumber(raw, out var v) ? (byte)Math.Clamp(Math.Round(v), 0, 255) : d;
        Color = Color.FromRgb(Get("cl_crosshair_red", 138), Get("cl_crosshair_green", 182), Get("cl_crosshair_blue", 220));
        Visible.Set(values);
        Alpha.Set(values);
        Thickness.Set(values);
        Dynamic.Set(values);
        OnDraftChanged();
    }

    protected override Dictionary<string, string> Draft() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["crosshair"] = Visible.Text,
        ["cl_crosshair_red"] = Color.R.ToString(CultureInfo.InvariantCulture),
        ["cl_crosshair_green"] = Color.G.ToString(CultureInfo.InvariantCulture),
        ["cl_crosshair_blue"] = Color.B.ToString(CultureInfo.InvariantCulture),
        ["cl_crosshair_alpha"] = Alpha.Text,
        ["cl_crosshair_thickness"] = Thickness.Text,
        ["cl_crosshair_dynamic"] = Dynamic.Text,
    };
}

// ======================================================================= LERP

public sealed partial class LerpChoice : ObservableObject
{
    public LerpChoice(LerpPreset? preset) => Preset = preset;

    public LerpPreset? Preset { get; }
    public string Name => Preset?.Name ?? "Personalizado";
    public string Tagline => Preset?.Tagline ?? "A tu gusto";
    public string Explanation => Preset?.Explanation ?? "Ajusta tú el margen de interpolación y la tasa de actualización.";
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
    private bool _choosing;
    private bool _forceCustom;

    public LerpToolModule(ToolsViewModel page, LerpModule module)
        : base(page, module)
    {
        foreach (var p in LerpModule.Presets)
        {
            Choices.Add(new LerpChoice(p));
        }

        Choices.Add(new LerpChoice(null));
        InterpMs = new SettingField(new CvarDef("@interp_ms", SettingKind.Whole, 0, 100, "0"), "Margen fijo (cl_interp)", "0 = lo decide el servidor; más alto = más suave y más retraso.", Changed, 1, v => $"{v:0} ms");
        Ratio = new SettingField(module.FindCvar(LerpModule.Ratio)!, "Paquetes de margen (cl_interp_ratio)", "1 = mínimo retraso; 2 = tolera perder un paquete.", Changed, 1, v => v.ToString("0", CultureInfo.InvariantCulture));
        UpdateRate = new SettingField(module.FindCvar(LerpModule.UpdateRate)!, "Actualizaciones por segundo", "cl_updaterate y cl_cmdrate. Cada servidor lo limita a su máximo.", Changed, 10, v => v.ToString("0", CultureInfo.InvariantCulture));
        Rate = 100000;
    }

    public override string ShortName => "LERP";
    public ObservableCollection<LerpChoice> Choices { get; } = [];

    public SettingField InterpMs { get; }
    public SettingField Ratio { get; }
    public SettingField UpdateRate { get; }

    private int Rate { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustom), nameof(Explanation))]
    private LerpChoice? _selected;

    public bool IsCustom => Selected?.Preset is null;
    public string Explanation => Selected?.Explanation ?? string.Empty;

    public ObservableCollection<LerpBar> Bars { get; } = [];

    [ObservableProperty]
    private string _valuesText = string.Empty;

    [RelayCommand]
    private void Choose(LerpChoice choice)
    {
        _forceCustom = choice.Preset is null;
        if (choice.Preset is { } p)
        {
            _choosing = true;
            try
            {
                WithoutNotifications(() => Fill(p.Values));
            }
            finally
            {
                _choosing = false;
            }
        }

        MarkSelected(choice);
        Changed();
    }

    private void MarkSelected(LerpChoice choice)
    {
        foreach (var c in Choices)
        {
            c.IsSelected = c == choice;
        }

        Selected = choice;
    }

    protected override void OnDraftChanged()
    {
        Bars.Clear();
        var interp = InterpMs.Value / 1000;
        foreach (var tick in new[] { 30, 60, 100 })
        {
            var ms = LerpModule.EffectiveLerpMs(interp, Ratio.Value, UpdateRate.Value, tick);
            Bars.Add(new LerpBar($"Servidor de {tick} tick", ms, Math.Clamp(ms / 110 * 260, 6, 260)));
        }

        var d = Draft();
        ValuesText = string.Join("   ", d.Select(kv => $"{kv.Key} {kv.Value}"));
        if (!_choosing)
        {
            var match = _forceCustom ? null : LerpModule.Match(d);
            MarkSelected(Choices.First(c => c.Preset == match));
        }
    }

    protected override void Fill(IReadOnlyDictionary<string, string> values)
    {
        var interp = values.TryGetValue(LerpModule.Interp, out var i) && CfgSyntax.TryParseNumber(i, out var iv) ? iv : 0.1;
        InterpMs.Value = Math.Clamp(Math.Round(interp * 1000), 0, 100);
        Ratio.Set(values);
        UpdateRate.Set(values);
        Rate = values.TryGetValue(LerpModule.Rate, out var r) && CfgSyntax.TryParseNumber(r, out var rv) ? (int)Math.Clamp(rv, 10000, 100000) : 10000;
        if (!_choosing)
        {
            _forceCustom = false;
        }

        OnDraftChanged();
    }

    protected override Dictionary<string, string> Draft() => new(StringComparer.OrdinalIgnoreCase)
    {
        [LerpModule.Interp] = Module.FindCvar(LerpModule.Interp)!.Format(InterpMs.Value / 1000),
        [LerpModule.Ratio] = Ratio.Text,
        [LerpModule.UpdateRate] = UpdateRate.Text,
        [LerpModule.CmdRate] = UpdateRate.Text,
        [LerpModule.Rate] = Rate.ToString(CultureInfo.InvariantCulture),
    };
}

// ======================================================================= Simple modules

/// <summary>A module that is just a list of fields (FPS, Imagen, Audio, part of Controles).</summary>
public abstract class FieldsToolModule : AutoexecToolModule
{
    protected FieldsToolModule(ToolsViewModel page, AutoexecModule module)
        : base(page, module)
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

        OnDraftChanged();
    }

    protected override Dictionary<string, string> Draft() => Fields.ToDictionary(f => f.Name, f => f.Text, StringComparer.OrdinalIgnoreCase);
}

public sealed record FpsChoice(string Label, int Value, string Hint);

public sealed partial class FpsToolModule : FieldsToolModule
{
    public FpsToolModule(ToolsViewModel page, FpsModule module)
        : base(page, module)
    {
        FpsMax = Add("fps_max", "Límite de FPS", "0 = sin límite. Por encima de tu monitor no se ve más fluido, pero calienta más la gráfica.", 1, v => v == 0 ? "Sin límite" : $"{v:0} FPS");
        ShowFps = Add("cl_showfps", "Contador de FPS", "Muestra los FPS arriba a la izquierda.", 1, v => v switch { 0 => "Oculto", 1 => "FPS", _ => "FPS suavizado" });
    }

    public override string ShortName => "FPS";
    public SettingField FpsMax { get; }
    public SettingField ShowFps { get; }

    public IReadOnlyList<FpsChoice> Limits { get; } =
    [
        new("60", 60, "Portátiles, menos calor"),
        new("144", 144, "Monitores de 144 Hz"),
        new("240", 240, "Monitores de 240 Hz"),
        new("300", 300, "Valor del juego"),
        new("Sin límite", 0, "Máximo que dé tu PC"),
    ];

    [RelayCommand]
    private void SetLimit(FpsChoice choice) => FpsMax.Value = choice.Value;

    /// <summary>Common «FPS boost» commands EITOX leaves out, and why.</summary>
    public IReadOnlyList<string> LeftOut { get; } =
    [
        "Comandos de precarga, caché, memoria o hilos (mat_queue_mode, cl_forcepreload, snd_mixahead…): dependen del PC y pueden causar tirones difíciles de diagnosticar.",
        "Quitar sombras, agua, cielo o efectos (r_shadows, r_3dsky…): cambian lo que ves y la mejora depende de cada mapa y equipo.",
        "Tus propios comandos de rendimiento se conservan tal cual en el autoexec.",
    ];
}

public sealed class ImageToolModule : FieldsToolModule
{
    public ImageToolModule(ToolsViewModel page, ImageModule module)
        : base(page, module)
    {
        Gamma = Add("mat_monitorgamma", "Brillo (gamma)", "Valores bajos aclaran la imagen; es el mismo ajuste que el brillo del menú de opciones.", 0.05, v => CfgSyntax.FormatNumber(v, 2));
        Fov = Add("fov_desired", "Campo de visión", "Cuánto ves a los lados. El juego admite de 75 a 120.", 1, v => $"{v:0}°");
        ViewModel = Add("cl_viewmodelfovsurvivor", "Distancia de brazos y arma", "Más alto = el arma se ve más pequeña y alejada.", 1, v => $"{v:0}");
    }

    public SettingField Gamma { get; }
    public SettingField Fov { get; }
    public SettingField ViewModel { get; }

    /// <summary>Half the FOV angle, for the top-down preview.</summary>
    public double HalfFov => Fov.Value / 2;

    /// <summary>Gamma 1.6 is the brightest; the preview overlay darkens as gamma rises.</summary>
    public double GammaShade => (Gamma.Value - 1.6) / 1.0 * 0.55;

    public double WeaponScale => 1.25 - ((ViewModel.Value - 45) / 45 * 0.6);

    protected override void OnDraftChanged()
    {
        OnPropertyChanged(nameof(HalfFov));
        OnPropertyChanged(nameof(GammaShade));
        OnPropertyChanged(nameof(WeaponScale));
    }
}

public sealed class AudioToolModule : FieldsToolModule
{
    public AudioToolModule(ToolsViewModel page, AudioModule module)
        : base(page, module)
    {
        Add("volume", "Volumen general", "Igual que el volumen del menú de opciones.", 0.05, Percent);
        Add("snd_musicvolume", "Música", "Volumen de la música del juego.", 0.05, Percent);
        Add("voice_enable", "Chat de voz", "Escuchar y hablar por voz.");
        Add("voice_scale", "Volumen de voz", "Volumen de los demás jugadores.", 0.05, Percent);
    }

    private static string Percent(double v) => $"{v * 100:0} %";
}

public sealed partial class ControlsToolModule : FieldsToolModule
{
    public ControlsToolModule(ToolsViewModel page, ControlsModule module)
        : base(page, module)
    {
        RawInput = Add("m_rawinput", "Entrada directa del ratón", "Lee el ratón sin la aceleración de Windows (m_rawinput).");
        Add("sensitivity", "Sensibilidad", "La misma sensibilidad del menú de opciones.", 0.05, v => CfgSyntax.FormatNumber(v, 2));
    }

    public SettingField RawInput { get; }

    [ObservableProperty]
    private bool _nullMovement;

    [ObservableProperty]
    private string _keysText = "W · A · S · D";

    partial void OnNullMovementChanged(bool value) => Changed();

    public override void Load(AutoexecSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var keys = ControlsModule.MovementKeys(snapshot.Document);
        KeysText = string.Join(" · ", ControlsModule.Directions.Select(d => SourceKeys.Display(keys[d.Alias])));
        base.Load(snapshot);
    }

    protected override void Fill(IReadOnlyDictionary<string, string> values)
    {
        base.Fill(values);
        NullMovement = values.TryGetValue(ControlsModule.NullMovement, out var nm) && nm == "1";
    }

    protected override Dictionary<string, string> Draft()
    {
        var d = base.Draft();
        d[ControlsModule.NullMovement] = NullMovement ? "1" : "0";
        return d;
    }

    protected override string GameDefault(string key) => key == ControlsModule.NullMovement ? "0" : base.GameDefault(key);

    protected override bool ComputePending() =>
        Fields.Any(f => f.Text != Effective(f.Name)) || NullMovement != (FileValues.TryGetValue(ControlsModule.NullMovement, out var v) && v == "1");
}

// ======================================================================= Binds

public sealed record BindActionOption(BindAction Action, string Label, bool NeedsText, string Placeholder)
{
    // The themed ComboBox shows the selected item through ToString().
    public override string ToString() => Label;
}

public sealed partial class BindRow : ObservableObject
{
    private readonly Action _changed;

    public BindRow(string key, BindAction action, string text, Action changed)
    {
        Key = key;
        _action = BindsToolModule.Actions.First(a => a.Action == action);
        _text = text;
        _changed = changed;
    }

    public string Key { get; }
    public string KeyDisplay => SourceKeys.Display(Key);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedsText))]
    private BindActionOption _action;

    [ObservableProperty]
    private string _text;

    [ObservableProperty]
    private string _warning = string.Empty;

    public bool NeedsText => Action.NeedsText;

    partial void OnActionChanged(BindActionOption value) => _changed();

    partial void OnTextChanged(string value) => _changed();

    public string Command => new BindEntry(Key, Action.Action, Text.Trim()).Command;
}

public sealed partial class BindsToolModule : AutoexecToolModule
{
    public static readonly IReadOnlyList<BindActionOption> Actions =
    [
        new(BindAction.TeamMessage, "Mensaje al equipo", true, "Ej.: Mis back"),
        new(BindAction.AllMessage, "Mensaje a todos", true, "Ej.: gg"),
        new(BindAction.ThirdPerson, "Cámara en tercera persona", false, string.Empty),
        new(BindAction.Command, "Comando de consola", true, "Ej.: disconnect"),
    ];

    private HashSet<string> _movementKeys = [];

    public BindsToolModule(ToolsViewModel page, BindsModule module)
        : base(page, module)
    {
        _newAction = Actions[0];
    }

    public override string ShortName => "Binds";
    public ObservableCollection<BindRow> Rows { get; } = [];
    public IReadOnlyList<BindActionOption> ActionOptions => Actions;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NewKeyDisplay))]
    [NotifyCanExecuteChangedFor(nameof(AddBindCommand))]
    private string _newKey = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NewNeedsText), nameof(NewPlaceholder))]
    [NotifyCanExecuteChangedFor(nameof(AddBindCommand))]
    private BindActionOption _newAction;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddBindCommand))]
    private string _newText = string.Empty;

    [ObservableProperty]
    private string _newKeyWarning = string.Empty;

    public string NewKeyDisplay => NewKey.Length == 0 ? "Pulsa una tecla…" : SourceKeys.Display(NewKey);
    public bool NewNeedsText => NewAction.NeedsText;
    public string NewPlaceholder => NewAction.Placeholder;

    partial void OnNewKeyChanged(string value)
    {
        var k = SourceKeys.Normalize(value);
        NewKeyWarning = k.Length == 0 ? string.Empty
            : _movementKeys.Contains(k) ? $"{SourceKeys.Display(k)} se usa para moverte (null movement)."
            : Rows.Any(r => r.Key == k) ? $"{SourceKeys.Display(k)} ya tiene un bind: se reemplazará."
            : string.Empty;
    }

    /// <summary>Called by the key-capture box with a Source key name.</summary>
    public void CaptureKey(string key) => NewKey = SourceKeys.IsValid(key) ? SourceKeys.Normalize(key) : string.Empty;

    private bool CanAdd() => NewKey.Length > 0 && (!NewAction.NeedsText || NewText.Trim().Length > 0);

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void AddBind()
    {
        var existing = Rows.FirstOrDefault(r => r.Key == NewKey);
        if (existing is not null)
        {
            Rows.Remove(existing);
        }

        Rows.Add(new BindRow(NewKey, NewAction.Action, NewAction.NeedsText ? NewText.Trim() : string.Empty, Changed));
        NewKey = string.Empty;
        NewText = string.Empty;
        Changed();
    }

    [RelayCommand]
    private void RemoveBind(BindRow row)
    {
        Rows.Remove(row);
        Changed();
    }

    public override void Load(AutoexecSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _movementKeys = ControlsModule.IsNullMovementActive(snapshot.Document)
            ? ControlsModule.MovementKeys(snapshot.Document).Values.ToHashSet(StringComparer.OrdinalIgnoreCase)
            : [];
        base.Load(snapshot);
    }

    protected override void Fill(IReadOnlyDictionary<string, string> values)
    {
        Rows.Clear();
        foreach (var (k, command) in values.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            var key = BindsModule.KeyOf(k);
            var entry = BindEntry.FromCommand(key, command);
            Rows.Add(new BindRow(key, entry.Action, entry.Text, Changed));
        }
    }

    protected override Dictionary<string, string> Draft() =>
        Rows.ToDictionary(r => BindsModule.Prefix + r.Key, r => r.Command, StringComparer.OrdinalIgnoreCase);

    public override IReadOnlyDictionary<string, string> Desired() => Draft();

    protected override bool ComputePending()
    {
        var d = Draft();
        return !AutoexecCatalog.SameSettings(d, FileValues);
    }

    protected override void OnDraftChanged()
    {
        foreach (var r in Rows)
        {
            r.Warning = _movementKeys.Contains(r.Key) ? "Esta tecla también se usa para moverte."
                : r.NeedsText && r.Text.Contains(';', StringComparison.Ordinal) && r.Action.Action != BindAction.Command ? "Quita el «;»: el juego lo tomaría como otro comando."
                : r.Text.Contains('"', StringComparison.Ordinal) ? "Las comillas no se pueden usar en un bind."
                : string.Empty;
        }
    }

    protected override void LoadDefaults()
    {
        // Binds have no «game values»: the button just clears the draft.
        Rows.Clear();
        Changed();
    }
}

// ======================================================================= Infected vision

public sealed record VisionFileRow(string Name, string StateText, bool Present);

public sealed partial class InfectedVisionToolModule : ToolModuleViewModel
{
    public InfectedVisionToolModule(ToolsViewModel page)
        : base(page)
    {
    }

    public override string Id => "vision";
    public override string Name => "Visión de infectado";
    public override string Summary => "Quita el filtro naranja al jugar como infectado.";
    public override string Glyph => "";
    public override bool IsAutoexecModule => false;

    public ObservableCollection<VisionFileRow> Files { get; } = [];

    [ObservableProperty]
    private string _folder = string.Empty;

    [ObservableProperty]
    private string _detail = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveFilterCommand), nameof(RestoreCommand))]
    private InfectedVisionState _visionState;

    [ObservableProperty]
    private string _modsNote = string.Empty;

    public bool CanRemove => VisionState is InfectedVisionState.Original or InfectedVisionState.Partial;
    public bool CanRestore => VisionState is InfectedVisionState.FilterRemoved or InfectedVisionState.Partial;

    [RelayCommand(CanExecute = nameof(CanRemove))]
    private Task RemoveFilter() => Page.SetVisionAsync(remove: true);

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private Task Restore() => Page.SetVisionAsync(remove: false);

    public void Show(InfectedVisionStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        VisionState = status.State;
        Folder = status.Folder;
        Files.Clear();
        foreach (var t in status.Tables)
        {
            Files.Add(new VisionFileRow(t.Name,
                t.Present ? "Original (filtro activo)" : t.RenamedPath is { } r ? $"Desactivado → {System.IO.Path.GetFileName(r)}" : "No existe",
                t.Present));
        }

        (StateText, Tone, Detail) = status.State switch
        {
            InfectedVisionState.Original => ("Filtro activo", ToolTone.Dim, "El juego usa sus filtros de color al jugar como infectado (naranja) y como fantasma (azul)."),
            InfectedVisionState.FilterRemoved => ("Filtro quitado", ToolTone.Ok, "Al jugar como infectado ves los colores normales del mapa."),
            InfectedVisionState.Partial => ("Incompleto", ToolTone.Warn, "Solo una parte de los archivos está desactivada. Quita el filtro de nuevo o restáuralo para dejarlo coherente."),
            _ => ("Archivos no encontrados", ToolTone.Warn, "No se encuentran las tablas de color en materials\\correction. Verifica los archivos del juego en Steam."),
        };
        ModsNote = status.ModsOverriding.Count > 0
            ? $"Tu paquete de mods también incluye estas tablas ({status.ModsOverriding.Count}). Mientras esté instalado, el juego usa las del paquete."
            : string.Empty;
        SetOn(status.State == InfectedVisionState.FilterRemoved);
        OnPropertyChanged(nameof(CanRemove));
        OnPropertyChanged(nameof(CanRestore));
    }

    public override void DiscardDraft()
    {
    }
}
