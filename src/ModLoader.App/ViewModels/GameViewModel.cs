using System.Collections.ObjectModel;
using ModLoader.App.Infrastructure;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.Backup;
using ModLoader.Diagnostics;
using ModLoader.Install;

namespace ModLoader.App.ViewModels;

public sealed partial class GameViewModel(AppState state) : PageViewModel(state)
{
    public override string Title => "Juego";
    public override string Glyph => "";

    public ObservableCollection<BackupSet> Backups { get; } = [];
    public ObservableCollection<TrashItem> Trash { get; } = [];

    [ObservableProperty]
    private string _gamePath = "—";

    [ObservableProperty]
    private string _mountText = string.Empty;

    [ObservableProperty]
    private TrashItem? _selectedTrash;

    [ObservableProperty]
    private BackupSet? _selectedBackup;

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
            : $"{Trash.Count} elemento(s) · {ModItemViewModel.FormatSize(data.TrashBytes)} en disco";
        PurgeAllCommand.NotifyCanExecuteChanged();
    }

    private PageData Gather()
    {
        var gs = Context.GameServices;
        var gamePath = gs is null ? "No encontrado. Indica la carpeta de Left 4 Dead 2." : PathDisplay.Exact(gs.Game.Root);
        var mountText = string.Empty;
        var backups = Context.Backups.List();
        if (gs is not null)
        {
            var m = gs.Engine.GetMountState();
            mountText = m.IsMounted ? $"Mods en Versus activos: {m.ModIds.Count} mod(s) en {PathDisplay.Exact(gs.Engine.MountDir)}\\{InstallEngine.PakName} (línea «Game {InstallEngine.MountFolderName}» en gameinfo.txt)."
                : m.IsInconsistent ? "Ruta de carga incompleta: revisa Diagnóstico."
                : "Sin mods en Versus (solo addons oficiales, que Versus no carga).";
            if (m.MarksLost)
            {
                mountText += "\n⚠ Algo ajeno a EITOX quitó sus marcas; se restauran al volver a activar (o en Diagnóstico).";
            }

            var audit = gs.Engine.AuditGameInfo();
            mountText += $"\ngameinfo.txt: {audit.Valve.Count} rutas de Valve · {(audit.Current is null ? "sin" : "1")} línea de EITOX";
            if (audit.Foreign.Count > 0)
            {
                mountText += $" · tuyas o de otros programas (no se tocan): {string.Join(", ", audit.Foreign.Select(f => f.Line.Value + (f.FolderExists ? string.Empty : " ✖ no existe")))}";
            }

            if (audit.HasModLoaderLeftovers)
            {
                mountText += "\n⚠ Hay restos de una versión anterior de EITOX: se limpian al activar o desde Diagnóstico.";
            }

            if (backups.FirstOrDefault(b => b.IsBaseline && b.Entries.Any(e => e.OriginalPath.EndsWith("gameinfo.txt", StringComparison.OrdinalIgnoreCase))) is { } original)
            {
                mountText += $"\nCopia del gameinfo.txt original: guardada el {original.CreatedAt:g} («Restaurar originales» la devuelve).";
            }
        }

        var trash = Context.Trash.List();
        return new PageData(gamePath, mountText, [.. backups.Take(50)], trash, trash.Count == 0 ? 0 : Context.Trash.TotalBytes());
    }

    /// <summary>"12 elemento(s) · 2,0 GB en disco", so a trash that grows unnoticed is visible.</summary>
    [ObservableProperty]
    private string _trashText = string.Empty;

    private bool CanPurgeAll() => Trash.Count > 0;

    [RelayCommand(CanExecute = nameof(CanPurgeAll))]
    private Task PurgeAll() => RunAsync("Vaciando la papelera", async () =>
    {
        var size = ModItemViewModel.FormatSize(Context.Trash.TotalBytes());
        if (!Dialogs.Confirm("Vaciar la papelera",
                $"Se eliminarán definitivamente los {Trash.Count} elemento(s) de la papelera de EITOX ({size}). Esta acción no se puede deshacer.\n\nLos mods y archivos del juego no se tocan: solo lo que ya estaba en la papelera.",
                danger: true, confirmText: "Vaciar"))
        {
            return;
        }

        var removed = await Task.Run(() => Context.Trash.PurgeAll(userConfirmed: true));
        await RefreshAsync();
        Status = $"✓ Papelera vaciada: {removed} elemento(s) eliminados, {size} liberados.";
    });

    [RelayCommand]
    private Task ChangePath() => RunAsync("Cambiando carpeta", async () =>
    {
        var folder = Dialogs.PickFolder("Carpeta de Left 4 Dead 2 (la que contiene left4dead2)");
        if (folder is null || !Dialogs.Confirm("Cambiar la carpeta del juego",
                $"EITOX trabajará con el juego en:{Environment.NewLine}{folder}{Environment.NewLine}{Environment.NewLine}No se modifica ningún archivo al cambiarla. ¿Continuar?"))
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
                "Se dejará de usar la carpeta que elegiste y EITOX buscará el juego en Steam. ¿Continuar?"))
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
    /// Takes the Versus package out of the game. Kept besides «Dejar Vanilla» and Paquetes › «Desactivar» because it is the
    /// only way out when the package is mounted but the library no longer lists any of its mods (#16).
    /// </summary>
    [RelayCommand]
    private Task Unmount() => RunAsync("Desactivando el paquete Versus", async () =>
    {
        if (!Dialogs.Confirm("Desactivar el paquete Versus",
                "Se quitará del juego el paquete Versus de EITOX: se borra el archivo generado mods\\pak01_dir.vpk (con sus dos notas) y su línea en gameinfo.txt, " +
                "y los mods que el paquete había desactivado en addonlist.txt vuelven a activarse.\n\n" +
                "Tus mods no se borran y la carpeta mods se queda. Si algo falla, todo vuelve a como estaba. ¿Continuar?", confirmText: "Desactivar"))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Engine.Unmount());

        // As «Dejar Vanilla»: no saved package stays marked active, and the library, its button and Paquetes catch up.
        Context.RequireGame().Packages.ClearActive();
        await State.ReloadLibraryAsync();
        await RefreshAsync();
        Status = "✓ Paquete Versus quitado: el juego vuelve a como estaba.";
    });

    [RelayCommand]
    private Task RestoreOriginals() => RunAsync("Restaurando originales", async () =>
    {
        if (!Dialogs.Confirm("Restaurar originales",
                "gameinfo.txt y addonlist.txt volverán exactamente al estado en que EITOX los encontró la primera vez, y se quitará su ruta de carga.\n\n¿Continuar?", danger: true))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Engine.RestoreOriginals(userConfirmed: true));
        await State.ReloadLibraryAsync();
        await RefreshAsync();
    });

    [RelayCommand]
    private Task RestoreBackup() => RunAsync("Restaurando respaldo", async () =>
    {
        if (SelectedBackup is null)
        {
            Dialogs.Info("Respaldos", "Selecciona primero un respaldo de la lista.");
            return;
        }

        var set = SelectedBackup;
        var files = string.Join(Environment.NewLine, set.Entries.Select(e => "• " + e.OriginalPath));
        if (!Dialogs.Confirm("Restaurar respaldo", $"Se devolverán al estado del {set.CreatedAt:g} («{set.Label}»):{Environment.NewLine}{files}{Environment.NewLine}{Environment.NewLine}Antes se guarda una copia del estado actual, así que también se puede deshacer. ¿Continuar?", danger: true))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Engine.RestoreBackup(set, userConfirmed: true));
        await State.ReloadLibraryAsync();
        await RefreshAsync();
    });

    [RelayCommand]
    private Task RestoreTrash() => RunAsync("Recuperando", async () =>
    {
        if (SelectedTrash is null)
        {
            return;
        }

        var item = SelectedTrash;
        await Task.Run(() => Context.Trash.RestoreItem(item));
        await State.ReloadLibraryAsync();
        await RefreshAsync();
    });

    [RelayCommand]
    private Task PurgeTrash() => RunAsync("Eliminando", async () =>
    {
        if (SelectedTrash is null || !Dialogs.Confirm("Eliminar definitivamente", $"'{SelectedTrash.OriginalPath}' se eliminará para siempre. Esta acción no se puede deshacer.", danger: true))
        {
            return;
        }

        var item = SelectedTrash;
        await Task.Run(() => Context.Trash.PurgeItem(item));
        await RefreshAsync();
    });
}

