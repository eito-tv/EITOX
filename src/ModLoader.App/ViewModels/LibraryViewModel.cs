using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Modpacks;
using ModLoader.Services;
using ModLoader.Vpk;

namespace ModLoader.App.ViewModels;

public sealed record TagChip(string Text, Tone Tone, string Reason);

public sealed partial class ModItemViewModel(ModRecord mod, LibraryStore store, Action? favoriteChanged = null, Action<ModItemViewModel>? selectionChanged = null) : ObservableObject
{
    public ModRecord Mod { get; } = mod;
    public string Title => Mod.DisplayTitle;
    public string? KnownAuthor => string.IsNullOrWhiteSpace(Mod.Info?.Author) ? null : Mod.Info!.Author!.Trim();
    public string Author => KnownAuthor is { } a ? $"por {a}" : "Autor no indicado en el mod";
    public ModGroup Group => ModPresentation.Group(store.CategoryOf(Mod), Mod.Info?.Content ?? AddonContent.None);
    public string CategoryName => ModPresentation.GroupLabel(Group);
    public string SourceLabel => Mod.Source == ModSource.Workshop ? "Workshop" : "Local";
    public string Subtitle => KnownAuthor is { } a ? $"{CategoryName} · {a}" : CategoryName;

    public string InstallState => Mod.Mounted ? "En el paquete" : Mod.EnabledInAddonList == true ? "Addon activado" : "No activo";
    public Tone InstallTone => Mod.Mounted ? Tone.Good : Mod.EnabledInAddonList == true ? Tone.Info : Tone.Warn;

    /// <summary>Same rule as the engine: only these can go into the Versus package.</summary>
    public bool CanSelect => Mod.VersusCompatible;

    /// <summary>Titles of active mods that ship some of the same files (set by the library page).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status), nameof(StatusLabel), nameof(StatusShort), nameof(StatusTone), nameof(Explanation), nameof(Points), nameof(Recommendation), nameof(Tags))]
    private string? _conflictsWith;

    public CompatStatus Status => ModPresentation.Status(Mod, ConflictsWith is not null);
    public string StatusLabel => ModPresentation.Label(Status);
    public string StatusShort => ModPresentation.ShortLabel(Status);
    public Tone StatusTone => ModPresentation.ToneOf(Status);
    public string Explanation => ModPresentation.Explanation(Mod, Status, ConflictsWith);
    public IReadOnlyList<CompatPoint> Points => ModPresentation.Points(Mod, ConflictsWith);
    public string Recommendation => ModPresentation.Recommendation(Status);
    public string WhatItDoes => ModPresentation.WhatItDoes(Mod.Info?.Content ?? AddonContent.None);

    /// <summary>Status chip first, then what makes the mod special (map, VScript, gameplay, conflict).</summary>
    public IReadOnlyList<TagChip> Tags
    {
        get
        {
            var chips = new List<TagChip> { new(StatusShort, StatusTone, Explanation) };
            foreach (var f in Mod.Versus?.Findings ?? [])
            {
                var chip = f.Tag switch
                {
                    VersusTag.Map => new TagChip("Mapa", Tone.Info, f.Reason),
                    VersusTag.VScript => new TagChip("VScript", Tone.Campaign, f.Reason),
                    VersusTag.Gameplay => new TagChip("Daño/habilidades", Tone.Bad, f.Reason),
                    _ => null,
                };
                if (chip is not null && chips.All(c => c.Text != chip.Text))
                {
                    chips.Add(chip);
                }
            }

            if (ConflictsWith is not null)
            {
                chips.Add(new("Conflicto", Tone.Warn, $"Comparte archivos con: {ConflictsWith}"));
            }

            return chips;
        }
    }

