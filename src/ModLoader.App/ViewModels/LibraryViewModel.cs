using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.Library;

namespace ModLoader.App.ViewModels;

public sealed partial class ModItemViewModel(ModRecord mod, LibraryStore store, Action? favoriteChanged = null) : ObservableObject
{
    public ModRecord Mod { get; } = mod;
    public string Title => Mod.DisplayTitle;
    public string Subtitle => string.Join(" · ", new[] { Mod.VersusLabel, LoadedBy, Mod.Info?.Author, CategoryName, Size, Mod.Source == ModSource.Workshop ? "Workshop" : "Local" }.Where(s => !string.IsNullOrEmpty(s)));
    public string? LoadedBy => Mod.Mounted ? "cargado en Versus" : Mod.EnabledInAddonList == true ? "addon (campaña)" : null;
    public string CategoryName => LibraryViewModel.CategoryLabel(store.CategoryOf(Mod));
    public string Size => Mod.SizeBytes >= 1024 * 1024 ? $"{Mod.SizeBytes / 1024d / 1024:0.0} MB" : $"{Math.Max(1, Mod.SizeBytes / 1024)} KB";
    public bool Enabled => Mod.IsActive;
    public string? Preview => Mod.PreviewPath;
    public string Description => Mod.Workshop?.Description ?? Mod.Info?.Description ?? "Sin descripción.";
    public bool IsValid => Mod.IsValid;
    public string Errors => string.Join(Environment.NewLine, Mod.Errors);

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isFavorite = store.IsFavorite(mod.Id);

    partial void OnIsFavoriteChanged(bool value)
    {
        store.SetFavorite(Mod.Id, value);
        favoriteChanged?.Invoke();
    }
}

public sealed record CategoryOption(ModCategory? Value, string Label)
{
    public override string ToString() => Label;
}

public sealed partial class LibraryViewModel : PageViewModel
{
    public LibraryViewModel(AppState state)
        : base(state)
    {
        State.LibraryReloaded += Rebuild;
        Categories = [new(null, "Todas"), .. Enum.GetValues<ModCategory>().Select(c => new CategoryOption(c, CategoryLabel(c)))];
        _category = Categories[0];
    }

    public override string Title => "Biblioteca";
    public override string Glyph => "";

    public ObservableCollection<ModItemViewModel> Items { get; } = [];
    public IReadOnlyList<CategoryOption> Categories { get; }
    public IReadOnlyList<string> Sorts { get; } = ["Título", "Recientes", "Tamaño", "Categoría"];

    [ObservableProperty]
    private string _query = string.Empty;

    [ObservableProperty]
    private CategoryOption _category;

    [ObservableProperty]
    private bool _favoritesOnly;

    [ObservableProperty]
    private bool _enabledOnly;

    [ObservableProperty]
    private int _sortIndex;

    [ObservableProperty]
    private string _workshopInput = string.Empty;

    [ObservableProperty]
    private ModItemViewModel? _selected;

    [ObservableProperty]
    private string _summary = string.Empty;

    [ObservableProperty]
    private string _conflictText = string.Empty;

    partial void OnQueryChanged(string value) => Rebuild();
    partial void OnCategoryChanged(CategoryOption value) => Rebuild();
    partial void OnFavoritesOnlyChanged(bool value) => Rebuild();
    partial void OnEnabledOnlyChanged(bool value) => Rebuild();
    partial void OnSortIndexChanged(int value) => Rebuild();

    public static string CategoryLabel(ModCategory c) => c switch
    {
        ModCategory.Campaign => "Campaña",
        ModCategory.Map => "Mapa",
        ModCategory.Survivor => "Supervivientes",
        ModCategory.Infected => "Infectados",
        ModCategory.Weapon => "Armas",
        ModCategory.Sound => "Sonido",
        ModCategory.Interface => "Interfaz",
        ModCategory.Script => "Scripts",
        ModCategory.Visual => "Visual",
        _ => "Otros",
    };

    /// <summary>With the favourites filter on, un-starring must drop the item from the list immediately.</summary>
    private void OnFavoriteToggled()
    {
        if (FavoritesOnly)
        {
            Rebuild();
        }
    }

    private void Rebuild()
    {
        var store = Context.LibraryStore;
        var query = new LibraryQuery(Query, Category.Value, FavoritesOnly, EnabledOnly ? true : null, (LibrarySort)SortIndex);
        var selectedId = Selected?.Mod.Id;
        Items.Clear();
        foreach (var m in store.Query(State.Mods, query))
        {
            Items.Add(new ModItemViewModel(m, store, OnFavoriteToggled));
        }

        Selected = Items.FirstOrDefault(i => i.Mod.Id == selectedId) ?? Items.FirstOrDefault();
        Summary = string.Format(CultureInfo.CurrentCulture, "{0} de {1} mods · {2} activados ({3} en Versus) · {4} solo campaña (VScript)",
            Items.Count, State.Mods.Count, State.Mods.Count(m => m.IsActive), State.Mods.Count(m => m.Mounted), State.Mods.Count(m => m.UsesVScript));
    }

