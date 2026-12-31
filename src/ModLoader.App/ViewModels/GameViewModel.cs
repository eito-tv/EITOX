using System.Collections.ObjectModel;
using ModLoader.App.Infrastructure;
using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Diagnostics;
using ModLoader.Install;
using ModLoader.Services;
using ModLoader.Services.Sounds;

namespace ModLoader.App.ViewModels;

/// <summary>A moment of the game the player can go back to.</summary>
public sealed record Moment(BackupSet Set, bool IsLatest)
{
    public string When { get; } = HomeViewModel.When(Set.CreatedAt.LocalDateTime);
    public string What { get; } = Set.IsBaseline ? Lang.T("Como estaba antes de EITOX") : Lang.F($"Antes de «{Lang.Show(Set.Change)}»");
}

public sealed partial class GameViewModel(AppState state) : PageViewModel(state)
{
    public override string Title => Lang.T("Volver atrás");
    public override string Glyph => "";

    public ObservableCollection<Moment> Moments { get; } = [];
    public ObservableCollection<TrashItem> Trash { get; } = [];

    [ObservableProperty]
    private string _gamePath = "—";

    [ObservableProperty]
    private string _mountText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreTrashCommand), nameof(PurgeTrashCommand))]
    private TrashItem? _selectedTrash;

    private bool HasTrashSelected => SelectedTrash is not null;

    public override Task OnShownAsync() => RefreshAsync();

    /// <summary>What the page shows, gathered off the UI thread (gameinfo.txt, respaldos and the papelera are all disk reads).</summary>
    private sealed record PageData(string GamePath, string MountText, IReadOnlyList<BackupSet> Backups, IReadOnlyList<TrashItem> Trash, long TrashBytes);

    [RelayCommand]
    private Task Refresh() => RefreshAsync();

    private async Task RefreshAsync()
    {
        var data = await Task.Run(Gather);
        GamePath = data.GamePath;
        MountText = data.MountText;
        Moments.Clear();
        foreach (var b in data.Backups)
        {
            Moments.Add(new Moment(b, Moments.Count == 0));
        }

        Trash.Clear();
        foreach (var t in data.Trash)
        {
            Trash.Add(t);
        }

        TrashText = Trash.Count == 0 ? Lang.T("La papelera está vacía.")
            : Lang.F($"{LibraryViewModel.Count(Trash.Count, Lang.T("archivo"), Lang.T("archivos"))} · {ModItemViewModel.FormatSize(data.TrashBytes)}. Elige uno para recuperarlo.");
        PurgeAllCommand.NotifyCanExecuteChanged();
    }

    private PageData Gather()
    {
        var gs = Context.GameServices;
        var gamePath = gs is null ? Lang.T("No encontrado. Dinos dónde está.") : PathDisplay.Exact(gs.Game.Root);
        var mountText = string.Empty;
        var backups = Context.Backups.List();
        if (gs is not null)
        {
            var m = gs.Engine.GetMountState();
            mountText = m.IsMounted ? Lang.F($"Mods puestos: {m.ModIds.Count}, en {PathDisplay.Exact(gs.Engine.MountDir)}\\{InstallEngine.PakName} (línea «Game {InstallEngine.MountFolderName}» en gameinfo.txt).")
                : m.IsInconsistent ? Lang.T("El paquete quedó a medias: míralo en «Arreglar».")
                : Lang.T("Sin mods puestos.");
            if (m.MarksLost)
            {
                mountText += Lang.T("\nOtro programa tocó el paquete: se arregla en «Arreglar».");
            }

            var audit = gs.Engine.AuditGameInfo();
            mountText += Lang.F($"\ngameinfo.txt: {audit.Valve.Count} rutas de Valve · {(audit.Current is null ? Lang.T("sin") : "1")} línea de EITOX");
            if (audit.Foreign.Count > 0)
            {
                mountText += Lang.F($" · tuyas o de otros programas (no se tocan): {string.Join(", ", audit.Foreign.Select(f => f.Line.Value + (f.FolderExists ? string.Empty : Lang.T(" ✖ no existe"))))}");
            }

            if (audit.HasModLoaderLeftovers)
            {
                mountText += Lang.T("\nHay restos de una versión anterior de EITOX: se limpian en «Arreglar».");
            }

            if (backups.FirstOrDefault(b => b.IsBaseline && b.Entries.Any(e => e.OriginalPath.EndsWith("gameinfo.txt", StringComparison.OrdinalIgnoreCase))) is { } original)
            {
                mountText += Lang.F($"\nCopia del gameinfo.txt original: guardada el {original.CreatedAt:g} («Volver al juego original» la devuelve).");
            }
        }

        var trash = Context.Trash.List();
        return new PageData(gamePath, mountText, [.. backups.Take(50)], trash, trash.Count == 0 ? 0 : Context.Trash.TotalBytes());
    }

    /// <summary>"12 archivos · 2,0 GB…", so a trash that grows unnoticed is visible.</summary>
    [ObservableProperty]
    private string _trashText = string.Empty;

    private bool CanPurgeAll() => Trash.Count > 0;

    [RelayCommand(CanExecute = nameof(CanPurgeAll))]
    private Task PurgeAll() => RunAsync("Vaciando la papelera", async () =>
    {
        var size = ModItemViewModel.FormatSize(Context.Trash.TotalBytes());
        if (!Dialogs.Confirm(Lang.T("Vaciar la papelera"),
                Lang.F($"Se borra para siempre lo que hay en la papelera de EITOX ({size}).\n\nNo se puede deshacer. Tus mods y el juego no se tocan."),
                danger: true, confirmText: Lang.T("Vaciar")))
        {
            return;
        }

        var removed = await Task.Run(() => Context.Trash.PurgeAll(userConfirmed: true));
        await RefreshAsync();
        ResultSound = UiSound.Discard;
        Status = Lang.F($"✓ Papelera vacía. Recuperaste {size}.");
    });

    [RelayCommand]
    private Task ChangePath() => RunAsync("Cambiando carpeta", async () =>
    {
        var folder = Dialogs.PickFolder(Lang.T("Carpeta de Left 4 Dead 2"));
        if (folder is null || !Dialogs.Confirm(Lang.T("Cambiar la carpeta del juego"),
                Lang.F($"EITOX trabajará con el juego en:{Environment.NewLine}{folder}{Environment.NewLine}{Environment.NewLine}No se cambia ningún archivo.")))
        {
            return;
        }

        Context.SetCustomGamePath(folder);
        await State.ReloadLibraryAsync();
        await RefreshAsync();
    });

    [RelayCommand]
    private Task AutoDetect() => RunAsync("Detectando", async () =>
    {
        if (Context.Settings.CustomGamePath is not null && !Dialogs.Confirm(Lang.T("Detectar el juego"),
                Lang.T("EITOX deja la carpeta que elegiste y busca el juego en Steam.")))
        {
            return;
        }

        Context.SetCustomGamePath(null);
        await State.ReloadLibraryAsync();
        await RefreshAsync();
    });

    [RelayCommand]
    private void OpenFolder()
    {
        if (Context.GameServices?.Game.GameDir is { } dir)
        {
            Guard(() => Infrastructure.ExternalApps.OpenFolder(dir));
        }
    }

    /// <summary>
    /// Takes the Versus package out of the game. Kept besides «Quitar todos» and Paquetes › «Quitar del juego» because it is the
    /// only way out when the package is mounted but the library no longer lists any of its mods (#16).
    /// </summary>
    [RelayCommand]
    private Task Unmount() => RunAsync("Quitando tus mods del juego", async () =>
    {
        if (!Dialogs.Confirm(Lang.T("Quitar mis mods del juego"),
                Lang.T("El juego queda sin mods. No se borran: puedes volver a ponerlos cuando quieras."), confirmText: Lang.T("Quitar")))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Engine.Unmount());

        // As «Quitar todos»: no saved package stays marked active, and the library, its button and Paquetes catch up.
        Context.RequireGame().Packages.ClearActive();
        await State.ReloadLibraryAsync();
        await RefreshAsync();
        ResultSound = UiSound.Unload;
        Status = Lang.T("✓ Listo: el juego quedó sin mods.");
    });

    [RelayCommand]
    private Task RestoreBackup(Moment moment) => RunAsync("Volviendo a ese momento", async () =>
    {
        ArgumentNullException.ThrowIfNull(moment);
        var set = moment.Set;
        var files = string.Join(", ", set.Entries.Select(e => Path.GetFileName(e.OriginalPath)).Distinct(StringComparer.OrdinalIgnoreCase));
        var what = set.Package is not { } package ? Lang.F($"Cambia: {files}.")
            : package.ModIds.Count switch { 0 => Lang.T("Entonces no tenías mods puestos."), 1 => Lang.T("Entonces tenías 1 mod puesto: se pone otra vez."), var n => Lang.F($"Entonces tenías {n} mods puestos: se ponen otra vez.") };
        if (!Dialogs.Confirm(Lang.T("Volver a este momento"), Lang.F($"Tu juego queda como estaba: {moment.When.TrimEnd('.')}. Antes se guarda una copia de cómo está ahora.{Environment.NewLine}{Environment.NewLine}{what}"), danger: true))
        {
            return;
        }

        var progress = MountProgressTo(Lang.T("Volviendo a ese momento"));
        var library = State.Mods;
        var whole = await Task.Run(() => Context.RequireGame().Engine.RestoreBackup(set, userConfirmed: true, library, progress));
        await State.ReloadLibraryAsync();
        await RefreshAsync();
        ResultSound = UiSound.Heal;
        Status = whole ? Lang.T("✓ Tu juego volvió a ese momento.") : Lang.T("Tu juego volvió a ese momento, pero faltan mods. Ponlos otra vez en «Mis mods».");
    });

    [RelayCommand(CanExecute = nameof(HasTrashSelected))]
    private Task RestoreTrash() => RunAsync("Recuperando", async () =>
    {
        if (SelectedTrash is not { } item)
        {
            return;
        }

        await Task.Run(() => Context.Trash.RestoreItem(item));
        await State.ReloadLibraryAsync();
        await RefreshAsync();
        Status = Lang.T("✓ Recuperado.");
    });

    [RelayCommand(CanExecute = nameof(HasTrashSelected))]
    private Task PurgeTrash() => RunAsync("Borrando", async () =>
    {
        if (SelectedTrash is not { } item || !Dialogs.Confirm(Lang.T("Borrar para siempre"), Lang.F($"«{item.Name}» se borra para siempre. No se puede deshacer."), danger: true))
        {
            return;
        }

        await Task.Run(() => Context.Trash.PurgeItem(item));
        await RefreshAsync();
        ResultSound = UiSound.Discard;
        Status = Lang.T("✓ Borrado para siempre.");
    });
}

