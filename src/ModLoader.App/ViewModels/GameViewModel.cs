using System.Collections.ObjectModel;
using ModLoader.App.Infrastructure;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.Backup;
using ModLoader.Diagnostics;
using ModLoader.Install;
using ModLoader.Services;
using ModLoader.Services.Sounds;

namespace ModLoader.App.ViewModels;

public sealed partial class GameViewModel(AppState state) : PageViewModel(state)
{
    public override string Title => "Copias y papelera";
    public override string Glyph => "";

    public ObservableCollection<BackupSet> Backups { get; } = [];
    public ObservableCollection<TrashItem> Trash { get; } = [];

    [ObservableProperty]
    private string _gamePath = "—";

    [ObservableProperty]
    private string _mountText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreTrashCommand), nameof(PurgeTrashCommand))]
    private TrashItem? _selectedTrash;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreBackupCommand))]
    private BackupSet? _selectedBackup;

    private bool HasTrashSelected => SelectedTrash is not null;
    private bool HasBackupSelected => SelectedBackup is not null;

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
        Backups.Clear();
        foreach (var b in data.Backups)
        {
            Backups.Add(b);
        }

        Trash.Clear();
        foreach (var t in data.Trash)
        {
            Trash.Add(t);
        }

        TrashText = Trash.Count == 0 ? "La papelera está vacía."
            : $"{LibraryViewModel.Count(Trash.Count, "archivo", "archivos")} · {ModItemViewModel.FormatSize(data.TrashBytes)}. Elige uno para recuperarlo.";
        PurgeAllCommand.NotifyCanExecuteChanged();
    }

    private PageData Gather()
    {
        var gs = Context.GameServices;
        var gamePath = gs is null ? "No encontrado. Dinos dónde está." : PathDisplay.Exact(gs.Game.Root);
        var mountText = string.Empty;
        var backups = Context.Backups.List();
        if (gs is not null)
        {
            var m = gs.Engine.GetMountState();
            mountText = m.IsMounted ? $"Mods puestos: {m.ModIds.Count}, en {PathDisplay.Exact(gs.Engine.MountDir)}\\{InstallEngine.PakName} (línea «Game {InstallEngine.MountFolderName}» en gameinfo.txt)."
                : m.IsInconsistent ? "El paquete quedó a medias: míralo en «Revisión»."
                : "Sin mods puestos.";
            if (m.MarksLost)
            {
                mountText += "\nOtro programa tocó el paquete: se arregla en «Revisión».";
            }

            var audit = gs.Engine.AuditGameInfo();
            mountText += $"\ngameinfo.txt: {audit.Valve.Count} rutas de Valve · {(audit.Current is null ? "sin" : "1")} línea de EITOX";
            if (audit.Foreign.Count > 0)
            {
                mountText += $" · tuyas o de otros programas (no se tocan): {string.Join(", ", audit.Foreign.Select(f => f.Line.Value + (f.FolderExists ? string.Empty : " ✖ no existe")))}";
            }

            if (audit.HasModLoaderLeftovers)
            {
                mountText += "\nHay restos de una versión anterior de EITOX: se limpian en «Revisión».";
            }

            if (backups.FirstOrDefault(b => b.IsBaseline && b.Entries.Any(e => e.OriginalPath.EndsWith("gameinfo.txt", StringComparison.OrdinalIgnoreCase))) is { } original)
            {
                mountText += $"\nCopia del gameinfo.txt original: guardada el {original.CreatedAt:g} («Empezar de cero» la devuelve).";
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
        if (!Dialogs.Confirm("Vaciar la papelera",
                $"Se borra para siempre lo que hay en la papelera de EITOX ({size}).\n\nNo se puede deshacer. Tus mods y el juego no se tocan.",
                danger: true, confirmText: "Vaciar"))
        {
            return;
        }

        var removed = await Task.Run(() => Context.Trash.PurgeAll(userConfirmed: true));
        await RefreshAsync();
        ResultSound = UiSound.Discard;
        Status = $"✓ Papelera vacía. Recuperaste {size}.";
    });

    [RelayCommand]
    private Task ChangePath() => RunAsync("Cambiando carpeta", async () =>
    {
        var folder = Dialogs.PickFolder("Carpeta de Left 4 Dead 2");
        if (folder is null || !Dialogs.Confirm("Cambiar la carpeta del juego",
                $"EITOX trabajará con el juego en:{Environment.NewLine}{folder}{Environment.NewLine}{Environment.NewLine}No se cambia ningún archivo."))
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
        if (Context.Settings.CustomGamePath is not null && !Dialogs.Confirm("Detectar el juego",
                "EITOX deja la carpeta que elegiste y busca el juego en Steam."))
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
        if (!Dialogs.Confirm("Quitar mis mods del juego",
                "El juego queda sin mods. No se borran: puedes volver a ponerlos cuando quieras.", confirmText: "Quitar"))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Engine.Unmount());

        // As «Quitar todos»: no saved package stays marked active, and the library, its button and Paquetes catch up.
        Context.RequireGame().Packages.ClearActive();
        await State.ReloadLibraryAsync();
        await RefreshAsync();
        ResultSound = UiSound.Unload;
        Status = "✓ Listo: el juego quedó sin mods.";
    });

    [RelayCommand]
    private Task RestoreOriginals() => RunAsync("Dejando el juego como estaba", async () =>
    {
        if (!Dialogs.Confirm("Empezar de cero",
                "Left 4 Dead 2 vuelve a estar como antes de EITOX, sin mods. Tus mods no se borran.", danger: true))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Engine.RestoreOriginals(userConfirmed: true));
        await State.ReloadLibraryAsync();
        await RefreshAsync();
        ResultSound = UiSound.Heal;
        Status = "✓ Left 4 Dead 2 quedó como antes de EITOX.";
    });

    [RelayCommand(CanExecute = nameof(HasBackupSelected))]
    private Task RestoreBackup() => RunAsync("Volviendo a la copia", async () =>
    {
        if (SelectedBackup is not { } set)
        {
            return;
        }

        var files = string.Join(", ", set.Entries.Select(e => Path.GetFileName(e.OriginalPath)).Distinct(StringComparer.OrdinalIgnoreCase));
        if (!Dialogs.Confirm("Volver a esta copia", $"Tu juego queda como estaba el {set.CreatedAt:g}. Antes se guarda una copia de cómo está ahora.{Environment.NewLine}{Environment.NewLine}Cambia: {files}.", danger: true))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Engine.RestoreBackup(set, userConfirmed: true));
        await State.ReloadLibraryAsync();
        await RefreshAsync();
        ResultSound = UiSound.Heal;
        Status = "✓ Volviste a esa copia.";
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
        Status = "✓ Recuperado.";
    });

    [RelayCommand(CanExecute = nameof(HasTrashSelected))]
    private Task PurgeTrash() => RunAsync("Borrando", async () =>
    {
        if (SelectedTrash is not { } item || !Dialogs.Confirm("Borrar para siempre", $"«{item.Name}» se borra para siempre. No se puede deshacer.", danger: true))
        {
            return;
        }

        await Task.Run(() => Context.Trash.PurgeItem(item));
        await RefreshAsync();
        ResultSound = UiSound.Discard;
        Status = "✓ Borrado para siempre.";
    });
}