    private List<ModRecord> Chosen() =>
        Items.Where(i => i.IsSelected).Select(i => i.Mod).DefaultIfEmpty(Selected?.Mod).OfType<ModRecord>().ToList();

    [RelayCommand]
    private Task Refresh() => RunAsync("Escaneando biblioteca", State.ReloadLibraryAsync);

    [RelayCommand]
    private Task Enable() => Toggle(true);

    [RelayCommand]
    private Task Disable() => Toggle(false);

    /// <summary>
    /// Versus-compatible mods go into the Versus load path (mods/pak01_dir.vpk + "Game mods" in gameinfo.txt), the
    /// official addons system is ignored in Versus. VScript mods can only run in a local campaign: enabled as addons.
    /// </summary>
    private Task Toggle(bool on) => RunAsync(on ? "Activando para Versus" : "Desactivando", async () =>
    {
        var mods = Chosen();
        if (mods.Count == 0)
        {
            return;
        }

        var vscript = mods.Where(m => m.IsValid && m.UsesVScript).ToList();
        if (on && vscript.Count > 0 && !Dialogs.Confirm("Mods solo de campaña",
                $"{vscript.Count} mod(s) usan VScript. Los VScripts solo se ejecutan en el servidor que aloja la partida, así que no funcionan en Versus:{Environment.NewLine}" +
                string.Join(Environment.NewLine, vscript.Take(8).Select(m => $"• {m.DisplayTitle}")) + (vscript.Count > 8 ? $"{Environment.NewLine}…" : string.Empty) +
                $"{Environment.NewLine}{Environment.NewLine}Se activarán como addons normales (campaña) y NO se incluirán en el paquete de Versus. ¿Continuar?"))
        {
            return;
        }

        var library = State.Mods;
        var result = await Task.Run(() => Context.RequireGame().Engine.ApplyVersusSet(on ? mods : [], on ? [] : mods, library));
        await State.ReloadLibraryAsync();
        if (!on)
        {
            Status = result.Mounted.Count == 0 ? "Ruta de carga Versus quitada." : $"Quedan {result.Mounted.Count} mod(s) en Versus.";
            return;
        }

        var lines = new List<string>
        {
            result.Mounted.Count == 0 ? "Ningún mod compatible con Versus quedó activado." : $"Cargados en Versus: {result.Mounted.Count} mod(s) en {result.PakPath}",
        };
        if (result.Merge is { Collisions.Count: > 0 } merge)
        {
            lines.Add($"Archivos repetidos entre mods: {merge.Collisions.Count} (gana el mod activado primero).");
        }

        if (result.CampaignOnly.Count > 0)
        {
            lines.Add($"Solo campaña (VScript), activados como addons: {result.CampaignOnly.Count}.");
        }

        if (result.Skipped.Count > 0)
        {
            lines.Add($"Omitidos por estar dañados: {string.Join(", ", result.Skipped.Select(m => m.DisplayTitle))}.");
        }

        lines.Add(string.Empty);
        lines.Add("Cierra el juego si estaba abierto y vuelve a iniciarlo. Para comprobarlo, escribe «path» en la consola: debe aparecer …\\mods\\pak01_dir.vpk.");
        Dialogs.Info("Mods activados", string.Join(Environment.NewLine, lines));
    });

    [RelayCommand]
    private Task Install() => RunAsync("Instalando", async () =>
    {
        var file = Dialogs.OpenFile("Addon de Left 4 Dead 2 (*.vpk)|*.vpk");
        if (file is null)
        {
            return;
        }

        var engine = Context.RequireGame().Engine;
        var plan = await Task.Run(() => engine.PlanInstall(file, null, State.Mods.Where(m => m.EnabledInAddonList == true)));
        if (!plan.CanApply)
        {
            Dialogs.ShowError("No se puede instalar", string.Join(Environment.NewLine, plan.BlockingReasons()));
            return;
        }

        if (plan.Conflicts.Count > 0 && !Dialogs.Confirm("Conflictos detectados",
                $"El addon reemplaza {plan.Conflicts.Count} archivo(s) que ya usan otros mods activos, por ejemplo:{Environment.NewLine}" +
                string.Join(Environment.NewLine, plan.Conflicts.Take(6).Select(c => $"• {c.InternalPath}")) + $"{Environment.NewLine}{Environment.NewLine}¿Instalar de todos modos?"))
        {
            return;
        }

        await Task.Run(() => engine.Install(plan));
        await State.ReloadLibraryAsync();
    });