/// <summary>One of the things the check-up looks at, with its tick.</summary>
public sealed record CheckLine(string Text, Tone Tone)
{
    public string Glyph => Tone == Tone.Good ? "\uE73E" : "\uE7BA";
}

/// <summary>What the player notices, in their words, and what EITOX does about it.</summary>
public sealed record Symptom(string Sprite, string Title, string Help, ICommand Command);

/// <summary>«Arreglar»: looks at the game by itself and offers what to do; the player only has to press.</summary>
public sealed partial class DiagnosticsViewModel(AppState state) : PageViewModel(state)
{
    private static readonly (HealthArea Area, string Fine, string Wrong)[] Looked =
    [
        (HealthArea.Game, Lang.T("El juego encuentra lo que necesita"), Lang.T("Al juego le falta o le sobra algo")),
        (HealthArea.Package, Lang.T("Tus mods están en su sitio"), Lang.T("Tus mods no están bien puestos")),
        (HealthArea.Mods, Lang.T("Ningún mod está dañado"), Lang.T("Un mod puede dar problemas")),
        (HealthArea.Changes, Lang.T("Ningún cambio quedó a medias"), Lang.T("Algo de EITOX quedó mal")),
        (HealthArea.Computer, Lang.T("Tu PC tiene espacio y permisos"), Lang.T("Tu PC necesita algo")),
        (HealthArea.Crashes, Lang.T("El juego no se ha cerrado solo"), Lang.T("El juego se cerró solo")),
    ];

