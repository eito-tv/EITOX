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

/// <summary>A mod in a visual confirmation list: thumbnail, title and a short state pill (reason on hover).</summary>
public sealed record ModPill(string Title, string? Preview, string Pill, Tone Tone, string Reason);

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

    /// <summary>Why the checkbox is locked (installed as local, map, campaign/zombie mode…); null when it can be ticked.</summary>
    public string? LockReason => ModPresentation.LockReason(Mod);

    public string CheckTip => LockReason ?? Headline;

    /// <summary>
    /// Changes game values (damage, ammo…): those only apply on the server, so the mod does something only in matches the
    /// player hosts. «Seleccionar todos» never ticks it.
    /// </summary>
    public static bool IsHostOnly(ModRecord mod) => mod.Versus?.Has(VersusTag.Gameplay) == true;

    /// <summary>Only menu/loading resources, not installed that way yet: «Instalar como local» is offered.</summary>
    public bool CanInstallLocally => Mod.CanInstallLocally && !Mod.InstalledAsLocal && !Mod.Mounted;

    public bool InstalledAsLocal => Mod.InstalledAsLocal;

    /// <summary>"Pantallas de carga y música del menú" (empty when the mod is not a menu/loading mod).</summary>
    public string LocalResourcesText => ModPresentation.LocalResourcesText(Mod);

    /// <summary>Titles of active mods that ship some of the same files with different content (set by the library page).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status), nameof(StatusLabel), nameof(StatusShort), nameof(StatusTone), nameof(Headline), nameof(CheckTip), nameof(Explanation), nameof(Points), nameof(Problems), nameof(Recommendation), nameof(Tags), nameof(NeedsAttention))]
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
                    VersusTag.Gameplay => new TagChip("Solo si eres Host", Tone.Warn,
                        $"{f.Reason} Estos valores solo cuentan en las partidas que alojas tú; «Seleccionar todos» no lo marca. Márcalo a mano si vas a ser el host."),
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
        : bytes == 0 ? "0 KB"
        : $"{Math.Max(1, bytes / 1024)} KB";
}

/// <summary>
/// One option of a side-panel filter section, with its live count. Several can be ticked at once; the «Todos» option
/// (<see cref="IsAll"/>) stands for none and comes back on its own when everything else is unticked.
/// </summary>
public abstract partial class FilterOption(string label, bool isAll) : ObservableObject
{
    public string Label { get; } = label;
    public bool IsAll { get; } = isAll;

    [ObservableProperty]
    private int _count;

    [ObservableProperty]
    private bool _isChecked = isAll;

    /// <summary>Set by the library page: runs after the user ticks or unticks the option.</summary>
    public Action<FilterOption>? Toggled { get; set; }

    partial void OnIsCheckedChanged(bool value) => Toggled?.Invoke(this);
}

/// <summary>A library category; Group null means «Todos».</summary>
public sealed class CategoryFilter(ModGroup? group, string label, string glyph) : FilterOption(label, group is null)
{
    public ModGroup? Group { get; } = group;
    public string Glyph { get; } = glyph;
    public bool IsCrosshair => Group == ModGroup.Weapons;
}

/// <summary>Where the mod comes from; Source null means «Todos».</summary>
public sealed class OriginFilter(ModSource? source, string label) : FilterOption(label, source is null)
{
    public ModSource? Source { get; } = source;
}

public enum CompatFilter
{
    All,
    Compatible,
    Warnings,
    CampaignOnly,
    Incompatible,
    Unknown,
    Conflicts,
    Packaged,
    LocalCapable,
}

/// <summary>A compatibility filter with its colour dot (none for «Todas»).</summary>
public sealed class CompatFilterOption(CompatFilter value, string label, Tone? tone) : FilterOption(label, value == CompatFilter.All)
{
    public CompatFilter Value { get; } = value;
    public Tone? Tone { get; } = tone;
    public bool HasTone => Tone is not null;
}

