using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.Library;
using ModLoader.Modpacks;

namespace ModLoader.App.ViewModels;

/// <summary>Colour family of a tag chip: good (green), info (neutral), warn (amber), bad (red).</summary>
public enum TagTone
{
    Good,
    Info,
    Warn,
    Bad,
}

public sealed record TagChip(string Text, TagTone Tone, string Reason);

public sealed partial class ModItemViewModel(ModRecord mod, LibraryStore store, Action? favoriteChanged = null) : ObservableObject
{
    public ModRecord Mod { get; } = mod;
    public string Title => Mod.DisplayTitle;
    public string Subtitle => string.Join(" · ", new[] { LoadedBy, Mod.Info?.Author, CategoryName, Size, Mod.Source == ModSource.Workshop ? "Workshop" : "Local" }.Where(s => !string.IsNullOrEmpty(s)));
    public string? LoadedBy => Mod.Mounted ? "en el paquete Versus" : Mod.EnabledInAddonList == true ? "addon activado" : null;

    /// <summary>Incompatible or campaign-only mods cannot be ticked for the Versus package.</summary>
    public bool CanSelect => Mod.VersusCompatible;

    /// <summary>Titles of active mods that ship some of the same files (set by the library page).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Tags), nameof(Reasons))]
    private string? _conflictsWith;

    public IReadOnlyList<TagChip> Tags
    {
        get
        {
            var chips = new List<TagChip>();
            if (!Mod.IsValid)
            {
                return [new("Dañado", TagTone.Bad, "El VPK está dañado o incompleto: no se puede usar.")];
            }

            var v = Mod.Versus;
            var first = v is { Findings.Count: > 0 } ? v.Findings[0].Reason : string.Empty;
            chips.Add(v?.Verdict switch
            {
                VersusVerdict.Compatible => new("Versus ✓", TagTone.Good, first),
                VersusVerdict.CampaignOnly => new("Solo campaña", TagTone.Warn, Mod.VersusBlockReason ?? first),
                VersusVerdict.Incompatible => new("Incompatible", TagTone.Bad, Mod.VersusBlockReason ?? first),
                VersusVerdict.Unknown => new("¿Desconocido?", TagTone.Info, v.Findings.FirstOrDefault(f => f.Tag == VersusTag.Unknown)?.Reason ?? first),
                _ => new(Mod.UsesVScript ? "Solo campaña" : "Sin analizar", TagTone.Info, "Pulsa «Actualizar» para analizar este mod."),
            });
            foreach (var f in v?.Findings ?? [])
            {
                var chip = f.Tag switch
                {
                    VersusTag.VScript => new TagChip("VScript", TagTone.Warn, f.Reason),
                    VersusTag.Map => new TagChip("Mapa", TagTone.Info, f.Reason),
                    VersusTag.Gameplay => new TagChip("Daño/habilidades", TagTone.Bad, f.Reason),
                    _ => null,
                };
                if (chip is not null && chips.All(c => c.Text != chip.Text))
                {
                    chips.Add(chip);
                }
            }

            if (ConflictsWith is not null)
            {
                chips.Add(new("Conflicto", TagTone.Warn, $"Comparte archivos con: {ConflictsWith}"));
            }

            return chips;
        }
    }

    /// <summary>Short, one line per reason, for the detail pane.</summary>
    public string Reasons => string.Join(Environment.NewLine,
        (Mod.Versus?.Findings ?? []).Select(f => $"• {f.Reason}{(f.Evidence is null ? string.Empty : $"{Environment.NewLine}   archivo: {f.Evidence}")}")
        .Append(ConflictsWith is null ? null : $"• Comparte archivos con: {ConflictsWith}")
        .Append(Mod.IsValid ? null : "• El VPK está dañado o incompleto.")
        .OfType<string>()
        .Distinct());
    public string CategoryName => LibraryViewModel.CategoryLabel(store.CategoryOf(Mod));
    public string Size => Mod.SizeBytes >= 1024 * 1024 ? $"{Mod.SizeBytes / 1024d / 1024:0.0} MB" : $"{Math.Max(1, Mod.SizeBytes / 1024)} KB";
    public bool Enabled => Mod.IsActive;
    public string? Preview => Mod.PreviewPath;
    public string Description => Mod.Workshop?.Description ?? Mod.Info?.Description ?? "Sin descripción.";
    public bool IsValid => Mod.IsValid;
    public string Errors => string.Join(Environment.NewLine, Mod.Errors);