    public override string Title => Lang.T("Arreglar");
    public override string Glyph => "";

    /// <summary>What has to be fixed.</summary>
    public ObservableCollection<DiagnosticIssue> Issues { get; } = [];

    /// <summary>Good to know, nothing to do: folded, so a healthy game does not look ill.</summary>
    public ObservableCollection<DiagnosticIssue> Notes { get; } = [];

    public ObservableCollection<CheckLine> Checks { get; } = [];

    /// <summary>«O dime qué te pasa»; another one is another line in <see cref="RepairViewModel"/>.</summary>
    public IReadOnlyList<Symptom> Symptoms { get; init; } = [];

    [ObservableProperty]
    private string _headline = Lang.T("¿Algo anda mal?");

    /// <summary>Under the headline: looking, all good, no game.</summary>
    [ObservableProperty]
    private string _stateText = Lang.T("EITOX lo busca y te ayuda a arreglarlo.");

    [ObservableProperty]
    private string _notesText = string.Empty;

    [ObservableProperty]
    private bool _isHealthy;

    /// <summary>0–100, like the health bar of the game: each error takes 25 and each warning 10.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HealthTone))]
    private double _health;

    private DateTime _lastLook;

    public Tone HealthTone => Health >= 70 ? Tone.Good : Health >= 40 ? Tone.Warn : Tone.Bad;