public sealed partial class DiagnosticsViewModel(AppState state) : PageViewModel(state)
{
    public override string Title => "Diagnóstico";
    public override string Glyph => "";

    public ObservableCollection<DiagnosticIssue> Issues { get; } = [];

    [ObservableProperty]
    private string _headline = "Pulsa «Analizar» para revisar la instalación.";

    /// <summary>What the page shows instead of a list: analysing, all good, no game, or nothing yet.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowState))]
    private string _stateText = "Pulsa «Analizar» para revisar la instalación.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowState))]
    private string _stateGlyph = "";

    [ObservableProperty]
    private bool _isHealthy;

    public bool ShowState => StateText.Length > 0;

    public override Task OnShownAsync() => Issues.Count == 0 ? Analyze() : Task.CompletedTask;

    [RelayCommand]
    private Task Analyze() => RunAsync("Analizando", async () =>
    {
        if (!State.GameFound)
        {
            StateGlyph = "";
            StateText = "No se ha encontrado Left 4 Dead 2. Indica su carpeta en «Juego» para poder analizar la instalación.";
            Headline = "Sin juego que analizar.";
            return;
        }

        StateGlyph = "";
        StateText = "Analizando la instalación: archivos del juego, registros de EITOX, mods y cierres recientes…";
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
        Headline = report.Healthy ? "Todo en orden." : $"{report.Issues.Count(i => i.Severity == Severity.Error)} error(es) · {report.Issues.Count(i => i.Severity == Severity.Warning)} aviso(s) · {report.Issues.Count(i => i.Severity == Severity.Info)} información";
        StateGlyph = "";
        StateText = Issues.Count == 0 ? "Todo en orden: no se ha encontrado nada que reparar." : string.Empty;
    });

    [RelayCommand]
    private Task Repair(DiagnosticIssue issue) => RunAsync("Reparando", async () =>
    {
        ArgumentNullException.ThrowIfNull(issue);
        if (issue.RequiresConfirmation && !Dialogs.Confirm(issue.RepairLabel ?? "Reparar",
                issue.Confirmation ?? $"{issue.Title}\n\n{issue.Detail}\n\nSe hará una copia de seguridad antes. ¿Aplicar «{issue.RepairLabel}»?", danger: true))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Diagnostics.Repair(issue, userConfirmed: true));
        await State.ReloadLibraryAsync();
        await Analyze();
    });
}
