using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.Config.Autoexec;
using ModLoader.Core;

namespace ModLoader.App.ViewModels;

public sealed record BindActionOption(BindAction Action, string Label, string Placeholder)
{
    public bool IsPhrase => Action is BindAction.TeamMessage or BindAction.AllMessage;
    public bool NeedsText => Action != BindAction.ThirdPerson;

    // The themed ComboBox shows the selected item through ToString().
    public override string ToString() => Label;
}

/// <summary>A key and what it does.</summary>
public sealed partial class BindRow : ObservableObject
{
    private readonly BindsToolModule _owner;

    public BindRow(BindsToolModule owner, string key, BindActionOption action, string text)
    {
        _owner = owner;
        _key = key;
        _action = action;
        _text = text;
    }

    [ObservableProperty]
    private string _key;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedsText), nameof(Placeholder), nameof(ToEverybody))]
    private BindActionOption _action;

    [ObservableProperty]
    private string _text;

    /// <summary>What this key did before, or what is missing.</summary>
    [ObservableProperty]
    private string _warning = string.Empty;

    public bool NeedsText => Action.NeedsText;
    public string Placeholder => Action.Placeholder;

    /// <summary>The infected read it too; if not, only the team.</summary>
    public bool ToEverybody
    {
        get => Action.Action == BindAction.AllMessage;
        set => Action = BindsToolModule.For(value ? BindAction.AllMessage : BindAction.TeamMessage);
    }

    /// <summary>It can be written: it has its key and its text.</summary>
    public bool IsComplete => Key.Length > 0 && (!NeedsText || Text.Trim().Length > 0);

    public string Command => new BindEntry(Key, Action.Action, Text.Trim()).Command;

    partial void OnKeyChanged(string? oldValue, string newValue) => _owner.Moved(this, oldValue ?? string.Empty);

    partial void OnActionChanged(BindActionOption value) => OnTextChanged(Text);

    /// <summary>In a phrase, quotes would end it and «;» would start another command: they become what a person would read the same.</summary>
    partial void OnTextChanged(string value)
    {
        var clean = value.Replace('"', '\'').Replace(';', Action.IsPhrase ? ',' : ';');
        if (clean != value)
        {
            Text = clean;
            return;
        }

        _owner.RowChanged();
    }
}

/// <summary>A phrase to add with one press.</summary>
public sealed partial class ReadyPhrase(string text) : ObservableObject
{
    public string Text { get; } = text;

    /// <summary>A key says it already.</summary>
    [ObservableProperty]
    private bool _isUsed;
}

/// <summary>
/// «Frases»: things to say with one key. EITOX looks for a free one, so nobody has to know which are taken. «Todas las opciones»
/// also binds commands.
/// </summary>
public sealed partial class BindsToolModule : AutoexecToolModule
{
    public static readonly IReadOnlyList<BindActionOption> Actions =
    [
        new(BindAction.TeamMessage, Lang.T("Decir a tu equipo"), Lang.T("Ej.: ¡Vienen por atrás!")),
        new(BindAction.AllMessage, Lang.T("Decir a todos"), Lang.T("Ej.: gg")),
        new(BindAction.ThirdPerson, Lang.T("Cámara en tercera persona"), string.Empty),
        new(BindAction.Command, Lang.T("Comando"), Lang.T("Ej.: disconnect")),
    ];

    private HashSet<string> _movementKeys = [];
    private IReadOnlyDictionary<string, string> _gameKeys = new Dictionary<string, string>();
    private bool _swapping;

    public BindsToolModule(ToolsViewModel page, BindsModule module)
        : base(page, module, "frases")
    {
    }

    public override string PreviewNote => Lang.T("Así lo leerá tu equipo");

    public ObservableCollection<BindRow> Rows { get; } = [];

    /// <summary>The rows that say something; the easy view shows only these.</summary>
    public IReadOnlyList<BindRow> PhraseRows => [.. Rows.Where(r => r.Action.IsPhrase)];

    /// <summary>«Tienes 3 teclas más con comandos…», in the easy view.</summary>
    public string OthersText => (Rows.Count - PhraseRows.Count) switch
    {
        0 => string.Empty,
        1 => Lang.T("Tienes otra tecla con un comando: está en «Todas las opciones»."),
        var n => Lang.F($"Tienes {n} teclas más con comandos: están en «Todas las opciones»."),
    };

    public IReadOnlyList<ReadyPhrase> Phrases { get; } =
    [
        new(Lang.T("¡Gracias!")), new(Lang.T("¡Vienen por atrás!")), new(Lang.T("Necesito curarme")), new(Lang.T("¡Espérenme!")), new(Lang.T("¡Tank!")), new(Lang.T("¡Cuidado, Witch!")),
        new(Lang.T("Tengo pastillas")), new(Lang.T("Aquí hay un botiquín")), new(Lang.T("¡Todos juntos!")), new(Lang.T("¡Vámonos ya!")), new(Lang.T("Lo siento, fui yo")), new(Lang.T("¡Buena partida!")),
    ];