    /// <summary>Something is wrong with the package of mods.</summary>
    public bool PackageIsWrong => Issues.Any(i => i.Area == HealthArea.Package);

    /// <summary>Looks on arrival, but not again each time the player comes and goes.</summary>
    public override Task OnShownAsync() => IsBusy || DateTime.UtcNow - _lastLook < TimeSpan.FromMinutes(2) ? Task.CompletedTask : Analyze();

    [RelayCommand]
    private Task Analyze() => RunAsync("Revisando tu juego", async () =>
    {
        if (!State.GameFound)
        {
            StateText = Lang.T("Dinos dónde está la carpeta del juego en «Ajustes».");
            Headline = Lang.T("No encuentro Left 4 Dead 2");
            return;
        }

        Headline = Lang.T("Revisando tu juego…");
        StateText = Lang.T("Miramos el juego y tus mods. No se cambia nada.");
        IsHealthy = false;
        // One fresh scan, shared by the library page and the diagnosis (files may have changed outside ModLoader).
        await State.ReloadLibraryAsync();
        var library = State.Mods;
        var report = await Task.Run(() => Context.RequireGame().Diagnostics.Run(library));
        Show(report);
        _lastLook = DateTime.UtcNow;
    });

    private void Show(DiagnosticReport report)
    {
        Issues.Clear();
        Notes.Clear();
        foreach (var i in report.Issues.OrderByDescending(i => i.Severity))
        {
            (i.Severity == Severity.Info ? Notes : Issues).Add(i);
        }

        Checks.Clear();
        foreach (var (area, fine, wrong) in Looked)
        {
            var worst = report.Worst(area);
            Checks.Add(new CheckLine(worst == Severity.Info ? fine : wrong, worst switch { Severity.Error => Tone.Bad, Severity.Warning => Tone.Warn, _ => Tone.Good }));
        }

        IsHealthy = report.Healthy;
        var errors = Issues.Count(i => i.Severity == Severity.Error);
        Health = Math.Max(10, 100 - (25 * errors) - (10 * (Issues.Count - errors)));
        Headline = Issues.Count switch
        {
            0 => Lang.T("Tu juego está sano"),
            1 => Lang.T("Encontramos 1 cosa"),
            _ => Lang.F($"Encontramos {Issues.Count} cosas"),
        };
        StateText = Issues.Count == 0 ? Lang.T("No hay nada que arreglar. ¡A jugar!") : Lang.T("Están aquí abajo, con lo que puedes hacer.");
        NotesText = Notes.Count == 0 ? string.Empty : Lang.F($"Para que lo sepas ({Notes.Count})");
    }