    [ObservableProperty]
    private bool _isSelected;

    partial void OnIsSelectedChanged(bool value)
    {
        if (value && !CanSelect)
        {
            IsSelected = false;
        }
    }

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
        State.LibraryReloaded += OnLibraryReloaded;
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
            Items.Add(new ModItemViewModel(m, store, OnFavoriteToggled) { ConflictsWith = _conflicts.GetValueOrDefault(m.Id) });
        }

        Selected = Items.FirstOrDefault(i => i.Mod.Id == selectedId) ?? Items.FirstOrDefault();
        var mods = State.Mods;
        Summary = string.Format(CultureInfo.CurrentCulture, "{0} de {1} · {2} en el paquete Versus · ✓ {3} compatibles · {4} solo campaña · {5} incompatibles · {6} con conflicto",
            Items.Count, mods.Count, mods.Count(m => m.Mounted), mods.Count(m => m.Versus?.Verdict == VersusVerdict.Compatible),
            mods.Count(m => m.Versus?.Verdict == VersusVerdict.CampaignOnly), mods.Count(m => m.Versus?.Verdict == VersusVerdict.Incompatible || !m.IsValid), _conflicts.Count);
    }

    /// <summary>Mod id → titles of the packaged/active mods it shares files with. Recomputed in the background after each scan.</summary>
    private Dictionary<string, string> _conflicts = [];

    private async void OnLibraryReloaded()
    {
        Rebuild();
        var active = State.Mods.Where(m => m.IsActive && m.VersusCompatible).ToList();
        var titles = State.Mods.ToDictionary(m => m.Id, m => m.DisplayTitle);
        try
        {
            var found = await Task.Run(() => ConflictDetector.FindConflicts(active));
            _conflicts = found.SelectMany(c => c.ModIds.Select(id => (id, others: c.ModIds.Where(o => o != id))))
                .GroupBy(x => x.id)
                .ToDictionary(g => g.Key, g => string.Join(", ", g.SelectMany(x => x.others).Distinct().Select(o => titles.GetValueOrDefault(o, o))));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _conflicts = [];
        }

        foreach (var item in Items)
        {
            item.ConflictsWith = _conflicts.GetValueOrDefault(item.Mod.Id);
        }

        Rebuild();
    }

    /// <summary>Ticked mods; with nothing ticked, the highlighted one (which may be a blocked mod, so it can be deactivated).</summary>
    private List<ModRecord> Chosen() =>
        Items.Where(i => i.IsSelected).Select(i => i.Mod).DefaultIfEmpty(Selected?.Mod).OfType<ModRecord>().ToList();

    [RelayCommand]
    private Task Refresh() => RunAsync("Escaneando biblioteca", State.ReloadLibraryAsync);

    [RelayCommand]
    private Task Enable() => Toggle(true);

    [RelayCommand]
    private Task Disable() => Toggle(false);

    /// <summary>
    /// Versus-compatible mods go into the Versus package (mods/pak01_dir.vpk + "Game mods" in gameinfo.txt); the official
    /// addons system is not applied in Versus. Blocked mods are never packaged. Conflicts are shown before anything is written.
    /// </summary>
    private Task Toggle(bool on) => RunAsync(on ? "Preparando el paquete Versus" : "Desactivando", async () =>
    {
        var mods = Chosen();
        if (mods.Count == 0)
        {
            return;
        }

        var engine = Context.RequireGame().Engine;
        var library = State.Mods;
        var enable = on ? mods.Where(m => m.VersusCompatible).ToList() : [];
        if (on && enable.Count == 0)
        {
            Status = $"«{mods[0].DisplayTitle}» no se puede usar en Versus: {mods[0].VersusBlockReason}";
            return;
        }

        var plan = await Task.Run(() => engine.PlanVersus(enable, on ? [] : mods, library));
        if (on && plan.Conflicts.Count > 0)
        {
            var resolution = new ConflictResolutionViewModel(plan);
            if (!Dialogs.ResolveConflicts(resolution))
            {
                Status = "Cancelado: no se ha cambiado nada.";
                return;
            }

            plan = await Task.Run(() => engine.PlanVersus(enable, [], library, resolution.Priority, resolution.Removed));
        }

        Status = on ? $"Generando el paquete con {plan.Included.Count} mod(s)…" : Status;
        var result = await Task.Run(() => engine.ApplyVersusPlan(plan));
        await State.ReloadLibraryAsync();
        Status = result.Mounted.Count == 0
            ? "✓ Paquete Versus quitado."
            : $"✓ {result.Mounted.Count} mod(s) en el paquete Versus" +
              (result.Excluded.Count > 0 ? $" · {result.Excluded.Count} no incluido(s)" : string.Empty) +
              (result.Merge is { Collisions.Count: > 0 } merge ? $" · {merge.Collisions.Count} archivo(s) repetidos resueltos por prioridad" : string.Empty) +
              ". Reinicia el juego para verlo.";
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
        var engine = Context.RequireGame().Engine;
        var library = State.Mods;
        if (library.Any(m => m.Mounted))
        {
            // The current package: let the user review overlaps and change the load order, then rebuild only if it changed.
            var plan = await Task.Run(() => engine.PlanVersus([], [], library));
            var resolution = new ConflictResolutionViewModel(plan);
            if (!Dialogs.ResolveConflicts(resolution) || !resolution.Changed)
            {
                ConflictText = plan.Conflicts.Count == 0 ? "Sin conflictos en el paquete Versus." : $"{plan.Conflicts.Count} grupo(s) de mods comparten archivos; orden sin cambios.";
                return;
            }

            var updated = await Task.Run(() => engine.PlanVersus([], [], library, resolution.Priority, resolution.Removed));
            var result = await Task.Run(() => engine.ApplyVersusPlan(updated));
            await State.ReloadLibraryAsync();
            ConflictText = string.Empty;
            Status = $"✓ Paquete regenerado con el nuevo orden ({result.Mounted.Count} mods).";
            return;
        }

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
        var selectable = Items.Where(i => i.CanSelect).ToList();
        var target = !selectable.All(i => i.IsSelected);
        foreach (var i in selectable)
        {
            i.IsSelected = target;
        }
    }

    /// <summary>Shares the current Versus package as a .mlpack (list of mods, optionally with their VPKs and hashes).</summary>
    [RelayCommand]
    private Task ExportPackage() => RunAsync("Exportando el paquete", async () =>
    {
        var packaged = State.Mods.Where(m => m.Mounted).ToList();
        var state = Context.RequireGame().Engine.GetMountState();
        var ordered = state.ModIds.Select(id => packaged.FirstOrDefault(m => m.Id == id)).OfType<ModRecord>().ToList();
        if (ordered.Count == 0)
        {
            Status = "No hay paquete Versus que exportar: activa primero algunos mods.";
            return;
        }

        var path = Dialogs.SaveFile($"Paquete de ModLoader (*{PackArchive.Extension})|*{PackArchive.Extension}", $"Versus {DateTime.Now:yyyy-MM-dd}{PackArchive.Extension}");
        if (path is null)
        {
            return;
        }

        var include = Dialogs.Confirm("Exportar paquete", $"¿Incluir los {ordered.Count} VPK dentro del archivo? (Sí = completo, para compartir sin Workshop · No = solo la lista y el orden)");
        var profile = new Profile { Name = Path.GetFileNameWithoutExtension(path), Mode = LoadMode.SearchPath, Mods = [.. ordered.Select(m => ModRef.From(m, withHash: true))] };
        await Task.Run(() => PackArchive.Export(profile, State.Mods, path, include));
        Status = $"✓ Paquete exportado: {path}";
    });
}
