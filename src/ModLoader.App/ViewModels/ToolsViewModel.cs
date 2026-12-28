using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.Config;
using ModLoader.Config.Autoexec;

namespace ModLoader.App.ViewModels;

public enum LineTone
{
    Plain,
    Comment,
    Code,
    Disabled,
    Block,
    NotInGame,
}

/// <summary>One line of the autoexec as the right-hand panel shows it.</summary>
public sealed partial class AutoexecLineViewModel : ObservableObject
{
    public AutoexecLineViewModel(int number, string name, string rest, string comment, LineTone tone, string? owner, bool changed)
    {
        Number = number;
        Name = name;
        Rest = rest;
        Comment = comment;
        Tone = tone;
        Owner = owner;
        IsChanged = changed;
    }

    public int Number { get; }
    public string Name { get; }
    public string Rest { get; }
    public string Comment { get; }
    public LineTone Tone { get; }

    /// <summary>Module that owns the line (null: the user's own content).</summary>
    public string? Owner { get; }

    /// <summary>Changed by the last write from EITOX.</summary>
    public bool IsChanged { get; }

    [ObservableProperty]
    private bool _isHighlighted;
}

public sealed record BackupChoice(string Id, string Text, bool IsOriginal);

public sealed record ImportGroup(string Module, int Count)
{
    public string Text => $"{Module}: {Count} ajuste{(Count == 1 ? string.Empty : "s")}";
}

/// <summary>
/// «Herramientas»: a visual autoexec builder. Left, what to configure; centre, how (module cards with a live preview
/// and Aplicar/Cancelar); right, the real autoexec.cfg, with the lines of the selected module highlighted.
/// </summary>
public sealed partial class ToolsViewModel : PageViewModel
{
    private readonly AutoexecCatalog _catalog = new();
    private AutoexecSnapshot? _snapshot;
    private bool _commandsRequested;
    private ImportAnalysis? _import;

    public ToolsViewModel(AppState state)
        : base(state)
    {
        Vision = new InfectedVisionToolModule(this);
        Modules =
        [
            new CrosshairToolModule(this, _catalog.Crosshair),
            new GlowsToolModule(this, _catalog.Glows),
            new BindsToolModule(this, _catalog.Binds),
            new LerpToolModule(this, _catalog.Lerp),
            new FpsToolModule(this, _catalog.Fps),
            new ControlsToolModule(this, _catalog.Controls),
            new ImageToolModule(this, _catalog.Image),
            new AudioToolModule(this, _catalog.Audio),
            Vision,
        ];
        _selectedModule = Modules[0];
        Modules[0].IsSelected = true;
        Modules[0].IsExpanded = true;
    }

    public override string Title => "Personalizar";
    public override string Sprite => "menu/personalizar";
    public override string Glyph => "";

    public IReadOnlyList<ToolModuleViewModel> Modules { get; }
    public InfectedVisionToolModule Vision { get; }

    /// <summary>Raised when the view should bring a module card (and its first autoexec line) into view.</summary>
    public event Action<ToolModuleViewModel, int?>? FocusRequested;

    [ObservableProperty]
    private ToolModuleViewModel _selectedModule;

    partial void OnSelectedModuleChanged(ToolModuleViewModel value)
    {
        foreach (var m in Modules)
        {
            m.IsSelected = m == value;
        }

        value.IsExpanded = true;
        HighlightLines();
        FocusRequested?.Invoke(value, Lines.FirstOrDefault(l => l.IsHighlighted)?.Number);
    }

    public ObservableCollection<AutoexecLineViewModel> Lines { get; } = [];

    [ObservableProperty]
    private bool _hasGame;

    [ObservableProperty]
    private string _fileSummary = string.Empty;

    [ObservableProperty]
    private string _externalChange = string.Empty;

    [ObservableProperty]
    private string _notInGameSummary = string.Empty;

    public ObservableCollection<string> NotInGame { get; } = [];

    [ObservableProperty]
    private string _selectionHint = string.Empty;

    [ObservableProperty]
    private int _pendingCount;

    /// <summary>The autoexec file next to the controls: hidden until somebody asks for it (DU9, technical things under «Ver detalles»).</summary>
    [ObservableProperty]
    private bool _showFile;

