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
    public bool IsLocal => Mod.Source == ModSource.Local;
    public string SourceLabel => IsLocal ? "Local" : "Workshop";
    public string Subtitle => KnownAuthor is { } a ? $"{CategoryName} · {a}" : CategoryName;
    public string Location => Mod.FullPath;

    public string InstallState => Mod.Mounted ? "En el paquete" : Mod.EnabledInAddonList == true ? "Se carga por separado" : "Sin usar";
    public Tone InstallTone => Mod.Mounted ? Tone.Good : Mod.EnabledInAddonList == true ? Tone.Info : Tone.Warn;
    public string InstallStateText => ModPresentation.InstallState(Mod)
        + (!Mod.Mounted && Mod.EnabledInAddonList == true && CanSelect ? " Si lo añades al paquete, dejará de cargarse por separado (el archivo no se mueve)." : string.Empty);

    /// <summary>Same rule as the engine: only these can go into the Versus package.</summary>
    public bool CanSelect => Mod.VersusCompatible;

    /// <summary>Only menu/loading resources, not installed that way yet: «Instalar como local» is offered.</summary>
    public bool CanInstallLocally => Mod.CanInstallLocally && !Mod.InstalledAsLocal && !Mod.Mounted;

    public bool InstalledAsLocal => Mod.InstalledAsLocal;

    /// <summary>"Pantallas de carga y música del menú" (empty when the mod is not a menu/loading mod).</summary>
    public string LocalResourcesText => ModPresentation.LocalResourcesText(Mod);

    /// <summary>Titles of active mods that ship some of the same files with different content (set by the library page).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status), nameof(StatusLabel), nameof(StatusShort), nameof(StatusTone), nameof(Headline), nameof(Explanation), nameof(Points), nameof(Problems), nameof(Recommendation), nameof(Tags), nameof(NeedsAttention))]
    private string? _conflictsWith;

    /// <summary>Another copy of this mod in the library (same file, or same Workshop number with other content).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Problems), nameof(Tags))]
    private string? _duplicateNote;

    public CompatStatus Status => ModPresentation.Status(Mod, ConflictsWith is not null);
    public string StatusLabel => ModPresentation.Label(Status);
    public string StatusShort => ModPresentation.ShortLabel(Status);
    public Tone StatusTone => ModPresentation.ToneOf(Status);

    /// <summary>Usable, but with a warning or a conflict: a ticked row is drawn amber instead of violet.</summary>
    public bool NeedsAttention => Status is CompatStatus.CompatibleWithWarnings or CompatStatus.Unknown or CompatStatus.NotAnalyzed;

    /// <summary>The classifier read its scripts and found no game-value changes, VScript or replaced official map.</summary>
    public bool KeepsGameplay => Mod.Versus is { Verdict: VersusVerdict.Compatible } v && !v.Has(VersusTag.Gameplay) && !v.Has(VersusTag.VScript) && !v.Has(VersusTag.Map);
    public string Headline => ModPresentation.Headline(Status, ConflictsWith is not null);
    public string Explanation => ModPresentation.Explanation(Mod, Status, ConflictsWith);
    public IReadOnlyList<CompatPoint> Points => ModPresentation.Points(Mod, ConflictsWith);
    public IReadOnlyList<CompatPoint> Problems => ModPresentation.Problems(Mod, ConflictsWith, DuplicateNote);
    public string Recommendation => ModPresentation.Recommendation(Status);

    /// <summary>Status chip first, then what makes the mod special (map, VScript, conflict, repeated).</summary>
    public IReadOnlyList<TagChip> Tags
    {
        get
        {
            var chips = new List<TagChip> { new(StatusShort, StatusTone, Headline) };
            foreach (var f in Mod.Versus?.Findings ?? [])
            {
                var chip = f.Tag switch
                {
                    VersusTag.Map => new TagChip("Mapa", Tone.Info, f.Reason),
                    VersusTag.VScript => new TagChip("VScript", Tone.Info, f.Reason),
                    VersusTag.Silence => new TagChip("Silencia sonidos", Tone.Warn, f.Reason),
                    VersusTag.Gameplay => new TagChip("Valores de juego", Tone.Warn, f.Reason),
                    _ => null,
                };
                if (chip is not null && chips.All(c => c.Text != chip.Text))
                {
                    chips.Add(chip);
                }
            }

            if (ConflictsWith is not null)
            {
                chips.Add(new("Conflicto", Tone.Warn, $"Modifica archivos que también utiliza: {ConflictsWith}"));
            }

            if (CanInstallLocally)
            {
                chips.Add(new("Puede instalarse como local", Tone.Info, $"Solo contiene {LocalResourcesText.ToLowerInvariant()}: el juego los carga desde addons, sin paquete."));
            }

            if (DuplicateNote is not null)
            {
                chips.Add(new("Repetido", Tone.Info, DuplicateNote));
            }

            return chips;
        }
    }

    public string Size => FormatSize(Mod.SizeBytes);
    public bool Enabled => Mod.IsActive;
    public bool InPackage => Mod.Mounted;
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

    /// <summary>"Este mod modifica los brazos de los personajes…" — from the file paths, once the VPK has been read.</summary>
    [ObservableProperty]
    private string _whatItChanges = string.Empty;

    [ObservableProperty]
    private string _filesSummary = "Leyendo archivos…";

    [ObservableProperty]
    private string _fileList = string.Empty;

    /// <summary>"Los brazos de los personajes", "las texturas de las armas"… as a checklist (from the file paths).</summary>
    [ObservableProperty]
    private IReadOnlyList<string> _changeAreas = [];

    [ObservableProperty]
    private string _fileCount = "—";

    private bool _filesLoaded;

    public async Task LoadFilesAsync()
    {
        if (_filesLoaded)
        {
            return;
        }

        _filesLoaded = true;
        WhatItChanges = ModPresentation.WhatItDoes(Mod.Info?.Content ?? AddonContent.None);
        try
        {
            var paths = await Task.Run(() => VpkArchive.Open(Mod.FullPath).Entries.Select(e => e.Path).Order(StringComparer.Ordinal).ToList());
            var areas = ModPresentation.DescribeFiles(paths);
            ChangeAreas = [.. areas.Take(6).Select(a => char.ToUpperInvariant(a[0]) + a[1..])];
            FileCount = paths.Count.ToString(CultureInfo.CurrentCulture);
            if (areas.Count > 0)
            {
                WhatItChanges = $"Este mod modifica {ModPresentation.JoinEs([.. areas.Take(4)])}{(areas.Count > 4 ? " y más" : string.Empty)}.";
            }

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
    LocalCapable,
}

/// <summary>A compatibility filter with its live count ("Funcionan en Versus (75)").</summary>
public sealed partial class CompatFilterOption(CompatFilter value, string label) : ObservableObject
{
    public CompatFilter Value { get; } = value;
    public string Label { get; } = label;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Display))]
    private int _count = -1;

    public string Display => Count < 0 || Value == CompatFilter.All ? Label : $"{Label} ({Count})";

    public override string ToString() => Display;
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
            new(CompatFilter.Compatible, "Funcionan en Versus"),
            new(CompatFilter.Warnings, "Con advertencias"),
            new(CompatFilter.CampaignOnly, "Solo campaña"),
            new(CompatFilter.Incompatible, "Incompatibles"),
            new(CompatFilter.Unknown, "No determinados"),
            new(CompatFilter.Conflicts, "Con conflicto"),
            new(CompatFilter.Packaged, "En el paquete"),
            new(CompatFilter.LocalCapable, "Instalables como local"),
            new(CompatFilter.Maps, "Mapas"),
            new(CompatFilter.VScript, "Con VScript"),
        ];
        _compat = CompatFilters[0];
    }

    public override string Title => "ModLoader";
    public override string Glyph => "";

    public ObservableCollection<ModItemViewModel> Items { get; } = [];
    public IReadOnlyList<CategoryFilter> CategoryFilters { get; }
    public IReadOnlyList<CompatFilterOption> CompatFilters { get; }
    public IReadOnlyList<string> Origins { get; } = ["Workshop y locales", "Solo Workshop", "Solo locales"];
    public IReadOnlyList<string> Sorts { get; } = ["Ordenar: título", "Ordenar: recientes", "Ordenar: tamaño", "Ordenar: categoría"];

    [ObservableProperty]
    private string _query = string.Empty;

    [ObservableProperty]
    private CategoryFilter _selectedCategory;

    [ObservableProperty]
    private CompatFilterOption _compat;

    [ObservableProperty]
    private int _originIndex;

    [ObservableProperty]
    private bool _favoritesOnly;

    [ObservableProperty]
    private bool _enabledOnly;

    [ObservableProperty]
    private bool _selectedOnly;

    [ObservableProperty]
    private int _sortIndex;

    /// <summary>Cards with large previews instead of rows (the choice lasts while EITOX is open).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListView))]
    private bool _isGridView;

    public bool IsListView
    {
        get => !IsGridView;
        set => IsGridView = !value;
    }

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

    /// <summary>Things in addons/ EITOX cannot read (folders, renamed VPKs), shown as a notice.</summary>
    [ObservableProperty]
    private string _unsupportedText = string.Empty;

    [ObservableProperty]
    private int _totalCount;

    [ObservableProperty]
    private int _packagedCount;

    [ObservableProperty]
    private int _conflictCount;

    [ObservableProperty]
    private int _selectedCount;

    [ObservableProperty]
    private int _compatibleCount;

    [ObservableProperty]
    private int _warningCount;

    [ObservableProperty]
    private int _incompatibleCount;

    /// <summary>"8 mods" and "186.3 MB" for the package bar.</summary>
    [ObservableProperty]
    private string _selectedSizeText = "0 KB";

    [ObservableProperty]
    private string _selectionText = "ninguno";

    [ObservableProperty]
    private string _packageText = string.Empty;

    [ObservableProperty]
    private string _packagePath = string.Empty;

    /// <summary>Load order chosen in «Resolver conflictos» for the current selection; used when the package is created.</summary>
    private IReadOnlyList<string>? _chosenPriority;
    private IReadOnlySet<string>? _chosenRemoved;

    partial void OnQueryChanged(string value) => Rebuild();
    partial void OnSelectedCategoryChanged(CategoryFilter value) => Rebuild();
    partial void OnCompatChanged(CompatFilterOption value) => Rebuild();
    partial void OnOriginIndexChanged(int value) => Rebuild();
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

    /// <summary>Mod id → titles of the packaged/active mods it shares different files with. Recomputed after each scan.</summary>
    private Dictionary<string, string> _conflicts = [];

    private IReadOnlyDictionary<string, string> _duplicates = new Dictionary<string, string>();

    private void OnFavoriteToggled()
    {
        if (FavoritesOnly)
        {
            Rebuild();
        }
    }

    private void OnItemSelectionChanged(ModItemViewModel item)
    {
        var changed = item.IsSelected ? _checked.Add(item.Mod.Id) : _checked.Remove(item.Mod.Id);
        if (changed)
        {
            _chosenPriority = null;
            _chosenRemoved = null;
        }

        UpdateSelection();
    }

    private CompatStatus StatusOf(ModRecord m) => ModPresentation.Status(m, _conflicts.ContainsKey(m.Id));

    private bool MatchesCompat(ModRecord m, CompatFilter filter) => filter switch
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
        CompatFilter.LocalCapable => m.CanInstallLocally,
        _ => true,
    };

    private bool MatchesOrigin(ModRecord m) => OriginIndex switch
    {
        1 => m.Source == ModSource.Workshop,
        2 => m.Source == ModSource.Local,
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
            if ((SelectedCategory.Group is { } g && GroupOf(m) != g) || !MatchesCompat(m, Compat.Value) || !MatchesOrigin(m) || (SelectedOnly && !_checked.Contains(m.Id)))
            {
                continue;
            }

            Items.Add(new ModItemViewModel(m, store, OnFavoriteToggled, OnItemSelectionChanged)
            {
                ConflictsWith = _conflicts.GetValueOrDefault(m.Id),
                DuplicateNote = _duplicates.GetValueOrDefault(m.Id),
                IsSelected = _checked.Contains(m.Id) && m.VersusCompatible,
            });
        }

        Selected = Items.FirstOrDefault(i => i.Mod.Id == selectedId) ?? Items.FirstOrDefault();

        var groups = mods.GroupBy(GroupOf).ToDictionary(x => x.Key, x => x.Count());
        foreach (var c in CategoryFilters)
        {
            c.Count = c.Group is { } cg ? groups.GetValueOrDefault(cg) : mods.Count;
        }

        foreach (var c in CompatFilters)
        {
            c.Count = mods.Count(m => MatchesCompat(m, c.Value));
        }

        TotalCount = mods.Count;
        CompatibleCount = mods.Count(m => StatusOf(m) == CompatStatus.Compatible);
        WarningCount = mods.Count(m => MatchesCompat(m, CompatFilter.Warnings));
        IncompatibleCount = mods.Count(m => MatchesCompat(m, CompatFilter.Incompatible));
        PackagedCount = mods.Count(m => m.Mounted);
        ConflictCount = _conflicts.Count;
        var locals = mods.Count(m => m.Source == ModSource.Local);
        Summary = string.Format(CultureInfo.CurrentCulture, "{0} de {1} mods · {2} del Workshop · {3} locales", Items.Count, mods.Count, mods.Count - locals, locals);
        EmptyText = Items.Count > 0 ? string.Empty
            : !State.GameFound ? "No se ha encontrado Left 4 Dead 2. Indica su carpeta en la sección Juego."
            : mods.Count == 0 ? "Todavía no tienes mods. Suscríbete a alguno en el Workshop o usa «Más acciones › Instalar VPK»."
            : "Ningún mod coincide con la búsqueda o los filtros.";
        UpdatePackage();
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        var chosen = State.Mods.Where(m => _checked.Contains(m.Id)).ToList();
        SelectedCount = chosen.Count;
        SelectedSizeText = ModItemViewModel.FormatSize(chosen.Sum(m => m.SizeBytes));
        var warn = chosen.Count(m => StatusOf(m) != CompatStatus.Compatible);
        SelectionText = chosen.Count == 0
            ? "ninguno"
            : $"{chosen.Count} mod(s) · {ModItemViewModel.FormatSize(chosen.Sum(m => m.SizeBytes))}" + (warn > 0 ? $" · {warn} con advertencias" : string.Empty);
    }

    private void UpdatePackage()
    {
        var gs = Context.GameServices;
        PackagePath = gs is null ? string.Empty : Path.Combine(gs.Engine.MountDir, InstallEngine.PakName);
        var packaged = State.Mods.Where(m => m.Mounted).ToList();
        PackageText = gs is null ? "Juego no encontrado"
            : packaged.Count == 0 ? "Todavía no has creado tu paquete"
            : $"{packaged.Count} mod(s) instalados en tu juego";
    }

    private async void OnLibraryReloaded()
    {
        _checked.IntersectWith(State.Mods.Where(m => m.VersusCompatible).Select(m => m.Id));
        Rebuild();
        var mods = State.Mods;
        var active = mods.Where(m => m.IsActive && m.VersusCompatible).ToList();
        var titles = mods.ToDictionary(m => m.Id, m => m.DisplayTitle);
        try
        {
            var found = await Task.Run(() => ConflictDetector.FindConflicts(active));
            _conflicts = found.SelectMany(c => c.ModIds.Select(id => (id, others: c.ModIds.Where(o => o != id))))
                .GroupBy(x => x.id)
                .ToDictionary(g => g.Key, g => string.Join(", ", g.SelectMany(x => x.others).Distinct().Select(o => titles.GetValueOrDefault(o, o))));
            var duplicates = await Task.Run(() => ConflictDetector.FindDuplicates(mods));
            _duplicates = PackageGuide.DescribeDuplicates(mods, duplicates);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _conflicts = [];
        }

        var odd = Context.GameServices is { } gs ? LibraryScanner.FindUnsupported(gs.Game) : [];
        UnsupportedText = odd.Count == 0 ? string.Empty
            : $"{odd.Count} elemento(s) de tu carpeta addons no son mods que el juego cargue: " +
              string.Join("; ", odd.Take(4).Select(o => $"{Path.GetFileName(o.Path)} ({o.Reason})")) + (odd.Count > 4 ? "…" : string.Empty);
        Rebuild();
    }

    /// <summary>Ticked mods; with nothing ticked, the highlighted one (which may be a blocked mod, so it can be deactivated).</summary>
    private List<ModRecord> Chosen() =>
        State.Mods.Where(m => _checked.Contains(m.Id)).DefaultIfEmpty(Selected?.Mod).OfType<ModRecord>().ToList();

    [RelayCommand]
    private Task Refresh() => RunAsync("Analizando la biblioteca", State.ReloadLibraryAsync);

    /// <summary>«Crear e instalar paquete».</summary>
    [RelayCommand]
    private Task Enable() => RunAsync("Preparando el paquete Versus", async () =>
    {
        var chosen = State.Mods.Where(m => _checked.Contains(m.Id)).ToList();
        if (chosen.Count == 0)
        {
            Status = "Marca primero los mods que quieres añadir (o usa «Seleccionar compatibles»).";
            return;
        }

        var enable = chosen.Where(m => m.VersusCompatible).ToList();
        await BuildPackageAsync(enable, [], [], "Creando e instalando el paquete");
    });

    /// <summary>Old «Desactivar»: takes the ticked (or highlighted) mods out of the package and keeps them switched off.</summary>
    [RelayCommand]
    private Task Disable() => RunAsync("Desactivando", async () =>
    {
        var mods = Chosen();
        if (mods.Count == 0 || !Dialogs.Confirm("Desactivar del todo",
                $"Se quitarán del paquete y se desactivarán por completo {mods.Count} mod(s):{Environment.NewLine}{string.Join(Environment.NewLine, mods.Take(8).Select(m => "• " + m.DisplayTitle))}{Environment.NewLine}{Environment.NewLine}Los archivos no se borran. ¿Continuar?"))
        {
            return;
        }

        await BuildPackageAsync([], mods, [], "Desactivando");
    });

    /// <summary>Takes the highlighted mod out of the package and gives it back the loading it had before (separately, or off).</summary>
    [RelayCommand]
    private Task Release() => RunAsync("Sacando del paquete", async () =>
    {
        if (Selected?.Mod is not { Mounted: true } mod)
        {
            return;
        }

        await BuildPackageAsync([], [], [mod], "Sacando del paquete");
    });

    /// <summary>
    /// Plans, shows conflicts when they have not been resolved yet, shows the summary and only then writes. A failure keeps the
    /// previous package (the engine builds aside and swaps only after verifying).
    /// </summary>
    private async Task BuildPackageAsync(List<ModRecord> enable, List<ModRecord> disable, List<ModRecord> release, string working)
    {
        var engine = Context.RequireGame().Engine;
        var library = State.Mods;
        var mountedIds = engine.GetMountState() is { IsMounted: true } st ? st.ModIds : [];
        var plan = await Task.Run(() => engine.PlanVersus(enable, disable, library, _chosenPriority, _chosenRemoved, release));
        if (enable.Count > 0 && plan.Conflicts.Count > 0 && _chosenPriority is null)
        {
            var resolution = new ConflictResolutionViewModel(plan);
            if (!Dialogs.ResolveConflicts(resolution))
            {
                Status = "Cancelado: no se ha cambiado nada.";
                return;
            }

            plan = await Task.Run(() => engine.PlanVersus(enable, disable, library, resolution.Priority, resolution.Removed, release));
        }

        var summary = PackageGuide.Summarize(plan, mountedIds);
        if (!Dialogs.ConfirmPackage(summary))
        {
            Status = "Cancelado: no se ha cambiado nada.";
            return;
        }

        Status = $"{working}: {plan.Included.Count} mod(s)…";
        var result = await Task.Run(() => engine.ApplyVersusPlan(plan));
        _checked.Clear();
        _chosenPriority = null;
        _chosenRemoved = null;

        // Every package generated here is also kept in «Paquetes de mods» (an identical one is reused, none is overwritten).
        var saved = string.Empty;
        var packages = Context.RequireGame().Packages;
        if (result.Mounted.Count > 0)
        {
            var (package, created) = await Task.Run(() => packages.RecordGenerated(result.Mounted, library));
            saved = created ? $" Guardado en «Paquetes de mods» como «{package.Name}»." : $" Coincide con tu paquete «{package.Name}».";
        }
        else
        {
            packages.ClearActive();
        }

        await State.ReloadLibraryAsync();
        Status = result.Mounted.Count == 0
            ? "✓ Paquete Versus quitado: el juego vuelve a como estaba."
            : $"✓ Paquete instalado con {result.Mounted.Count} mod(s)" +
              (result.Excluded.Count > 0 ? $" · {result.Excluded.Count} no incluido(s)" : string.Empty) +
              "." + saved + " Reinicia el juego para verlo.";
    }

    [RelayCommand]
    private void SelectCompatible()
    {
        var pick = PackageGuide.SelectAllCompatible(State.Mods.Where(m => !m.Mounted), _conflicts.Keys.ToHashSet(StringComparer.Ordinal));
        var targets = pick.Automatic.ToList();
        if (pick.NeedConfirmation.Count > 0 && Dialogs.Confirm("Mods con advertencias",
                $"Se marcarán {pick.Automatic.Count} mod(s) que funcionan en Versus.{Environment.NewLine}{Environment.NewLine}" +
                $"Otros {pick.NeedConfirmation.Count} funcionan pero tienen alguna advertencia o no se pudo determinar si funcionan:{Environment.NewLine}" +
                string.Join(Environment.NewLine, pick.NeedConfirmation.Take(10).Select(m => $"• {m.DisplayTitle}: {ModPresentation.Headline(StatusOf(m), _conflicts.ContainsKey(m.Id))}")) +
                (pick.NeedConfirmation.Count > 10 ? $"{Environment.NewLine}… y {pick.NeedConfirmation.Count - 10} más" : string.Empty) +
                $"{Environment.NewLine}{Environment.NewLine}¿Marcarlos también?"))
        {
            targets.AddRange(pick.NeedConfirmation);
        }

        foreach (var m in targets)
        {
            _checked.Add(m.Id);
        }

        _chosenPriority = null;
        _chosenRemoved = null;
        Rebuild();
        Status = targets.Count == 0
            ? "No hay mods nuevos que se puedan añadir: los compatibles ya están en tu paquete."
            : $"✓ {targets.Count} mod(s) marcados. Los de campaña e incompatibles se han dejado fuera ({pick.Blocked}).";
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

        _chosenPriority = null;
        _chosenRemoved = null;
        UpdateSelection();
    }

    /// <summary>«Guía»: the three steps of the page in plain words.</summary>
    [RelayCommand]
    private void ShowGuide() => Dialogs.Info("Cómo crear tu paquete Versus",
        "1. Marca los mods que quieres usar. Los verdes funcionan en Versus; los amarillos también, pero lee su advertencia.\n\n" +
        "2. Si dos mods cambian lo mismo, pulsa «Resolver conflictos» y arrastra el que prefieras arriba.\n\n" +
        "3. Pulsa «Crear e instalar paquete». Verás un resumen y nada cambia hasta que aceptes. El paquete se guarda también en «Paquetes de mods».\n\n" +
        "Los mods de pantallas de carga y del menú pueden instalarse como local, sin paquete.");

    [RelayCommand]
    private void ShowCompat(CompatFilter filter)
    {
        SelectedCategory = CategoryFilters[0];
        Compat = CompatFilters.First(c => c.Value == filter);
    }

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
    private Task DownloadWorkshopPrompt()
    {
        var input = Dialogs.Prompt("Descargar del Workshop", "Pega el enlace del mod en steamcommunity.com o escribe su número.", "https://steamcommunity.com/sharedfiles/filedetails/?id=…");
        if (input is null)
        {
            return Task.CompletedTask;
        }

        WorkshopInput = input;
        return DownloadWorkshop();
    }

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

    /// <summary>
    /// «Resolver conflictos». With mods ticked: shows the conflicts the package would have with them and remembers the chosen
    /// order for «Crear e instalar paquete» (nothing is written). With nothing ticked: reviews the installed package and
    /// rebuilds it only if the order changed and the user confirms the summary.
    /// </summary>
    [RelayCommand]
    private Task FindConflicts() => RunAsync("Buscando conflictos", async () =>
    {
        var engine = Context.RequireGame().Engine;
        var library = State.Mods;
        var chosen = library.Where(m => _checked.Contains(m.Id) && m.VersusCompatible).ToList();
        if (chosen.Count > 0 || library.Any(m => m.Mounted))
        {
            var plan = await Task.Run(() => engine.PlanVersus(chosen, [], library, _chosenPriority, _chosenRemoved));
            if (plan.Conflicts.Count == 0 && plan.ModelMixes.Count == 0)
            {
                ConflictText = plan.IdenticalFiles.Count > 0
                    ? $"Sin conflictos. {plan.IdenticalFiles.Count} archivo(s) compartidos son idénticos: no son un problema."
                    : "Sin conflictos entre los mods del paquete.";
                Status = ConflictText;
                return;
            }

            var resolution = new ConflictResolutionViewModel(plan);
            if (!Dialogs.ResolveConflicts(resolution))
            {
                Status = "Cancelado: el orden no ha cambiado.";
                return;
            }

            if (chosen.Count > 0)
            {
                _chosenPriority = resolution.Priority;
                _chosenRemoved = resolution.Removed;
                Status = "✓ Orden guardado: se usará al pulsar «Crear e instalar paquete».";
                return;
            }

            if (!resolution.Changed)
            {
                Status = "El orden no ha cambiado.";
                return;
            }

            _chosenPriority = resolution.Priority;
            _chosenRemoved = resolution.Removed;
            await BuildPackageAsync([], [], [], "Regenerando el paquete con el nuevo orden");
            return;
        }

        var active = library.Where(m => m.IsActive).ToList();
        var conflicts = await Task.Run(() => ConflictDetector.FindConflicts(active));
        var titles = library.ToDictionary(m => m.Id, m => m.DisplayTitle);
        var lines = conflicts.GroupBy(c => string.Join(" ↔ ", c.ModIds.Select(id => titles.GetValueOrDefault(id, id))))
            .Select(g => $"{g.Key}: {g.Count()} archivo(s)")
            .ToList();
        ConflictText = lines.Count == 0 ? "Sin conflictos: marca mods para revisarlos antes de crear el paquete." : string.Join(Environment.NewLine, lines);
        Status = ConflictText.Split(Environment.NewLine)[0];
    });

    /// <summary>«Instalar como local»: menu/loading mods load from addons/ on their own, outside any package.</summary>
    [RelayCommand]
    private Task InstallLocal() => RunAsync("Instalando como local", async () =>
    {
        if (Selected?.Mod is not { } mod)
        {
            return;
        }

        var how = mod.Source == ModSource.Workshop
            ? "Se copiará a tu carpeta addons y el juego lo cargará desde ahí, también en el menú. La versión del Workshop se desactiva para que no se cargue dos veces; tu suscripción no cambia."
            : "Se activará en tu carpeta addons y el juego lo cargará desde ahí, también en el menú.";
        if (!Dialogs.Confirm("Instalar como local",
                $"«{mod.DisplayTitle}» solo contiene {ModPresentation.LocalResourcesText(mod).ToLowerInvariant()}.{Environment.NewLine}{Environment.NewLine}{how}{Environment.NewLine}{Environment.NewLine}Antes se guarda una copia de addonlist.txt. Mientras esté instalado así, no se podrá añadir a paquetes.",
                confirmText: "Instalar como local"))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Engine.InstallAsLocal(mod, State.Mods));
        await State.ReloadLibraryAsync();
        Status = $"✓ «{mod.DisplayTitle}» instalado como local.";
    });

    [RelayCommand]
    private Task RemoveLocal() => RunAsync("Quitando la instalación local", async () =>
    {
        if (Selected?.Mod is not { } mod)
        {
            return;
        }

        var copy = mod.LocalCopyPath is not null || mod.LocalCopyOf is not null;
        if (!Dialogs.Confirm("Quitar instalación local", copy
                ? "La copia local se moverá a la papelera de EITOX (se puede recuperar) y la versión del Workshop volverá a cargarse como antes."
                : "Se desactivará en addonlist.txt; el archivo no se borra. Después podrás añadirlo a un paquete.", confirmText: "Quitar"))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Engine.RemoveLocalInstall(mod));
        await State.ReloadLibraryAsync();
        Status = $"✓ «{mod.DisplayTitle}» ya no está instalado como local.";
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
    private void OpenLocation()
    {
        if (Selected?.Mod.FullPath is { } path && File.Exists(path))
        {
            System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\"")?.Dispose();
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
            Status = "No hay paquete Versus que exportar: crea primero tu paquete.";
            return;
        }

        var path = Dialogs.SaveFile($"Paquete de EITOX (*{PackArchive.Extension})|*{PackArchive.Extension}", $"Versus {DateTime.Now:yyyy-MM-dd}{PackArchive.Extension}");
        if (path is null)
        {
            return;
        }

        var choice = Dialogs.Choose("Exportar paquete",
            $"¿Qué quieres guardar en el archivo?{Environment.NewLine}{Environment.NewLine}Completo: incluye los {ordered.Count} VPK (para compartir sin Workshop).{Environment.NewLine}Solo la lista: nombres y orden.",
            "Completo", "Solo la lista");
        if (choice is not { } include)
        {
            return;
        }

        var profile = new Profile { Name = Path.GetFileNameWithoutExtension(path), Mode = LoadMode.SearchPath, Mods = [.. ordered.Select(m => ModRef.From(m, withHash: true))] };
        await Task.Run(() => PackArchive.Export(profile, State.Mods, path, include));
        Status = $"✓ Paquete exportado: {path}";
    });
}