public sealed partial class LibraryViewModel : PageViewModel
{
    public LibraryViewModel(AppState state)
        : base(state)
    {
        State.LibraryReloaded += OnLibraryReloaded;
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.GameRunning))
            {
                RefreshActions();
            }
        };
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
        CompatFilters =
        [
            new(CompatFilter.All, "Todas", null),
            new(CompatFilter.Compatible, "Funcionan en Versus", Tone.Good),
            new(CompatFilter.CampaignOnly, "Solo campaña", Tone.Campaign),
            new(CompatFilter.Warnings, "Con advertencias", Tone.Warn),
            new(CompatFilter.Packaged, "En el paquete", Tone.Info),
            new(CompatFilter.Incompatible, "Incompatibles", Tone.Bad),
            new(CompatFilter.Unknown, "No determinados", Tone.Info),
            new(CompatFilter.Conflicts, "Con conflicto", Tone.Warn),
            new(CompatFilter.LocalCapable, "Instalables como local", Tone.Info),
        ];
        OriginFilters = [new(null, "Todos"), new(ModSource.Workshop, "Workshop"), new(ModSource.Local, "Locales")];
        foreach (var o in CategoryFilters)
        {
            o.Toggled = c => OnFilterToggled(CategoryFilters, c);
        }

        foreach (var o in CompatFilters)
        {
            o.Toggled = c => OnFilterToggled(CompatFilters, c);
        }

        foreach (var o in OriginFilters)
        {
            o.Toggled = c => OnFilterToggled(OriginFilters, c);
        }
    }

    public override string Title => "ModLoader";
    public override string Glyph => "";

    public ObservableCollection<ModItemViewModel> Items { get; } = [];
    public IReadOnlyList<CategoryFilter> CategoryFilters { get; }
    public IReadOnlyList<CompatFilterOption> CompatFilters { get; }
    public IReadOnlyList<OriginFilter> OriginFilters { get; }

    /// <summary>"Todos", "Armas, Personajes" or "3 seleccionadas": shown on each closed section of the side panel.</summary>
    public string CategorySummary => SummaryOf(CategoryFilters);
    public string CompatSummary => SummaryOf(CompatFilters);
    public string OriginSummary => SummaryOf(OriginFilters);

    /// <summary>Same order as <see cref="LibrarySort"/>.</summary>
    public IReadOnlyList<string> Sorts { get; } = ["Título", "Fecha", "Tamaño", "Categoría"];

    [ObservableProperty]
    private string _query = string.Empty;


    [ObservableProperty]
    private bool _favoritesOnly;

    [ObservableProperty]
    private bool _enabledOnly;

    [ObservableProperty]
    private bool _selectedOnly;

    [ObservableProperty]
    private int _sortIndex;

    /// <summary>Cards with large previews (default) or rows; the choice lasts while EITOX is open.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListView))]
    private bool _isGridView = true;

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

    /// <summary>Size of the ticked mods for the weight bar: orange past 2 GB, red past the recommended 2.5 GB (never a block).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CapacityPercent), nameof(CapacityPercentText), nameof(Capacity), nameof(CapacityWarning))]
    private long _selectedBytes;

    public double CapacityPercent => Math.Min(100, SelectedBytes * 100d / PackageGuide.MaxRecommendedBytes);
    public string CapacityPercentText => $"{SelectedBytes * 100d / PackageGuide.MaxRecommendedBytes:0}%";
    public CapacityLevel Capacity => PackageGuide.Capacity(SelectedBytes);
    public string? CapacityWarning => PackageGuide.CapacityWarning(SelectedBytes);

    private bool HasPackage => State.Mods.Any(m => m.Mounted);

    /// <summary>The ticks differ from the installed package (or its order or a mod's files changed): «Actualizar» has work to do.</summary>
    private bool PackageChanged =>
        !_checked.SetEquals(State.Mods.Where(m => m.Mounted).Select(m => m.Id)) || _chosenPriority is not null || _packageOutdated;

    /// <summary>Protected mode, shared by «Crear» and «Actualizar» (the 2.5 GB weight is a warning, not a block).</summary>
    private bool CanWrite => !State.GameRunning && _checked.Count > 0;

    public bool CanCreate => CanWrite && !HasPackage;
    public bool CanUpdate => CanWrite && HasPackage && PackageChanged;
    public bool CanVanilla => !State.GameRunning && HasPackage;

    /// <summary>Why nothing can be installed right now (empty when it can), shown above the action buttons.</summary>
    public string BlockedText => State.GameRunning ? "Cierra L4D2 para instalar"
        : HasPackage && _checked.Count > 0 && !PackageChanged ? "Tu paquete ya tiene exactamente los mods marcados"
        : string.Empty;

    /// <summary>A packaged mod was updated (Workshop) after the package was built: rebuilding picks the new files up.</summary>
    private bool _packageOutdated;

    /// <summary>Re-evaluates the action buttons after the ticks, the package or the game state change.</summary>
    private void RefreshActions()
    {
        OnPropertyChanged(nameof(BlockedText));
        CreateCommand.NotifyCanExecuteChanged();
        UpdateCommand.NotifyCanExecuteChanged();
        VanillaCommand.NotifyCanExecuteChanged();
    }

    /// <summary>The (i) next to the weight: why the limit is 2.5 GB.</summary>
    [RelayCommand]
    private void ShowLimitInfo() => Dialogs.Info("Límite de peso del paquete", PackageGuide.LimitInfo);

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
        CompatFilter.Conflicts => _conflicts.ContainsKey(m.Id),
        CompatFilter.Packaged => m.Mounted,
        CompatFilter.LocalCapable => m.CanInstallLocally,
        _ => true,
    };

    private ModGroup GroupOf(ModRecord m) => ModPresentation.Group(Context.LibraryStore.CategoryOf(m), m.Info?.Content ?? AddonContent.None);

    /// <summary>Within a section any ticked option matches (Armas or Personajes); sections combine (Armas and Workshop).</summary>
    private bool MatchesFilters(ModRecord m) =>
        (CategoryFilters[0].IsChecked || CategoryFilters.Any(c => c.IsChecked && c.Group == GroupOf(m)))
        && (CompatFilters[0].IsChecked || CompatFilters.Any(c => c.IsChecked && MatchesCompat(m, c.Value)))
        && (OriginFilters[0].IsChecked || OriginFilters.Any(o => o.IsChecked && o.Source == m.Source));

    private bool _syncingFilters;

    /// <summary>«Todos» and the other options exclude each other; unticking everything brings «Todos» back.</summary>
    private void OnFilterToggled(IReadOnlyList<FilterOption> section, FilterOption changed)
    {
        if (_syncingFilters)
        {
            return;
        }

        _syncingFilters = true;
        if (changed.IsChecked)
        {
            foreach (var o in section.Where(o => o != changed && (changed.IsAll || o.IsAll)))
            {
                o.IsChecked = false;
            }
        }

        if (!section.Any(o => o.IsChecked))
        {
            section[0].IsChecked = true;
        }

        _syncingFilters = false;
        FiltersChanged();
    }

    private void FiltersChanged()
    {
        OnPropertyChanged(nameof(CategorySummary));
        OnPropertyChanged(nameof(CompatSummary));
        OnPropertyChanged(nameof(OriginSummary));
        Rebuild();
    }

    private static string SummaryOf(IReadOnlyList<FilterOption> section)
    {
        var on = section.Where(o => o.IsChecked && !o.IsAll).Select(o => o.Label).ToList();
        return on.Count == 0 ? section[0].Label : on.Count <= 2 ? string.Join(", ", on) : $"{on.Count} seleccionadas";
    }

    private void Rebuild()
    {
        var store = Context.LibraryStore;
        var mods = State.Mods;
        var query = new LibraryQuery(Query, null, FavoritesOnly, EnabledOnly ? true : null, (LibrarySort)SortIndex);
        var selectedId = Selected?.Mod.Id;
        Items.Clear();
        foreach (var m in store.Query(mods, query))
        {
            if (!MatchesFilters(m) || (SelectedOnly && !_checked.Contains(m.Id)))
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

        Selected = Items.FirstOrDefault(i => i.Mod.Id == selectedId);

        var groups = mods.GroupBy(GroupOf).ToDictionary(x => x.Key, x => x.Count());
        foreach (var c in CategoryFilters)
        {
            c.Count = c.Group is { } cg ? groups.GetValueOrDefault(cg) : mods.Count;
        }

        foreach (var c in CompatFilters)
        {
            c.Count = mods.Count(m => MatchesCompat(m, c.Value));
        }

        foreach (var o in OriginFilters)
        {
            o.Count = o.Source is { } source ? mods.Count(m => m.Source == source) : mods.Count;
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
        var chosen = Chosen();
        SelectedCount = chosen.Count;
        SelectedBytes = chosen.Sum(m => m.SizeBytes);
        SelectedSizeText = ModItemViewModel.FormatSize(SelectedBytes);
        var warn = chosen.Count(m => StatusOf(m) != CompatStatus.Compatible);
        SelectionText = chosen.Count == 0
            ? "Ningún mod marcado"
            : $"{chosen.Count} marcado(s) ({SelectedSizeText})" + (warn > 0 ? $" · {warn} con advertencias" : string.Empty);
        RefreshActions();
    }

    private void UpdatePackage()
    {
        var gs = Context.GameServices;
        PackagePath = gs is null ? string.Empty : Path.Combine(gs.Engine.MountDir, InstallEngine.PakName);
        var packaged = State.Mods.Where(m => m.Mounted).ToList();
        _packageOutdated = File.Exists(PackagePath) && packaged.Any(m => m.ModifiedUtc > File.GetLastWriteTimeUtc(PackagePath));
        PackageText = gs is null ? "Juego no encontrado"
            : packaged.Count == 0 ? "Todavía no has creado tu paquete"
            : $"{packaged.Count} mod(s) instalados en tu juego";
    }

    /// <summary>
    /// The mods of the installed package come back ticked, so the ticks are the package and adding or removing one is a single
    /// click. Conflicts are only computed on demand («Conflictos»); a rescan forgets the previous result.
    /// </summary>
    private async void OnLibraryReloaded()
    {
        var before = _checked.ToHashSet(StringComparer.Ordinal);
        _checked.IntersectWith(State.Mods.Where(m => m.VersusCompatible).Select(m => m.Id));
        _checked.UnionWith(State.Mods.Where(m => m.Mounted && m.VersusCompatible).Select(m => m.Id));
        if (!_checked.SetEquals(before))
        {
            _chosenPriority = null;
            _chosenRemoved = null;
        }

        _conflicts = [];
        Rebuild();
        var mods = State.Mods;
        try
        {
            var duplicates = await Task.Run(() => ConflictDetector.FindDuplicates(mods));
            _duplicates = PackageGuide.DescribeDuplicates(mods, duplicates);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _duplicates = new Dictionary<string, string>();
        }

        var odd = Context.GameServices is { } gs ? LibraryScanner.FindUnsupported(gs.Game) : [];
        UnsupportedText = odd.Count == 0 ? string.Empty
            : $"{odd.Count} elemento(s) de tu carpeta addons no son mods que el juego cargue: " +
              string.Join("; ", odd.Take(4).Select(o => $"{Path.GetFileName(o.Path)} ({o.Reason})")) + (odd.Count > 4 ? "…" : string.Empty);
        Rebuild();
    }

    /// <summary>Exactly the ticked mods: the highlighted row never counts as a choice.</summary>
    private List<ModRecord> Chosen() => [.. State.Mods.Where(m => _checked.Contains(m.Id))];

    [RelayCommand]
    private Task Refresh() => RunAsync("Analizando la biblioteca", State.ReloadLibraryAsync);

    /// <summary>«Crear paquete»: the first package, made of the ticked mods.</summary>
    [RelayCommand(CanExecute = nameof(CanCreate))]
    private Task Create() => RunAsync("Preparando el paquete Versus", () => InstallTicksAsync("Creando e instalando el paquete"));

    /// <summary>«Actualizar paquete»: the installed package becomes exactly the ticked mods.</summary>
    [RelayCommand(CanExecute = nameof(CanUpdate))]
    private Task Update() => RunAsync("Preparando el paquete Versus", () => InstallTicksAsync("Actualizando el paquete"));

    /// <summary>
    /// «Dejar juego vanilla»: removes the package whatever is ticked (the engine deletes only its own files and the gameinfo.txt
    /// line; the mods folder stays unless EITOX's files were all it held) and every mod goes back to how it loaded before.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanVanilla))]
    private Task Vanilla() => RunAsync("Dejando el juego vanilla", () => BuildPackageAsync([], [], [], "Quitando el paquete", cleanInstall: true));

    private Task InstallTicksAsync(string working)
    {
        // Mods already packaged keep the load order they had (and the conflicts it settled); new ones go after them.
        List<string> order = [.. Context.RequireGame().Engine.GetMountState().ModIds];
        var enable = Chosen().Where(m => m.VersusCompatible).OrderBy(m => order.IndexOf(m.Id) is var i and >= 0 ? i : order.Count).ToList();
        return BuildPackageAsync(enable, [], [], working, cleanInstall: true);
    }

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
    /// <param name="cleanInstall">The package is made of <paramref name="enable"/> only; whatever was packaged before leaves it.</param>
    private async Task BuildPackageAsync(List<ModRecord> enable, List<ModRecord> disable, List<ModRecord> release, string working, bool cleanInstall = false)
    {
        var engine = Context.RequireGame().Engine;
        var library = State.Mods;
        var mountedIds = engine.GetMountState() is { IsMounted: true } st ? st.ModIds : [];
        var plan = await Task.Run(() => engine.PlanVersus(enable, disable, library, _chosenPriority, _chosenRemoved, release, cleanInstall));
        if (enable.Count > 0 && plan.Conflicts.Count > 0 && _chosenPriority is null)
        {
            var resolution = new ConflictResolutionViewModel(plan);
            if (!Dialogs.ResolveConflicts(resolution))
            {
                Status = "Cancelado: no se ha cambiado nada.";
                return;
            }

            plan = await Task.Run(() => engine.PlanVersus(enable, disable, library, resolution.Priority, resolution.Removed, release, cleanInstall));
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

        // The library never saves packages in «Paquetes de mods»; the one it installs is not any saved package.
        Context.RequireGame().Packages.ClearActive();
        await State.ReloadLibraryAsync();
        Status = result.Mounted.Count == 0
            ? "✓ Paquete Versus quitado: el juego vuelve a como estaba."
            : $"✓ Paquete instalado con {result.Mounted.Count} mod(s)" +
              (result.Excluded.Count > 0 ? $" · {result.Excluded.Count} no incluido(s)" : string.Empty) +
              ". Reinicia el juego para verlo.";
    }

    /// <summary>
    /// «Seleccionar todos», safe for public matches: only Workshop mods that work in Versus and change nothing the server decides.
    /// Mods already in the package are left as they are; host-only (game values) and local mods are never ticked here.
    /// </summary>
    [RelayCommand]
    private void SelectCompatible()
    {
        // Maps are already locked (not VersusCompatible); host-only, VScript and local mods are left for the user to tick.
        var safe = new List<ModRecord>();
        int hostOnly = 0, scripts = 0, local = 0;
        foreach (var m in State.Mods.Where(m => !m.Mounted && !_checked.Contains(m.Id) && m.VersusCompatible))
        {
            if (ModItemViewModel.IsHostOnly(m))
            {
                hostOnly++;
            }
            else if (m.UsesVScript)
            {
                scripts++;
            }
            else if (m.Source == ModSource.Local || m.InstalledAsLocal)
            {
                local++;
            }
            else
            {
                safe.Add(m);
            }
        }

        var pick = PackageGuide.SelectAllCompatible(safe, _conflicts.Keys.ToHashSet(StringComparer.Ordinal));
        var targets = pick.Automatic.ToList();
        if (pick.NeedConfirmation.Count > 0 && Dialogs.ConfirmMods("Mods con advertencias",
                $"Se marcarán {pick.Automatic.Count} mod(s) seguros. Estos {pick.NeedConfirmation.Count} también funcionan, pero conviene revisarlos:",
                [.. pick.NeedConfirmation.Select(PillOf)], "Marcarlos también", "Solo los seguros"))
        {
            targets.AddRange(pick.NeedConfirmation);
        }

        foreach (var m in targets)
        {
            _checked.Add(m.Id);
        }

        if (targets.Count > 0)
        {
            _chosenPriority = null;
            _chosenRemoved = null;
        }

        Rebuild();
        var skipped = new List<string>();
        if (hostOnly > 0)
        {
            skipped.Add($"{hostOnly} «Solo si eres Host»");
        }

        if (scripts > 0)
        {
            skipped.Add($"{scripts} con scripts");
        }

        if (local > 0)
        {
            skipped.Add($"{local} local(es)");
        }

        Status = (targets.Count == 0 ? "No hay mods nuevos seguros para marcar." : $"✓ {targets.Count} mod(s) marcados.")
            + (skipped.Count > 0 ? $" Sin marcar: {string.Join(", ", skipped)}; márcalos a mano si los quieres." : string.Empty);
    }

    /// <summary>One row of the warnings list: thumbnail, title and a short pill; the full reason only on hover.</summary>
    private ModPill PillOf(ModRecord m)
    {
        var status = StatusOf(m);
        var content = m.Info?.Content ?? AddonContent.None;
        var (text, tone) = m.Versus?.Has(VersusTag.Silence) == true ? ("Advertencia de sonido", Tone.Warn)
            : _conflicts.ContainsKey(m.Id) ? ("Conflicto", Tone.Warn)
            : status is CompatStatus.Unknown or CompatStatus.NotAnalyzed ? ("Revisar", Tone.Info)
            : (content & (AddonContent.Material | AddonContent.Particle | AddonContent.Model)) != 0 ? ("Efecto visual", Tone.Warn)
            : ("Advertencia", Tone.Warn);
        var reason = m.Versus?.Findings.FirstOrDefault(f => f.Tag is VersusTag.Warning or VersusTag.Unknown)?.Reason
            ?? ModPresentation.Headline(status, _conflicts.ContainsKey(m.Id));
        return new ModPill(m.DisplayTitle, m.PreviewPath, text, tone, reason);
    }

    /// <summary>«Desmarcar todos»: unticks everything except the mods already in the package (those are unticked one by one).</summary>
    [RelayCommand]
    private void ClearSelection()
    {
        var packaged = State.Mods.Where(m => m.Mounted).Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
        var removed = _checked.RemoveWhere(id => !packaged.Contains(id));
        foreach (var i in Items.Where(i => !i.InPackage))
        {
            i.IsSelected = false;
        }

        if (removed > 0)
        {
            _chosenPriority = null;
            _chosenRemoved = null;
        }

        if (SelectedOnly)
        {
            SelectedOnly = false;
        }

        UpdateSelection();
        if (packaged.Count > 0)
        {
            Status = "Los mods de tu paquete siguen marcados: para quitar uno, desmárcalo en su casilla.";
        }
    }

    /// <summary>«Guía»: the three steps of the page in plain words.</summary>
    [RelayCommand]
    private void ShowGuide() => Dialogs.Info("Cómo crear tu paquete Versus",
        "1. Marca los mods que quieres usar. «Seleccionar todos» marca solo los seguros para partidas públicas: deja fuera los «Solo si eres Host» y los locales, que puedes marcar a mano.\n\n" +
        "2. Si dos mods cambian lo mismo, pulsa «Ver conflictos de mods» y arrastra el que prefieras arriba.\n\n" +
        "3. Pulsa «Crear paquete de mods». Los mods de tu paquete aparecen marcados: si marcas o desmarcas alguno, el botón pasa a «Actualizar paquete», y si lo desmarcas todo, a «Instalar Vanilla». Verás un resumen y nada cambia hasta que aceptes.\n\n" +
        "Los mods de pantallas de carga y del menú pueden instalarse como local, sin paquete.");

    [RelayCommand]
    private void ShowCompat(CompatFilter filter)
    {
        // A stat card shows exactly that part of the library: every category and origin, one compatibility.
        _syncingFilters = true;
        foreach (var (section, keep) in new (IReadOnlyList<FilterOption>, FilterOption)[]
                 {
                     (CategoryFilters, CategoryFilters[0]),
                     (OriginFilters, OriginFilters[0]),
                     (CompatFilters, CompatFilters.First(c => c.Value == filter)),
                 })
        {
            foreach (var o in section)
            {
                o.IsChecked = o == keep;
            }
        }

        _syncingFilters = false;
        FiltersChanged();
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
            // Same plan «Crear e instalar paquete» would make: the ticked mods alone (or, with none, the installed package).
            var plan = await Task.Run(() => engine.PlanVersus(chosen, [], library, _chosenPriority, _chosenRemoved, cleanInstall: chosen.Count > 0));
            ShowConflicts(plan);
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

    /// <summary>Marks the mods of the plan's conflicts in the list («Conflicto» chip and the amber counter).</summary>
    private void ShowConflicts(VersusPlan plan)
    {
        _conflicts = plan.Conflicts.SelectMany(c => c.Mods.Select(m => (m.Id, Others: c.Mods.Where(o => o.Id != m.Id).Select(o => o.DisplayTitle))))
            .GroupBy(x => x.Id)
            .ToDictionary(g => g.Key, g => string.Join(", ", g.SelectMany(x => x.Others).Distinct()));
        Rebuild();
    }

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
        foreach (var i in selectable.Where(i => target || !i.InPackage))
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