    [RelayCommand]
    private Task DownloadWorkshop() => RunAsync("Descargando del Workshop", async () =>
    {
        if (WorkshopClient.ParseId(WorkshopInput) is not { } id)
        {
            Dialogs.ShowError("Workshop", "Escribe el número del elemento o pega su enlace de steamcommunity.com.");
            return;
        }

        var found = await Context.Workshop.GetDetailsAsync([id]);
        var details = found.Count > 0 ? found[0] : null;
        if (details is null)
        {
            Dialogs.ShowError("Workshop", $"La Web API de Steam no devuelve el elemento {id} (puede ser privado, eliminado o no ser de Left 4 Dead 2).");
            return;
        }

        if (details.FileUrl is null)
        {
            Dialogs.Info("Workshop", $"«{details.Title}» no ofrece descarga directa oficial. Se abrirá su página para que te suscribas desde Steam.");
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo($"steam://url/CommunityFilePage/{id}") { UseShellExecute = true })?.Dispose();
            return;
        }

        var sizeMb = (details.FileSize ?? 0) / 1024d / 1024;
        if (!Dialogs.Confirm("Descargar del Workshop", $"«{details.Title}»\n{sizeMb:0.0} MB desde el CDN oficial de Steam.\n\nSe verificará el tamaño, la estructura y el CRC antes de instalarlo. ¿Continuar?"))
        {
            return;
        }

        var progress = new Progress<ModLoader.Install.DownloadProgress>(p =>
            Status = $"Descargando… {p.Received / 1024d / 1024:0.0} / {sizeMb:0.0} MB");
        var file = await Context.Downloader.DownloadAsync(details, progress);
        var engine = Context.RequireGame().Engine;
        var plan = await Task.Run(() => engine.PlanInstall(file, $"{id}.vpk", State.Mods.Where(m => m.EnabledInAddonList == true)));
        if (!plan.CanApply)
        {
            Dialogs.ShowError("No se puede instalar", string.Join(Environment.NewLine, plan.BlockingReasons()));
            return;
        }

        if (plan.Conflicts.Count > 0 && !Dialogs.Confirm("Conflictos detectados", $"Reemplaza {plan.Conflicts.Count} archivo(s) de mods activos. ¿Instalar de todos modos?"))
        {
            return;
        }

        await Task.Run(() => engine.Install(plan));
        WorkshopInput = string.Empty;
        await State.ReloadLibraryAsync();
    });

    [RelayCommand]
    private Task Uninstall() => RunAsync("Desinstalando", async () =>
    {
        var mod = Selected?.Mod;
        if (mod is null)
        {
            return;
        }

        if (mod.Source == ModSource.Workshop)
        {
            Dialogs.Info("Mod del Workshop", "Steam gestiona este mod. Para eliminarlo, cancela la suscripción en Steam; ModLoader puede abrir su página.");
            OpenInSteam();
            return;
        }

        if (!Dialogs.Confirm("Desinstalar", $"¿Mover '{mod.DisplayTitle}' a la papelera de ModLoader? Podrás recuperarlo desde la página Juego.", danger: true))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Engine.Uninstall(mod, userConfirmed: true));
        await State.ReloadLibraryAsync();
    });

    [RelayCommand]
    private Task FindConflicts() => RunAsync("Buscando conflictos", async () =>
    {
        var active = State.Mods.Where(m => m.IsActive).ToList();
        var conflicts = await Task.Run(() => ConflictDetector.FindConflicts(active));
        var dups = await Task.Run(() => ConflictDetector.FindDuplicates(State.Mods));
        var titles = State.Mods.ToDictionary(m => m.Id, m => m.DisplayTitle);
        var lines = conflicts.GroupBy(c => string.Join(" ↔ ", c.ModIds.Select(id => titles.GetValueOrDefault(id, id))))
            .Select(g => $"{g.Key}: {g.Count()} archivo(s) ({string.Join(", ", g.Select(c => c.Kind).Distinct())})")
            .Concat(dups.Select(d => $"Duplicados idénticos: {string.Join(", ", d.ModIds.Select(id => titles.GetValueOrDefault(id, id)))}"))
            .ToList();
        ConflictText = lines.Count == 0 ? "Sin conflictos entre los mods activados." : string.Join(Environment.NewLine, lines);
    });

    [RelayCommand]
    private void OpenInSteam()
    {
        if (Selected?.Mod.WorkshopId is { } id)
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo($"steam://url/CommunityFilePage/{id}") { UseShellExecute = true })?.Dispose();
        }
    }

    [RelayCommand]
    private void SelectAllVisible()
    {
        var target = !Items.All(i => i.IsSelected);
        foreach (var i in Items)
        {
            i.IsSelected = target;
        }
    }
}