    /// <summary>«Revisar y arreglar»: looks, and repairs by itself what can be undone. The rest stays below, with its button.</summary>
    [RelayCommand]
    private async Task AnalyzeAndRepair()
    {
        await Analyze();
        if (Issues.All(i => !i.IsEasy))
        {
            if (_lastLook != default)
            {
                State.Notify(Issues.Count == 0 ? Lang.T("Tu juego está bien: no hay nada que arreglar.") : Lang.T("Lo que encontramos te lo dejamos abajo, con lo que puedes hacer."),
                    Issues.Count == 0 ? ToastKind.Success : ToastKind.Info);
            }

            return;
        }

        await RunAsync("Arreglando tu juego", async () =>
        {
            var game = Context.RequireGame();
            await Task.Run(game.Engine.EnsureGameClosed);
            var repaired = await Task.Run(() => game.Diagnostics.RepairEasy(() => Context.ScanLibraryAsync().GetAwaiter().GetResult()));
            await State.ReloadLibraryAsync();
            Show(await Task.Run(() => game.Diagnostics.Run(State.Mods)));
            ResultSound = UiSound.Heal;
            Status = repaired == 0 ? Lang.T("No pudimos arreglarlo solos. Mira abajo qué puedes hacer.")
                : $"✓ {(repaired == 1 ? Lang.T("Arreglamos 1 cosa") : Lang.F($"Arreglamos {repaired} cosas"))}.{(Issues.Count > 0 ? Lang.T(" Lo que queda está abajo.") : Lang.T(" Tu juego está sano."))}";
        });
    }

    [RelayCommand]
    private Task StartOver() => RunAsync("Dejando el juego como el original", async () =>
    {
        var game = Context.RequireGame();
        await Task.Run(game.Engine.EnsureGameClosed);
        if (!Dialogs.Confirm(Lang.T("Volver al juego original"),
                Lang.T("Left 4 Dead 2 queda como recién instalado:\n\n• Se apagan todos los mods, también los de Steam.\n• Vuelven el menú, los sonidos y los ajustes originales.\n\nNo se borra nada: tus mods, paquetes y diseños siguen en EITOX para cuando quieras volver a ponerlos."),
                danger: true, confirmText: Lang.T("Volver al original")))
        {
            return;
        }

        var result = await Task.Run(() => game.FreshStart.Run(() => Context.ScanLibraryAsync().GetAwaiter().GetResult()));
        await State.ReloadLibraryAsync();
        Show(await Task.Run(() => game.Diagnostics.Run(State.Mods)));
        ResultSound = UiSound.Heal;
        Status = result.Whole ? Lang.T("✓ Tu juego volvió a ser el original.") : Lang.F($"Casi todo volvió al original. Quedó pendiente: {string.Join(", ", result.Left.Select(Lang.T))}.");
        if (Dialogs.Confirm(result.Whole ? Lang.T("Listo, tu juego es el original") : Lang.T("Falta una parte"),
                (result.Whole ? Lang.T("¿Quieres que Steam revise también los archivos del juego?") : Lang.T("Steam puede terminar el trabajo.")) + Lang.T(" Si alguno está roto, lo vuelve a bajar. Tarda unos minutos."),
                confirmText: Lang.T("Que lo revise Steam")))
        {
            Guard(ExternalApps.VerifyGame);
        }
    });

    [RelayCommand]
    private void Verify()
    {
        if (Dialogs.Confirm(Lang.T("Que lo revise Steam"),
                Lang.T("Steam mira los archivos de Left 4 Dead 2 y vuelve a bajar los que estén rotos. Tarda unos minutos.\n\nSi pusiste un fondo en el menú, puede que vuelva el original: EITOX te ofrecerá ponerlo otra vez."), confirmText: Lang.T("Revisar")))
        {
            Guard(ExternalApps.VerifyGame);
        }
    }

    [RelayCommand]
    private Task Repair(DiagnosticIssue issue) => RunAsync("Reparando", async () =>
    {
        ArgumentNullException.ThrowIfNull(issue);
        if (issue.RequiresConfirmation && !Dialogs.Confirm(issue.RepairLabel ?? Lang.T("Reparar"),
                issue.Confirmation ?? Lang.F($"{issue.Title}\n\n{issue.Detail}\n\nAntes se guarda una copia."), danger: true))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Diagnostics.Repair(issue, userConfirmed: true));
        await State.ReloadLibraryAsync();
        await Analyze();
        ResultSound = UiSound.Heal;
        Status = Lang.T("✓ Arreglado.");
    });
}