    public string Size => FormatSize(Mod.SizeBytes);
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
            return;
        }

        selectionChanged?.Invoke(this);
    }

    [ObservableProperty]
    private bool _isFavorite = store.IsFavorite(mod.Id);

    partial void OnIsFavoriteChanged(bool value)
    {
        store.SetFavorite(Mod.Id, value);
        favoriteChanged?.Invoke();
    }

    /// <summary>"materials 120 · models 30" — read from the VPK directory when the mod is shown in detail.</summary>
    [ObservableProperty]
    private string _filesSummary = "Leyendo archivos…";

    [ObservableProperty]
    private string _fileList = string.Empty;

    private bool _filesLoaded;

    public async Task LoadFilesAsync()
    {
        if (_filesLoaded)
        {
            return;
        }

        _filesLoaded = true;
        try
        {
            var paths = await Task.Run(() => VpkArchive.Open(Mod.FullPath).Entries.Select(e => e.Path).Order(StringComparer.Ordinal).ToList());
            var folders = paths.GroupBy(p => p.Contains('/', StringComparison.Ordinal) ? p[..p.IndexOf('/', StringComparison.Ordinal)] : "(raíz)")
                .OrderByDescending(g => g.Count())
                .Select(g => $"{g.Key} {g.Count()}");
            FilesSummary = $"{paths.Count} archivo(s): {string.Join(" · ", folders)}";
            FileList = string.Join(Environment.NewLine, paths.Take(200)) + (paths.Count > 200 ? $"{Environment.NewLine}… y {paths.Count - 200} más" : string.Empty);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException or InvalidDataException)
        {
            FilesSummary = "No se pudo leer la lista de archivos de este VPK.";
        }
    }

    public static string FormatSize(long bytes) =>
        bytes >= 1024L * 1024 * 1024 ? $"{bytes / 1024d / 1024 / 1024:0.00} GB"
        : bytes >= 1024 * 1024 ? $"{bytes / 1024d / 1024:0.0} MB"
        : $"{Math.Max(1, bytes / 1024)} KB";
}

/// <summary>A library category with its live count; Group null means «Todos».</summary>
public sealed partial class CategoryFilter(ModGroup? group, string label, string glyph) : ObservableObject
{
    public ModGroup? Group { get; } = group;
    public string Label { get; } = label;
    public string Glyph { get; } = glyph;
    public bool IsCrosshair => Group == ModGroup.Weapons;

    [ObservableProperty]
    private int _count;
}

public enum CompatFilter
{
    All,
    Compatible,
    Warnings,
    CampaignOnly,
    Incompatible,
    Unknown,
    Maps,
    VScript,
    Conflicts,
    Packaged,
}

public sealed record CompatFilterOption(CompatFilter Value, string Label)
{
    public override string ToString() => Label;
}

public sealed partial class LibraryViewModel : PageViewModel
{
    public LibraryViewModel(AppState state)
        : base(state)
    {
        State.LibraryReloaded += OnLibraryReloaded;
        CategoryFilters =
        [
            new(null, "Todos los mods", ""),
            new(ModGroup.Weapons, "Armas", string.Empty),
            new(ModGroup.Characters, "Personajes", ""),
            new(ModGroup.Infected, "Infectados", ""),
            new(ModGroup.Textures, "Texturas", ""),
            new(ModGroup.Models, "Modelos", ""),
            new(ModGroup.Sounds, "Sonidos", ""),
            new(ModGroup.Interface, "HUD e interfaz", ""),
            new(ModGroup.Effects, "Efectos", ""),
            new(ModGroup.Maps, "Mapas", ""),
            new(ModGroup.Scripts, "Scripts y VScript", ""),
            new(ModGroup.Other, "Otros", ""),
        ];
        _selectedCategory = CategoryFilters[0];
        CompatFilters =
        [
            new(CompatFilter.All, "Toda compatibilidad"),
            new(CompatFilter.Compatible, "Compatibles con Versus"),
            new(CompatFilter.Warnings, "Con advertencias"),
            new(CompatFilter.CampaignOnly, "Solo campaña"),
            new(CompatFilter.Incompatible, "Incompatibles"),
            new(CompatFilter.Unknown, "Sin determinar"),
            new(CompatFilter.Maps, "Mapas"),
            new(CompatFilter.VScript, "VScript"),
            new(CompatFilter.Conflicts, "Con conflicto"),
            new(CompatFilter.Packaged, "En el paquete"),
        ];
        _compat = CompatFilters[0];
    }

    public override string Title => "ModLoader";
    public override string Glyph => "";

    public ObservableCollection<ModItemViewModel> Items { get; } = [];
    public IReadOnlyList<CategoryFilter> CategoryFilters { get; }
    public IReadOnlyList<CompatFilterOption> CompatFilters { get; }
    public IReadOnlyList<string> Sorts { get; } = ["Ordenar: título", "Ordenar: recientes", "Ordenar: tamaño", "Ordenar: categoría"];

    [ObservableProperty]
    private string _query = string.Empty;

    [ObservableProperty]
    private CategoryFilter _selectedCategory;

    [ObservableProperty]
    private CompatFilterOption _compat;

    [ObservableProperty]
    private bool _favoritesOnly;

    [ObservableProperty]
    private bool _enabledOnly;

    [ObservableProperty]
    private bool _selectedOnly;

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

    [ObservableProperty]
    private string _emptyText = string.Empty;

    // Library-wide counters for the stat cards.
    [ObservableProperty]
    private int _totalCount;

    [ObservableProperty]
    private int _compatibleCount;