    // ---------- manual editing ----------

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveManualCommand), nameof(DiscardManualCommand))]
    private bool _manualEdit;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveManualCommand), nameof(DiscardManualCommand))]
    private string _manualText = string.Empty;

    public bool ManualDirty => ManualEdit && _snapshot is not null && ManualText != _snapshot.Text;

    partial void OnManualEditChanged(bool value)
    {
        if (value && _snapshot is not null)
        {
            ManualText = _snapshot.Text;
        }
        else if (!value && _snapshot is not null && ManualText != _snapshot.Text)
        {
            if (Dialogs.Confirm("Cambios sin guardar", "¿Tirar lo que escribiste a mano?"))
            {
                ManualText = _snapshot.Text;
            }
            else
            {
                Application.Current?.Dispatcher.BeginInvoke(() => ManualEdit = true);
            }
        }

        OnPropertyChanged(nameof(ManualDirty));
    }

    partial void OnManualTextChanged(string value) => OnPropertyChanged(nameof(ManualDirty));

    // ---------- backups / import ----------

    public ObservableCollection<BackupChoice> BackupChoices { get; } = [];

    [ObservableProperty]
    private bool _backupsOpen;

    [ObservableProperty]
    private bool _canRestoreManaged;

    [ObservableProperty]
    private bool _importOpen;

    [ObservableProperty]
    private string _importTitle = string.Empty;

    [ObservableProperty]
    private string _importSummary = string.Empty;

    public ObservableCollection<ImportGroup> ImportRecognized { get; } = [];
    public ObservableCollection<string> ImportForeign { get; } = [];
    public ObservableCollection<string> ImportConflicts { get; } = [];
    public ObservableCollection<string> ImportNotInGame { get; } = [];

    // ================================================================== lifecycle

    public override void OnHidden() => Modules.OfType<GlowsToolModule>().First().SetAnimating(false);

    public override async Task OnShownAsync()
    {
        Modules.OfType<GlowsToolModule>().First().SetAnimating(true);
        HasGame = Context.GameServices is not null;
        if (!HasGame)
        {
            FileSummary = "No encontramos Left 4 Dead 2. Dinos dónde está en «Ajustes».";
            return;
        }

        await ReloadAsync();
        if (!_commandsRequested)
        {
            _commandsRequested = true;
            var service = Context.RequireGame().Autoexec;
            await Task.Run(service.LoadGameCommands);
            await ReloadAsync();
        }
    }

    /// <summary>Opens the page on a module (from the home cards); null keeps the current one.</summary>
    public void Focus(string? moduleId)
    {
        if (moduleId is not null && Modules.FirstOrDefault(m => m.Id == moduleId) is { } m)
        {
            SelectedModule = m;
        }
    }

    [RelayCommand]
    private Task Reload() => ReloadAsync();

    private async Task ReloadAsync()
    {
        if (Context.GameServices is not { } gs)
        {
            return;
        }

        AutoexecSnapshot? snap = null;
        InfectedVisionStatus? vision = null;
        await RunAsync("Leyendo tus ajustes", () =>
        {
            snap = gs.Autoexec.Read();
            vision = gs.InfectedVision.Status();
        });
        if (snap is not null)
        {
            Show(snap, markChanges: false);
        }

        if (vision is not null)
        {
            Vision.Show(vision);
        }
    }

    private void Show(AutoexecSnapshot snap, bool markChanges)
    {
        var previous = markChanges && _snapshot is not null ? _snapshot.Document.Lines.Select(l => l.Text).ToHashSet(StringComparer.Ordinal) : null;
        _snapshot = snap;
        foreach (var m in Modules.Where(m => m.IsAutoexecModule))
        {
            m.Load(snap);
        }

        var notInGame = snap.Analysis.NotInGame.Select(n => n.Line).ToHashSet();
        Lines.Clear();
        foreach (var line in snap.Document.Lines)
        {
            Lines.Add(ToLine(line, notInGame.Contains(line.Index), previous is not null && !previous.Contains(line.Text) && line.Kind != CfgLineKind.Blank));
        }

        var analysis = snap.Analysis;
        var owned = Lines.Count(l => l.Owner is not null);
        FileSummary = !snap.Exists
            ? "Está vacío: se llena cuando guardas algo."
            : $"{Lines.Count} líneas: {owned} de EITOX y {analysis.Foreign.Count} comandos tuyos, que no se tocan";
        ExternalChange = snap.ChangedOutsideEitox
            ? "Cambió fuera de EITOX. Aquí ves cómo está ahora."
            : string.Empty;
        NotInGame.Clear();
        foreach (var n in analysis.NotInGame)
        {
            NotInGame.Add($"Línea {n.Line + 1}: {n.Text}");
        }

        NotInGameSummary = analysis.NotInGame.Count == 0 ? string.Empty
            : $"{analysis.NotInGame.Count} línea{(analysis.NotInGame.Count == 1 ? string.Empty : "s")} que el juego no entiende. EITOX no las toca.";
        if (!ManualEdit)
        {
            ManualText = snap.Text;
        }

        CanRestoreManaged = Context.GameServices?.Autoexec.HasManagedCopy == true;
        HighlightLines();
        OnDraftChanged();
    }

    private AutoexecLineViewModel ToLine(CfgLine line, bool notInGame, bool changed)
    {
        var owner = line.Kind is CfgLineKind.Code or CfgLineKind.Disabled && line.Statements.Count > 0
            ? _catalog.OwnerOf(new CfgCommand(line, line.Statements[0]))?.Id
            : line.Block is { } b && b.StartsWith(AutoexecDocument.EitoxPrefix, StringComparison.Ordinal) ? b[AutoexecDocument.EitoxPrefix.Length..] : null;
        switch (line.Kind)
        {
            case CfgLineKind.Code when line.Statements.Count > 0:
                var first = line.Statements[0].Tokens[0];
                var codeEnd = line.CommentStart < 0 ? line.Text.Length : line.CommentStart;
                var nameEnd = first.Start + first.Length;
                return new AutoexecLineViewModel(line.Index + 1, line.Text[..nameEnd], line.Text[nameEnd..codeEnd], line.CommentStart < 0 ? string.Empty : line.Text[line.CommentStart..],
                    notInGame ? LineTone.NotInGame : LineTone.Code, owner, changed);
            case CfgLineKind.Disabled or CfgLineKind.Removed:
                return new AutoexecLineViewModel(line.Index + 1, string.Empty, string.Empty, line.Text, LineTone.Disabled, owner, changed);
            case CfgLineKind.BlockBegin or CfgLineKind.BlockEnd:
                return new AutoexecLineViewModel(line.Index + 1, string.Empty, string.Empty, line.Text, LineTone.Block, owner, changed);
            case CfgLineKind.Comment:
                return new AutoexecLineViewModel(line.Index + 1, string.Empty, string.Empty, line.Text, LineTone.Comment, null, changed);
            default:
                return new AutoexecLineViewModel(line.Index + 1, string.Empty, line.Text, string.Empty, LineTone.Plain, null, false);
        }
    }

    private void HighlightLines()
    {
        var id = SelectedModule.Id;
        foreach (var l in Lines)
        {
            l.IsHighlighted = l.Owner == id;
        }

        var count = Lines.Count(l => l.IsHighlighted);
        SelectionHint = !SelectedModule.IsAutoexecModule
            ? $"{SelectedModule.Name} no usa este archivo."
            : count == 0 ? $"{SelectedModule.Name} todavía no tiene nada aquí."
            : $"{count} línea{(count == 1 ? string.Empty : "s")} de {SelectedModule.Name} resaltada{(count == 1 ? string.Empty : "s")}.";
    }

    /// <summary>Any draft changed: refresh the pending counter.</summary>
    public void OnDraftChanged() => PendingCount = Modules.Count(m => m.HasPending);

    // ================================================================== module actions

    public async Task ApplyModuleAsync(ToolModuleViewModel module)
    {
        if (Context.GameServices is not { } gs || !module.IsAutoexecModule)
        {
            return;
        }

        if (ManualDirty)
        {
            Dialogs.Info("Cambios sin guardar", "Primero guarda o descarta lo que escribiste a mano.");
            return;
        }

        var desired = module.Desired();
        AutoexecSnapshot? snap = null;
        await RunAsync($"Guardando {module.Name}", () => snap = gs.Autoexec.ApplyModule(module.Id, desired));
        if (snap is null)
        {
            return;
        }

        module.DiscardDraft();
        Show(snap, markChanges: true);
        Status = State.GameRunning
            ? $"✓ {module.Name}: guardado. Cierra y abre el juego para verlo."
            : $"✓ {module.Name}: guardado. Lo verás al abrir el juego.";
    }

    public async void RequestToggle(ToolModuleViewModel module, bool on)
    {
        if (Context.GameServices is not { } gs)
        {
            return;
        }

        SelectedModule = module;
        if (module is InfectedVisionToolModule)
        {
            await SetVisionAsync(on);
            return;
        }

        var analysis = _snapshot?.Analysis[module.Id];
        if (on && analysis?.State == ModuleState.NotConfigured)
        {
            module.IsExpanded = true;
            Status = $"Primero elige cómo lo quieres y pulsa «{module.ApplyLabel}».";
            return;
        }

        if (ManualDirty)
        {
            Dialogs.Info("Cambios sin guardar", "Primero guarda o descarta lo que escribiste a mano.");
            return;
        }

        AutoexecSnapshot? snap = null;
        await RunAsync(on ? $"Encendiendo {module.Name}" : $"Apagando {module.Name}", () => snap = gs.Autoexec.SetModuleEnabled(module.Id, on));
        if (snap is not null)
        {
            Show(snap, markChanges: true);
            Status = on ? $"✓ {module.Name}: encendido."
                : $"{module.Name}: apagado. Enciéndelo cuando quieras.";
        }
    }

    public async Task SetVisionAsync(bool remove)
    {
        if (Context.GameServices is not { } gs)
        {
            return;
        }

        if (State.GameRunning)
        {
            Dialogs.Info("Sin filtro naranja", "Cierra el juego para poder cambiarlo.");
            Vision.Show(gs.InfectedVision.Status());
            return;
        }

        var question = remove
            ? "Verás los colores normales del mapa cuando seas infectado. Solo cambia para ti y se puede deshacer."
            : "Vuelve el filtro de color que trae el juego.";
        if (!Dialogs.Confirm(remove ? "Quitar el filtro naranja" : "Volver al original", question, confirmText: remove ? "Quitar filtro" : "Volver al original"))
        {
            Vision.Show(gs.InfectedVision.Status());
            return;
        }

        InfectedVisionStatus? status = null;
        await RunAsync(remove ? "Quitando el filtro" : "Volviendo al original", () =>
        {
            if (remove)
            {
                gs.InfectedVision.RemoveFilter();
            }
            else
            {
                gs.InfectedVision.Restore();
            }

            status = gs.InfectedVision.Status();
        });
        Vision.Show(status ?? gs.InfectedVision.Status());
        if (status is not null)
        {
            Status = remove ? "✓ Filtro naranja quitado." : "✓ Vuelve el filtro del juego.";
        }
    }

    [RelayCommand]
    private void Select(ToolModuleViewModel module)
    {
        SelectedModule = module;
        module.IsExpanded = true;
    }

    // ================================================================== right panel

    [RelayCommand]
    private void Copy()
    {
        if (_snapshot is null)
        {
            return;
        }

        try
        {
            Clipboard.SetText(ManualEdit ? ManualText : _snapshot.Text);
            Status = "✓ Copiado.";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Status = "No se pudo copiar. Prueba otra vez.";
        }
    }

    [RelayCommand]
    private void OpenFolder()
    {
        if (Context.GameServices is { } gs)
        {
            Guard(() => Infrastructure.ExternalApps.ShowInExplorer(gs.Autoexec.AutoexecPath));
        }
    }

    private bool CanSaveManual() => ManualDirty;

    [RelayCommand(CanExecute = nameof(CanSaveManual))]
    private async Task SaveManual()
    {
        if (Context.GameServices is not { } gs)
        {
            return;
        }

        var text = ManualText;
        AutoexecSnapshot? snap = null;
        await RunAsync("Guardando autoexec", () => snap = gs.Autoexec.SaveManual(text));
        if (snap is not null)
        {
            ManualText = snap.Text;
            Show(snap, markChanges: true);
            Status = "✓ Guardado. Antes hicimos una copia.";
        }
    }

    [RelayCommand(CanExecute = nameof(CanSaveManual))]
    private void DiscardManual()
    {
        if (_snapshot is not null)
        {
            ManualText = _snapshot.Text;
        }
    }

    [RelayCommand]
    private void ToggleBackups()
    {
        if (BackupsOpen)
        {
            BackupsOpen = false;
            return;
        }

        if (Context.GameServices is not { } gs)
        {
            return;
        }

        BackupChoices.Clear();
        foreach (var b in gs.Autoexec.Backups().Take(25))
        {
            var when = b.CreatedAt.ToLocalTime().ToString("dd/MM HH:mm", System.Globalization.CultureInfo.CurrentCulture);
            var label = b.Label.StartsWith("Antes de: ", StringComparison.Ordinal) ? b.Label["Antes de: ".Length..] : b.Label;
            BackupChoices.Add(new BackupChoice(b.Id, b.IsOriginal
                ? $"{when} · Como estaba antes de EITOX{(b.FileExisted ? string.Empty : " · no existía")}"
                : $"{when} · antes de «{label}»{(b.FileExisted ? string.Empty : " · no existía")}", b.IsOriginal));
        }

        CanRestoreManaged = gs.Autoexec.HasManagedCopy;
        BackupsOpen = true;
    }

    [RelayCommand]
    private async Task RestoreManaged()
    {
        BackupsOpen = false;
        if (Context.GameServices is not { } gs
            || !Dialogs.Confirm("Volver a lo de EITOX", "Se quita lo que escribiste a mano después. Queda una copia."))
        {
            return;
        }

        AutoexecSnapshot? snap = null;
        await RunAsync("Volviendo a lo de EITOX", () => snap = gs.Autoexec.RestoreManaged());
        if (snap is not null)
        {
            ManualText = snap.Text;
            ManualEdit = false;
            Show(snap, markChanges: true);
            Status = "✓ Como lo dejó EITOX.";
        }
    }

    [RelayCommand]
    private async Task RestoreBackup(BackupChoice choice)
    {
        BackupsOpen = false;
        if (Context.GameServices is not { } gs || !Dialogs.Confirm("Volver a esta copia", $"{choice.Text}\n\nAntes se guarda una copia de lo que tienes ahora."))
        {
            return;
        }

        AutoexecSnapshot? snap = null;
        await RunAsync("Restaurando copia", () => snap = gs.Autoexec.RestoreBackup(choice.Id));
        if (snap is not null)
        {
            ManualText = snap.Text;
            ManualEdit = false;
            Show(snap, markChanges: true);
            Status = "✓ Copia recuperada.";
        }
    }

    [RelayCommand]
    private Task Import()
    {
        var file = Dialogs.OpenFile("Ajustes de Left 4 Dead 2 (*.cfg;*.txt)|*.cfg;*.txt");
        return file is null ? Task.CompletedTask : AnalyzeImportAsync(file);
    }

    /// <summary>Also used by drag and drop.</summary>
    public async Task AnalyzeImportAsync(string path)
    {
        if (Context.GameServices is not { } gs)
        {
            return;
        }

        ImportAnalysis? analysis = null;
        await RunAsync("Leyendo el archivo", () => analysis = gs.Autoexec.AnalyzeImport(path));
        if (analysis is null)
        {
            return;
        }

        _import = analysis;
        ImportTitle = $"Traer «{Path.GetFileName(path)}»";
        ImportSummary = $"Trae {analysis.CommandCount} comandos. Nada cambia hasta que elijas.";
        Fill(ImportRecognized, analysis.Recognized.Select(r => new ImportGroup(r.Module, r.Count)));
        Fill(ImportForeign, analysis.ForeignLines.Take(40));
        Fill(ImportConflicts, analysis.Conflicts.Select(c => $"{c.Module} · {c.Setting}: tienes «{c.Current}», el archivo trae «{c.Imported}»"));
        Fill(ImportNotInGame, analysis.NotInGame.Take(20));
        ImportOpen = true;
    }

    private static void Fill<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var i in items)
        {
            target.Add(i);
        }
    }

    [RelayCommand]
    private void CancelImport()
    {
        ImportOpen = false;
        _import = null;
    }

    [RelayCommand]
    private async Task ImportMerge()
    {
        if (_import is not { } import || Context.GameServices is not { } gs)
        {
            return;
        }

        ImportOpen = false;
        AutoexecSnapshot? snap = null;
        await RunAsync("Importando", () => snap = gs.Autoexec.ImportMerge(import));
        if (snap is not null)
        {
            Show(snap, markChanges: true);
            Status = "✓ Añadido a lo tuyo. Antes hicimos una copia.";
        }
    }

    [RelayCommand]
    private async Task ImportReplace()
    {
        if (_import is not { } import || Context.GameServices is not { } gs)
        {
            return;
        }

        if (!Dialogs.Confirm("Cambiar todo", "Este archivo sustituye tus ajustes. Tu spray se queda y antes se guarda una copia.", danger: true, confirmText: "Cambiar todo"))
        {
            return;
        }

        ImportOpen = false;
        AutoexecSnapshot? snap = null;
        await RunAsync("Importando", () => snap = gs.Autoexec.ImportReplace(import));
        if (snap is not null)
        {
            Show(snap, markChanges: true);
            Status = "✓ Ahora usas los ajustes de ese archivo.";
        }
    }
}