public sealed partial class DiagnosticsViewModel(AppState state) : PageViewModel(state)
{
    public override string Title => "Revisión";
    public override string Glyph => "";

    public ObservableCollection<DiagnosticIssue> Issues { get; } = [];

    [ObservableProperty]
    private string _headline = "Revisa tu juego";

    /// <summary>What the page shows instead of a list: analysing, all good, no game, or nothing yet.</summary>
    [ObservableProperty]
    private string _stateText = "EITOX busca fallos y te dice cómo arreglarlos.";

    [ObservableProperty]
    private bool _isHealthy;

    /// <summary>0–100, like the health bar of the game: each error takes 25 and each warning 10.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HealthTone))]
    private double _health;

    public Tone HealthTone => Health >= 70 ? Tone.Good : Health >= 40 ? Tone.Warn : Tone.Bad;

    public override Task OnShownAsync() => Issues.Count == 0 ? Analyze() : Task.CompletedTask;

    [RelayCommand]
    private Task Analyze() => RunAsync("Revisando tu juego", async () =>
    {
        if (!State.GameFound)
        {
            StateText = "Indica dónde está la carpeta del juego en «Ajustes».";
            Headline = "No encuentro Left 4 Dead 2";
            return;
        }

        StateText = "Buscando fallos en el juego y en tus mods…";
        IsHealthy = false;
        // One fresh scan, shared by the library page and the diagnosis (files may have changed outside ModLoader).
        await State.ReloadLibraryAsync();
        var library = State.Mods;
        var report = await Task.Run(() => Context.RequireGame().Diagnostics.Run(library));
        Issues.Clear();
        foreach (var i in report.Issues.OrderByDescending(i => i.Severity))
        {
            Issues.Add(i);
        }

        IsHealthy = report.Healthy;
        var errors = report.Issues.Count(i => i.Severity == Severity.Error);
        var warnings = report.Issues.Count(i => i.Severity == Severity.Warning);
        Health = Math.Max(10, 100 - (25 * errors) - (10 * warnings));
        Headline = (errors, warnings) switch
        {
            (0, 0) => "Tu juego está sano",
            (0, 1) => "1 cosa por revisar",
            (0, _) => $"{warnings} cosas por revisar",
            (1, _) => "1 problema que arreglar",
            _ => $"{errors} problemas que arreglar",
        };
        StateText = Issues.Count == 0 ? "No hay nada que arreglar." : string.Empty;
    });

    [RelayCommand]
    private Task Repair(DiagnosticIssue issue) => RunAsync("Reparando", async () =>
    {
        ArgumentNullException.ThrowIfNull(issue);
        if (issue.RequiresConfirmation && !Dialogs.Confirm(issue.RepairLabel ?? "Reparar",
                issue.Confirmation ?? $"{issue.Title}\n\n{issue.Detail}\n\nAntes se guarda una copia.", danger: true))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Diagnostics.Repair(issue, userConfirmed: true));
        await State.ReloadLibraryAsync();
        await Analyze();
        ResultSound = UiSound.Heal;
        Status = "✓ Arreglado.";
    });
}