    [ObservableProperty]
    private int _campaignCount;

    [ObservableProperty]
    private int _incompatibleCount;

    [ObservableProperty]
    private int _conflictCount;

    [ObservableProperty]
    private int _packagedCount;

    // Selection and package bar.
    [ObservableProperty]
    private int _selectedCount;

    [ObservableProperty]
    private string _selectionText = "ninguno";

    [ObservableProperty]
    private string _packageText = string.Empty;

    [ObservableProperty]
    private string _packagePath = string.Empty;

    partial void OnQueryChanged(string value) => Rebuild();
    partial void OnSelectedCategoryChanged(CategoryFilter value) => Rebuild();
    partial void OnCompatChanged(CompatFilterOption value) => Rebuild();
    partial void OnFavoritesOnlyChanged(bool value) => Rebuild();
    partial void OnEnabledOnlyChanged(bool value) => Rebuild();
    partial void OnSelectedOnlyChanged(bool value) => Rebuild();
    partial void OnSortIndexChanged(int value) => Rebuild();

    partial void OnSelectedChanged(ModItemViewModel? value)
    {
        if (value is not null)
        {
            _ = value.LoadFilesAsync();
        }
    }

    /// <summary>Ticked mods survive filtering and searching; they are cleared once the package is built.</summary>
    private readonly HashSet<string> _checked = new(StringComparer.Ordinal);

    /// <summary>Mod id → titles of the packaged/active mods it shares files with. Recomputed in the background after each scan.</summary>
    private Dictionary<string, string> _conflicts = [];

    /// <summary>With the favourites filter on, un-starring must drop the item from the list immediately.</summary>
    private void OnFavoriteToggled()
    {
        if (FavoritesOnly)
        {
            Rebuild();
        }
    }

    private void OnItemSelectionChanged(ModItemViewModel item)
    {
        if (item.IsSelected)
        {
            _checked.Add(item.Mod.Id);
        }
        else
        {
            _checked.Remove(item.Mod.Id);
        }

        UpdateSelection();
    }

    private CompatStatus StatusOf(ModRecord m) => ModPresentation.Status(m, _conflicts.ContainsKey(m.Id));

    private bool MatchesCompat(ModRecord m) => Compat.Value switch
    {
        CompatFilter.Compatible => StatusOf(m) is CompatStatus.Compatible or CompatStatus.CompatibleWithWarnings,
        CompatFilter.Warnings => StatusOf(m) == CompatStatus.CompatibleWithWarnings,
        CompatFilter.CampaignOnly => StatusOf(m) == CompatStatus.CampaignOnly,
        CompatFilter.Incompatible => StatusOf(m) is CompatStatus.Incompatible or CompatStatus.Damaged,
        CompatFilter.Unknown => StatusOf(m) is CompatStatus.Unknown or CompatStatus.NotAnalyzed,
        CompatFilter.Maps => m.Versus?.Has(VersusTag.Map) == true || GroupOf(m) == ModGroup.Maps,
        CompatFilter.VScript => m.UsesVScript,
        CompatFilter.Conflicts => _conflicts.ContainsKey(m.Id),
        CompatFilter.Packaged => m.Mounted,
        _ => true,
    };

    private ModGroup GroupOf(ModRecord m) => ModPresentation.Group(Context.LibraryStore.CategoryOf(m), m.Info?.Content ?? AddonContent.None);