    /// <summary>The last phrase touched, for the chat of the preview.</summary>
    [ObservableProperty]
    private string _said = string.Empty;

    public static BindActionOption For(BindAction action) => Actions.First(a => a.Action == action);

    /// <summary>One press puts the phrase on a free key; another one takes it off.</summary>
    [RelayCommand]
    private void Toggle(ReadyPhrase phrase)
    {
        if (Rows.FirstOrDefault(r => r.Action.IsPhrase && r.Text.Trim() == phrase.Text) is { } row)
        {
            Rows.Remove(row);
        }
        else
        {
            Rows.Add(new BindRow(this, FreeKey(), Actions[0], phrase.Text));
            Said = phrase.Text;
        }

        Changed();
    }

    /// <summary>An empty row to write in.</summary>
    [RelayCommand]
    private void AddRow()
    {
        Rows.Add(new BindRow(this, FreeKey(), Actions[0], string.Empty));
        Changed();
    }

    [RelayCommand]
    private void RemoveRow(BindRow row)
    {
        Rows.Remove(row);
        Changed();
    }

    private string FreeKey() => SourceKeys.FirstFree(_gameKeys.Keys.Concat(_movementKeys).Concat(Rows.Select(r => r.Key))) ?? string.Empty;

    /// <summary>A row changed its key: if another one had it, that one takes the key this row leaves.</summary>
    internal void Moved(BindRow row, string before)
    {
        if (!_swapping && row.Key.Length > 0 && Rows.FirstOrDefault(r => r != row && r.Key == row.Key) is { } other)
        {
            _swapping = true;
            other.Key = before;
            _swapping = false;
        }

        RowChanged(row);
    }

    internal void RowChanged(BindRow? row = null)
    {
        Changed();
        if (row?.Action.IsPhrase == true)
        {
            Said = row.Text;
        }
    }

    public override void Load(AutoexecSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _gameKeys = snapshot.GameKeys;
        _movementKeys = ControlsModule.IsNullMovementActive(snapshot.Document)
            ? ControlsModule.MovementKeys(snapshot.Document).Values.ToHashSet(StringComparer.OrdinalIgnoreCase)
            : [];
        base.Load(snapshot);
        Said = PhraseRows.Count > 0 ? PhraseRows[0].Text : Phrases[0].Text;
    }

    protected override void Fill(IReadOnlyDictionary<string, string> values)
    {
        Rows.Clear();
        foreach (var (setting, command) in values.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            var entry = BindEntry.FromCommand(BindsModule.KeyOf(setting), command);
            Rows.Add(new BindRow(this, entry.Key, For(entry.Action), entry.Text));
        }
    }

    protected override Dictionary<string, string> Draft() =>
        Rows.Where(r => r.IsComplete).ToDictionary(r => BindsModule.Prefix + r.Key, r => r.Command, StringComparer.OrdinalIgnoreCase);

    public override IReadOnlyDictionary<string, string> Desired() => Draft();

    protected override bool ComputePending() => !AutoexecCatalog.SameSettings(Draft(), FileValues);

    protected override bool ComputeUntouched() => Rows.Count == 0;

    protected override void OnDraftChanged()
    {
        foreach (var row in Rows)
        {
            row.Warning = Warn(row);
        }

        foreach (var phrase in Phrases)
        {
            phrase.IsUsed = Rows.Any(r => r.Action.IsPhrase && r.Text.Trim() == phrase.Text);
        }

        OnPropertyChanged(nameof(PhraseRows));
        OnPropertyChanged(nameof(OthersText));
    }

    private string Warn(BindRow row)
    {
        if (row.Key.Length == 0)
        {
            return Lang.T("Elige una tecla: las cómodas ya están ocupadas.");
        }

        var display = Lang.T(SourceKeys.Display(row.Key));
        if (_movementKeys.Contains(row.Key))
        {
            return Lang.F($"{display} es para moverte. Mejor elige otra.");
        }

        // What the game says of a key the file already gives is only what the file told it.
        return FileValues.ContainsKey(BindsModule.Prefix + row.Key) || !_gameKeys.TryGetValue(row.Key, out var now) || now == row.Command ? string.Empty
            : Lang.Show(SourceKeys.DescribeUse(now)) is { } use ? Lang.F($"{display} es para {use}. Dejará de servir para eso.")
            : Lang.F($"{display} ya hace otra cosa en tu juego. Dejará de hacerla.");
    }
}
