using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Config.Autoexec;
using ModLoader.Core;

namespace ModLoader.App.ViewModels;

/// <summary>A copy of the autoexec to come back to.</summary>
public sealed record BackupChoice(string Id, string When, string What);

/// <summary>The file as it is now and the copies there are of it, newest first.</summary>
public sealed record AutoexecState(AutoexecSnapshot Snapshot, IReadOnlyList<BackupChoice> Copies)
{
    private const int MostCopies = 25;

    /// <summary>Reads the list of copies too, so it goes out of the thread of the window.</summary>
    public static AutoexecState Of(AutoexecService service, AutoexecSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(service);
        return new AutoexecState(snapshot, [.. service.Backups().Take(MostCopies).Select(Choice)]);
    }

    private static BackupChoice Choice(AutoexecBackup copy)
    {
        const string before = "Antes de: ";
        var what = copy.IsOriginal ? Lang.T("Como estaba antes de EITOX")
            : Lang.F($"Antes de «{(copy.Label.StartsWith(before, StringComparison.Ordinal) ? Lang.Show(copy.Label[before.Length..]) : Lang.Show(copy.Label))}»");
        return new BackupChoice(copy.Id, copy.CreatedAt.ToLocalTime().ToString("d MMM, H:mm", CultureInfo.CurrentCulture), copy.FileExisted ? what : what + Lang.T(" (no había archivo)"));
    }
}

/// <summary>
/// «Ver autoexec»: the file itself, for those who know what it is. They change it, replace it or delete it here, without looking
/// for it in the folders of the game, and every change takes a copy first.
/// </summary>
public sealed partial class AutoexecViewModel : PageViewModel
{
    private readonly AutoexecCatalog _catalog;
    private readonly DispatcherTimer _pause;
    private AutoexecSnapshot? _snapshot;
    private AutoexecDocument _document = AutoexecDocument.Parse(null);
    private ImportAnalysis? _import;

    public AutoexecViewModel(AppState state, AutoexecCatalog catalog)
        : base(state)
    {
        _catalog = catalog;
        // The lines are looked at when the player stops typing, not at every key.
        _pause = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
        _pause.Tick += (_, _) => Review();
    }

    public override string Title => "Autoexec";
    public override string Glyph => "\uE8A5";