    private void Rebuild()
    {
        var store = Context.LibraryStore;
        var mods = State.Mods;
        var query = new LibraryQuery(Query, null, FavoritesOnly, EnabledOnly ? true : null, (LibrarySort)SortIndex);
        var selectedId = Selected?.Mod.Id;
        Items.Clear();
        foreach (var m in store.Query(mods, query))
        {
            if ((SelectedCategory.Group is { } g && GroupOf(m) != g) || !MatchesCompat(m) || (SelectedOnly && !_checked.Contains(m.Id)))
            {
                continue;
            }

            Items.Add(new ModItemViewModel(m, store, OnFavoriteToggled, OnItemSelectionChanged)
            {
                ConflictsWith = _conflicts.GetValueOrDefault(m.Id),
                IsSelected = _checked.Contains(m.Id) && m.VersusCompatible,
            });
        }

        Selected = Items.FirstOrDefault(i => i.Mod.Id == selectedId) ?? Items.FirstOrDefault();

        var groups = mods.GroupBy(GroupOf).ToDictionary(x => x.Key, x => x.Count());
        foreach (var c in CategoryFilters)
        {
            c.Count = c.Group is { } cg ? groups.GetValueOrDefault(cg) : mods.Count;
        }

        TotalCount = mods.Count;
        CompatibleCount = mods.Count(m => StatusOf(m) is CompatStatus.Compatible or CompatStatus.CompatibleWithWarnings);
        CampaignCount = mods.Count(m => StatusOf(m) == CompatStatus.CampaignOnly);
        IncompatibleCount = mods.Count(m => StatusOf(m) is CompatStatus.Incompatible or CompatStatus.Damaged);
        ConflictCount = _conflicts.Count;
        PackagedCount = mods.Count(m => m.Mounted);
        Summary = string.Format(CultureInfo.CurrentCulture, "Mostrando {0} de {1} mods", Items.Count, mods.Count);
        EmptyText = Items.Count > 0 ? string.Empty
            : !State.GameFound ? "No se ha encontrado Left 4 Dead 2. Indica su carpeta en la sección Juego."
            : mods.Count == 0 ? "Todavía no tienes mods instalados. Suscríbete a alguno en el Workshop o instala un VPK."
            : "Ningún mod coincide con la búsqueda o los filtros.";
        UpdatePackage();
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        var chosen = State.Mods.Where(m => _checked.Contains(m.Id)).ToList();
        SelectedCount = chosen.Count;
        var withConflict = chosen.Count(m => _conflicts.ContainsKey(m.Id));
        SelectionText = chosen.Count == 0
            ? "ninguno"
            : $"{chosen.Count} mod(s) · {ModItemViewModel.FormatSize(chosen.Sum(m => m.SizeBytes))}" + (withConflict > 0 ? $" · {withConflict} con conflicto" : string.Empty);
    }

    private void UpdatePackage()
    {
        var gs = Context.GameServices;
        PackagePath = gs is null ? string.Empty : Path.Combine(gs.Engine.MountDir, InstallEngine.PakName);
        var packaged = State.Mods.Where(m => m.Mounted).ToList();
        PackageText = gs is null ? "Juego no encontrado"
            : packaged.Count == 0 ? "Sin paquete Versus todavía"
            : $"{packaged.Count} mod(s) instalados · {ModItemViewModel.FormatSize(packaged.Sum(m => m.SizeBytes))} de origen";
    }

    private async void OnLibraryReloaded()
    {
        _checked.IntersectWith(State.Mods.Where(m => m.VersusCompatible).Select(m => m.Id));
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

        Rebuild();
    }

    /// <summary>Ticked mods; with nothing ticked, the highlighted one (which may be a blocked mod, so it can be deactivated).</summary>
    private List<ModRecord> Chosen() =>
        State.Mods.Where(m => _checked.Contains(m.Id)).DefaultIfEmpty(Selected?.Mod).OfType<ModRecord>().ToList();

    [RelayCommand]
    private Task Refresh() => RunAsync("Escaneando biblioteca", State.ReloadLibraryAsync);

    [RelayCommand]
    private Task Enable() => Toggle(true);

    [RelayCommand]
    private Task Disable() => Toggle(false);

    [RelayCommand]
    private void ShowCompat(CompatFilter filter)
    {
        SelectedCategory = CategoryFilters[0];
        Compat = CompatFilters.First(c => c.Value == filter);
    }

    [RelayCommand]
    private void ClearSelection()
    {
        _checked.Clear();
        foreach (var i in Items)
        {
            i.IsSelected = false;
        }

        if (SelectedOnly)
        {
            SelectedOnly = false;
        }

        UpdateSelection();
    }

    /// <summary>
    /// Versus-compatible mods go into the Versus package (mods/pak01_dir.vpk + "Game mods" in gameinfo.txt); the official
    /// addons system is not applied in Versus. Blocked mods are never packaged. Conflicts are shown before anything is written.
    /// </summary>
    private Task Toggle(bool on) => RunAsync(on ? "Preparando el paquete Versus" : "Desactivando", async () =>
    {
        var mods = Chosen();
        if (mods.Count == 0)
        {
            Status = on ? "Marca primero los mods que quieres incluir." : Status;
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
        _checked.Clear();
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

        var progress = new Progress<DownloadProgress>(p =>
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
            Dialogs.Info("Mod del Workshop", "Steam gestiona este mod. Para eliminarlo, cancela la suscripción en Steam; EITOX puede abrir su página.");
            OpenInSteam();
            return;
        }

        if (!Dialogs.Confirm("Desinstalar", $"¿Mover '{mod.DisplayTitle}' a la papelera de EITOX? Podrás recuperarlo desde la página Juego.", danger: true))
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
                Status = ConflictText;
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
        Status = lines.Count == 0 ? ConflictText : $"{lines.Count} conflicto(s) entre mods activados: se muestran en el panel del mod.";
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