    /// <summary>The file changed from here.</summary>
    public event Action<AutoexecState>? Written;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDirty))]
    private string _text = string.Empty;

    /// <summary>The text has something the file does not.</summary>
    public bool IsDirty => _snapshot is not null && Plain(Text) != Plain(_snapshot.Text);

    /// <summary>Who keeps each line and which ones the game does not know, for the margin of the editor.</summary>
    [ObservableProperty]
    private IReadOnlyList<CfgMark> _marks = [];

    /// <summary>Line the player is on, from 0.</summary>
    [ObservableProperty]
    private int _caretLine;

    /// <summary>What that line does.</summary>
    [ObservableProperty]
    private string _lineHelp = string.Empty;

    [ObservableProperty]
    private string _summary = string.Empty;

    /// <summary>Lines the game does not understand; empty, none.</summary>
    [ObservableProperty]
    private string _unknown = string.Empty;

    [ObservableProperty]
    private bool _changedOutside;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    private bool _exists;

    [ObservableProperty]
    private string _path = string.Empty;

    [ObservableProperty]
    private IReadOnlyList<BackupChoice> _copies = [];

    [ObservableProperty]
    private bool _copiesOpen;

    /// <summary>There is a last autoexec of EITOX to come back to.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreManagedCommand))]
    private bool _canRestoreManaged;

    partial void OnTextChanged(string value)
    {
        _pause.Stop();
        _pause.Start();
    }

    partial void OnCaretLineChanged(int value) => Explain();

    public void Show(AutoexecState file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var typed = IsDirty;
        _snapshot = file.Snapshot;
        if (!typed)
        {
            Text = file.Snapshot.Text;
        }

        OnPropertyChanged(nameof(IsDirty));
        Exists = file.Snapshot.Exists;
        ChangedOutside = file.Snapshot.ChangedOutsideEitox;
        Path = PathDisplay.Exact(file.Snapshot.Path);
        Copies = file.Copies;
        CanRestoreManaged = Context.GameServices?.Autoexec.HasManagedCopy == true;
        Review();
    }

    /// <summary>Looks at the text line by line.</summary>
    public void Review()
    {
        _pause.Stop();
        _document = AutoexecDocument.Parse(Text);
        var analysis = _catalog.Analyze(_document, _ => null, Context.GameServices?.Autoexec.GameCommands);
        var unknown = analysis.NotInGame.Select(n => n.Line).ToHashSet();
        Marks = [.. _document.Lines.Select(line => new CfgMark(IsOurs(line), unknown.Contains(line.Index)))];
        var ours = Marks.Count(m => m.IsOurs);
        Summary = _document.IsEmpty ? Lang.T("Está vacío: se llena cuando guardas algo en los temas, o escribe tú aquí.")
            : Lang.F($"{Lines(_document.Lines.Count)}: {ours} de EITOX y {_document.Lines.Count - ours} de lo tuyo, que no se toca.");
        Unknown = unknown.Count == 0 ? string.Empty : Lang.F($"El juego no conoce {Lines(unknown.Count)}: {string.Join(", ", unknown.Order().Take(8).Select(l => l + 1))}.");
        Explain();
    }

    private bool IsOurs(CfgLine line) => line.Block is not null || (line.Kind == CfgLineKind.Code && _catalog.OwnerOf(new CfgCommand(line, line.Statements[0])) is not null);

    private void Explain() => LineHelp = CaretLine >= 0 && CaretLine < _document.Lines.Count
        && Lang.Show(LineGuide.Explain(_catalog, _document, CaretLine, Context.GameServices?.Autoexec.GameCommands)) is { Length: > 0 } help
        ? Lang.F($"Línea {CaretLine + 1}. {help}") : string.Empty;

    private static string Lines(int count) => count == 1 ? Lang.T("1 línea") : Lang.F($"{count} líneas");

    private static string Plain(string text) => text.ReplaceLineEndings("\n");

    // ================================================================== write

    /// <summary>Writes the file, shows how it is left and tells the page.</summary>
    private async Task WriteAsync(string label, Func<AutoexecService, AutoexecSnapshot> write, string done)
    {
        if (Context.GameServices is not { } gs)
        {
            return;
        }

        AutoexecState? file = null;
        await RunAsync(label, () => file = AutoexecState.Of(gs.Autoexec, write(gs.Autoexec)));
        if (file is not null)
        {
            _snapshot = file.Snapshot;
            Text = file.Snapshot.Text;
            Written?.Invoke(file);
            Status = done;
        }
    }

    [RelayCommand]
    public Task SaveAsync()
    {
        var text = Text;
        return IsDirty ? WriteAsync("Guardando el autoexec", s => s.SaveManual(text), Lang.T("✓ Guardado. Antes hicimos una copia.")) : Task.CompletedTask;
    }

    public void Discard() => Text = _snapshot?.Text ?? Text;

    /// <summary>What is typed is saved or left before something else takes its place. False: the player prefers to stay as they are.</summary>
    private async Task<bool> SettleAsync()
    {
        if (IsDirty)
        {
            switch (Dialogs.Choose(Lang.T("Cambios sin guardar"), Lang.T("Cambiaste el archivo y falta guardarlo. ¿Lo guardamos antes de seguir?"), Lang.T("Guardar"), Lang.T("No guardar")))
            {
                case true:
                    await SaveAsync();
                    break;
                case false:
                    Discard();
                    break;
            }
        }

        return !IsDirty;
    }

    [RelayCommand]
    private void Copy()
    {
        try
        {
            Clipboard.SetText(Text);
            Status = Lang.T("✓ Copiado.");
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Status = Lang.T("No se pudo copiar. Prueba otra vez.");
        }
    }

    [RelayCommand]
    private void OpenFolder()
    {
        if (Context.GameServices is { } gs)
        {
            var file = gs.Autoexec.AutoexecPath;
            Guard(() =>
            {
                if (File.Exists(file))
                {
                    ExternalApps.ShowInExplorer(file);
                }
                else
                {
                    ExternalApps.OpenFolder(System.IO.Path.GetDirectoryName(file)!);
                }
            });
        }
    }

    [RelayCommand(CanExecute = nameof(Exists))]
    private async Task Delete()
    {
        if (await SettleAsync()
            && Dialogs.Confirm(Lang.T("Borrar el autoexec"), Lang.T("Se quitan todos los comandos del archivo. Tu spray se queda y antes se guarda una copia, por si te arrepientes."), danger: true, confirmText: Lang.T("Borrar")))
        {
            await WriteAsync("Borrando el autoexec", s => s.Delete(), Lang.T("✓ Borrado. Si te arrepientes, pulsa «Volver atrás»."));
        }
    }

    [RelayCommand(CanExecute = nameof(CanRestoreManaged))]
    private async Task RestoreManaged()
    {
        CopiesOpen = false;
        if (await SettleAsync() && Dialogs.Confirm(Lang.T("Como lo dejó EITOX"), Lang.T("Se quita lo que escribiste a mano después. Antes se guarda una copia.")))
        {
            await WriteAsync("Volviendo a lo de EITOX", s => s.RestoreManaged(), Lang.T("✓ Como lo dejó EITOX."));
        }
    }

    [RelayCommand]
    private async Task RestoreBackup(BackupChoice copy)
    {
        ArgumentNullException.ThrowIfNull(copy);
        CopiesOpen = false;
        if (await SettleAsync()
            && Dialogs.Confirm(Lang.T("Volver atrás"), Lang.F($"{copy.What}, {copy.When}. Tus ajustes quedan como entonces.\n\nLo que tienes ahora también se guarda, por si te arrepientes."), confirmText: Lang.T("Volver atrás")))
        {
            await WriteAsync("Volviendo atrás", s => s.RestoreBackup(copy.Id), Lang.T("✓ Listo: quedó como estaba."));
        }
    }

    // ================================================================== another file

    [ObservableProperty]
    private bool _importOpen;

    [ObservableProperty]
    private string _importTitle = string.Empty;

    [ObservableProperty]
    private string _importSummary = string.Empty;

    /// <summary>«Mira: 4 ajustes».</summary>
    public ObservableCollection<string> ImportRecognized { get; } = [];
    public ObservableCollection<string> ImportConflicts { get; } = [];
    public ObservableCollection<string> ImportForeign { get; } = [];
    public ObservableCollection<string> ImportNotInGame { get; } = [];

    [RelayCommand]
    private Task Import() => Dialogs.OpenFile(Lang.T("Ajustes de Left 4 Dead 2 (*.cfg;*.txt)|*.cfg;*.txt")) is { } file ? AnalyzeAsync(file) : Task.CompletedTask;

    /// <summary>Looks at a file and shows what it has. Nothing changes until the player chooses.</summary>
    public async Task AnalyzeAsync(string path)
    {
        if (Context.GameServices is not { } gs || !await SettleAsync())
        {
            return;
        }

        ImportAnalysis? import = null;
        await RunAsync("Leyendo el archivo", () => import = gs.Autoexec.AnalyzeImport(path));
        if (import is null)
        {
            return;
        }

        _import = import;
        ImportTitle = Lang.F($"Usar «{System.IO.Path.GetFileName(path)}»");
        ImportSummary = Lang.F($"Trae {import.CommandCount} comandos. Nada cambia hasta que elijas.");
        Fill(ImportRecognized, import.Recognized.Select(r => $"{Lang.T(r.Module)}: {r.Count} {(r.Count == 1 ? Lang.T("ajuste") : Lang.T("ajustes"))}"));
        Fill(ImportConflicts, import.Conflicts.Select(c => Lang.F($"{Lang.T(c.Module)}, {Lang.Show(c.Setting)}: tienes «{c.Current}» y el archivo trae «{c.Imported}»")));
        Fill(ImportForeign, import.ForeignLines.Take(40));
        Fill(ImportNotInGame, import.NotInGame.Take(20));
        ImportOpen = true;
    }

    private static void Fill(ObservableCollection<string> list, IEnumerable<string> items)
    {
        list.Clear();
        foreach (var item in items)
        {
            list.Add(item);
        }
    }

    [RelayCommand]
    private void CancelImport()
    {
        ImportOpen = false;
        _import = null;
    }

    [RelayCommand]
    private Task ImportMerge()
    {
        ImportOpen = false;
        return _import is { } import ? WriteAsync("Añadiendo los ajustes", s => s.ImportMerge(import), Lang.T("✓ Añadido a lo tuyo. Antes hicimos una copia.")) : Task.CompletedTask;
    }

    [RelayCommand]
    private Task ImportReplace()
    {
        ImportOpen = false;
        return _import is { } import ? WriteAsync("Cambiando el archivo", s => s.ImportReplace(import), Lang.T("✓ Ahora usas ese archivo. Antes hicimos una copia.")) : Task.CompletedTask;
    }
}
