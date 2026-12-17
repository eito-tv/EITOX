using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Logging;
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

    /// <summary>Green in the package, blue loading on its own; «sin usar» is the normal state, so it stays quiet (grey).</summary>
    public Tone InstallTone => Mod.Mounted ? Tone.Good : Mod.EnabledInAddonList == true ? Tone.Info : Tone.Muted;
    public string InstallStateText => ModPresentation.InstallState(Mod)
        + (!Mod.Mounted && Mod.EnabledInAddonList == true && CanSelect ? " Si lo añades al paquete, dejará de cargarse por separado (el archivo no se mueve)." : string.Empty);

    /// <summary>Can be added to the package (maps and local mods are locked, see <see cref="ModPresentation.CanPackage"/>).</summary>
    public bool CanSelect => ModPresentation.CanPackage(Mod);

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

    /// <summary>
    /// What makes the mod special (a warning, a map, VScript, a conflict, a repeated copy). Plain «compatible» is the normal
    /// case for most of the library, so it gets no chip: the detail panel still says it in full.
    /// </summary>
    public IReadOnlyList<TagChip> Tags
    {
        get
        {
            var chips = new List<TagChip>();
            if (Status != CompatStatus.Compatible)
            {
                chips.Add(new(StatusShort, StatusTone, Headline));
            }

            foreach (var f in Mod.Versus?.Findings ?? [])
            {
                var chip = f.Tag switch
                {
                    VersusTag.Map => new TagChip("Mapa", Tone.Info, f.Reason),
                    VersusTag.VScript => new TagChip("VScript", Tone.Info, f.Reason),
                    VersusTag.Silence => new TagChip("Silencia sonidos", Tone.Info, f.Reason),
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
            FilesSummary = $"{LibraryViewModel.Count(paths.Count, "archivo", "archivos")}: {string.Join(" · ", folders)}";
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
public sealed class OriginFilter(ModSource? source, string label, string glyph) : FilterOption(label, source is null)
{
    public ModSource? Source { get; } = source;
    public string Glyph { get; } = glyph;
}

/// <summary>What the main package button does with the current ticks.</summary>
public enum PackageAction
{
    Create,
    Update,
    Vanilla,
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
        // The view and the order from last time (a hand-edited value out of range keeps the default).
        var saved = state.Context.Settings;
        _isGridView = saved.LibraryGrid;
        _sortIndex = saved.LibrarySort >= 0 && saved.LibrarySort < Sorts.Count ? saved.LibrarySort : 0;
        State.LibraryReloaded += OnLibraryReloaded;
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.GameRunning))
            {
                RefreshActions();
            }
            else if (e.PropertyName == nameof(AppState.IsCompact))
            {
                // A narrow window folds the filters on its own; widening it opens them again.
                FiltersCollapsed = State.IsCompact;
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
        OriginFilters = [new(null, "Todos", ""), new(ModSource.Workshop, "Workshop", ""), new(ModSource.Local, "Locales", "")];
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

    /// <summary>Cards with large previews (default) or rows; remembered for next time, like the order.</summary>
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
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    private ModItemViewModel? _selected;

    /// <summary>The detail drawer is open: it only takes room while a mod is highlighted.</summary>
    public bool HasSelection => Selected is not null;

    [RelayCommand]
    private void CloseDetail() => Selected = null;

    /// <summary>The filter panel folded to a rail of icons (by the user, or automatically on a narrow window).</summary>
    [ObservableProperty]
    private bool _filtersCollapsed;

    [RelayCommand]
    private void ToggleFilters() => FiltersCollapsed = !FiltersCollapsed;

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

    /// <summary>Size of the ticked mods for the weight bar, out of the 4 GB maximum: orange past 2 GB (a warning), red past 4 GB.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CapacityPercent), nameof(CapacityPercentText), nameof(Capacity), nameof(CapacityWarning))]
    private long _selectedBytes;

    public double CapacityPercent => Math.Min(100, SelectedBytes * 100d / VersusPlan.MaxPackageBytes);
    public string CapacityPercentText => $"{SelectedBytes * 100d / VersusPlan.MaxPackageBytes:0}%";
    public CapacityLevel Capacity => PackageGuide.Capacity(SelectedBytes);
    public string? CapacityWarning => PackageGuide.CapacityWarning(SelectedBytes);

    private bool HasPackage => State.Mods.Any(m => m.Mounted);

    /// <summary>The ticks differ from the installed package (or its order or a mod's files changed): «Actualizar» has work to do.</summary>
    private bool PackageChanged =>
        !_checked.SetEquals(State.Mods.Where(m => m.Mounted).Select(m => m.Id)) || _chosenPriority is not null || _packageOutdated;

    /// <summary>What the main button does with the ticks: create the first package, update it, or leave the game vanilla.</summary>
    public PackageAction Action => !HasPackage ? PackageAction.Create : _checked.Count == 0 ? PackageAction.Vanilla : PackageAction.Update;

    public string ActionLabel => Action switch
    {
        PackageAction.Create => "Crear paquete",
        PackageAction.Update => "Actualizar paquete",
        _ => "Dejar Vanilla",
    };

    public string ActionTip => Action switch
    {
        PackageAction.Create => "Crea tu paquete Versus con los mods marcados. Antes verás un resumen y nada cambia hasta que aceptes.",
        PackageAction.Update => "Rehace tu paquete desde cero con exactamente los mods marcados. Antes verás un resumen.",
        _ => "Has desmarcado todo: se quita el paquete y el juego vuelve a como estaba. La carpeta mods se queda.",
    };

    /// <summary>Protected mode (game closed) and something to do; the weight never disables it (over 4 GB the summary blocks).</summary>
    public bool CanApply => !State.GameRunning && Action switch
    {
        PackageAction.Create => _checked.Count > 0,
        PackageAction.Update => PackageChanged,
        _ => true,
    };

    /// <summary>Why nothing can be installed right now (empty when it can), shown above the action buttons.</summary>
    public string BlockedText => State.GameRunning ? "Cierra L4D2 para instalar"
        : HasPackage && _checked.Count > 0 && !PackageChanged ? "Tu paquete ya tiene exactamente los mods marcados"
        : string.Empty;

    /// <summary>A packaged mod was updated (Workshop) after the package was built: rebuilding picks the new files up.</summary>
    private bool _packageOutdated;

    /// <summary>Re-evaluates the action buttons after the ticks, the package or the game state change.</summary>
    private void RefreshActions()
    {
        OnPropertyChanged(nameof(Action));
        OnPropertyChanged(nameof(ActionLabel));
        OnPropertyChanged(nameof(ActionTip));
        OnPropertyChanged(nameof(BlockedText));
        ApplyCommand.NotifyCanExecuteChanged();
    }

    /// <summary>The (i) next to the weight: what 2 GB and 4 GB mean.</summary>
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
    partial void OnSortIndexChanged(int value)
    {
        Context.Settings.LibrarySort = value;
        Rebuild();
    }

    partial void OnIsGridViewChanged(bool value) => Context.Settings.LibraryGrid = value;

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

    /// <summary>While the list is being rebuilt the ticks come from <see cref="_checked"/>, not from the user: no per-item work.</summary>
    private bool _rebuilding;

    private void OnItemSelectionChanged(ModItemViewModel item)
    {
        if (_rebuilding)
        {
            return;
        }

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
        CompatFilter.Compatible => ModPresentation.WorksInVersus(StatusOf(m)),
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

    /// <summary>Item view models by mod id, reused between rebuilds while the record is the same (keeps the loaded file list).</summary>
    private readonly Dictionary<string, ModItemViewModel> _itemCache = new(StringComparer.Ordinal);

    private static readonly bool PerfLog = Environment.GetEnvironmentVariable("EITOX_PERF") == "1";

    private void Rebuild()
    {
        var watch = PerfLog ? System.Diagnostics.Stopwatch.StartNew() : null;
        var store = Context.LibraryStore;
        var mods = State.Mods;
        var query = new LibraryQuery(Query, null, FavoritesOnly, EnabledOnly ? true : null, (LibrarySort)SortIndex);
        var selectedId = Selected?.Mod.Id;
        _rebuilding = true;
        try
        {
            Items.Clear();
            foreach (var m in store.Query(mods, query))
            {
                if (!MatchesFilters(m) || (SelectedOnly && !_checked.Contains(m.Id)))
                {
                    continue;
                }

                if (!_itemCache.TryGetValue(m.Id, out var item) || !ReferenceEquals(item.Mod, m))
                {
                    item = new ModItemViewModel(m, store, OnFavoriteToggled, OnItemSelectionChanged);
                    _itemCache[m.Id] = item;
                }

                item.ConflictsWith = _conflicts.GetValueOrDefault(m.Id);
                item.DuplicateNote = _duplicates.GetValueOrDefault(m.Id);
                item.IsSelected = _checked.Contains(m.Id) && ModPresentation.CanPackage(m);
                Items.Add(item);
            }
        }
        finally
        {
            _rebuilding = false;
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
        // Same count as Inicio (ModPresentation.WorksInVersus); the mods with warnings are a subset of it.
        CompatibleCount = mods.Count(m => ModPresentation.WorksInVersus(StatusOf(m)));
        WarningCount = mods.Count(m => MatchesCompat(m, CompatFilter.Warnings));
        IncompatibleCount = mods.Count(m => MatchesCompat(m, CompatFilter.Incompatible));
        PackagedCount = mods.Count(m => m.Mounted);
        ConflictCount = _conflicts.Count;
        EmptyText = Items.Count > 0 ? string.Empty
            : !State.GameFound ? "No se ha encontrado Left 4 Dead 2. Indica su carpeta en la sección Juego."
            : mods.Count == 0 ? "Todavía no tienes mods. Suscríbete a alguno en el Workshop o usa «Más acciones › Instalar VPK»."
            : "Ningún mod coincide con la búsqueda o los filtros.";
        UpdatePackage();
        UpdateSelection();
        if (watch is not null)
        {
            Context.Log.Write(new Logging.OperationLogEntry(DateTimeOffset.Now, Logging.LogLevel.Debug, "perf", $"Rebuild de la biblioteca: {Items.Count} elementos en {watch.ElapsedMilliseconds} ms"));
        }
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
            : $"{Count(chosen.Count, "marcado", "marcados")} ({SelectedSizeText})" + (warn > 0 ? $" · {warn} con advertencias" : string.Empty);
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
            : $"{Count(packaged.Count, "mod instalado", "mods instalados")} en tu juego";
    }

    /// <summary>
    /// The mods of the installed package come back ticked, so the ticks are the package and adding or removing one is a single
    /// click. Conflicts are only computed on demand («Conflictos»); a rescan forgets the previous result.
    /// </summary>
    private async void OnLibraryReloaded()
    {
        try
        {
            await OnLibraryReloadedAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            // An event handler cannot be awaited: a failure here is reported instead of reaching the global handler (A9).
            Status = ex.Message;
            Context.Log.Error("library", "No se pudo preparar la lista de mods", ex);
        }
    }

    private async Task OnLibraryReloadedAsync()
    {
        var before = _checked.ToHashSet(StringComparer.Ordinal);
        _checked.IntersectWith(State.Mods.Where(ModPresentation.CanPackage).Select(m => m.Id));
        _checked.UnionWith(State.Mods.Where(m => m.Mounted && ModPresentation.CanPackage(m)).Select(m => m.Id));
        if (!_checked.SetEquals(before))
        {
            _chosenPriority = null;
            _chosenRemoved = null;
        }

        _conflicts = [];
        _itemCache.Clear();
        var mods = State.Mods;
        var game = Context.GameServices?.Game;
        try
        {
            // Duplicates (hashes) and the odd files of addons/ are read off the UI thread, then the list is built once.
            var (duplicates, odd) = await Task.Run(() => (ConflictDetector.FindDuplicates(mods), game is null ? [] : LibraryScanner.FindUnsupported(game)));
            _duplicates = PackageGuide.DescribeDuplicates(mods, duplicates);
            UnsupportedText = odd.Count == 0 ? string.Empty
                : (odd.Count == 1 ? "1 elemento de tu carpeta addons no es un mod que el juego cargue: " : $"{odd.Count} elementos de tu carpeta addons no son mods que el juego cargue: ") +
                  string.Join("; ", odd.Take(4).Select(o => $"{Path.GetFileName(o.Path)} ({o.Reason})")) + (odd.Count > 4 ? "…" : string.Empty);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _duplicates = new Dictionary<string, string>();
            UnsupportedText = string.Empty;
            Context.Log.Warn("library", $"No se pudieron revisar las copias repetidas: {ex.Message}");
        }

        Rebuild();
    }

    /// <summary>Exactly the ticked mods: the highlighted row never counts as a choice.</summary>
    private List<ModRecord> Chosen() => [.. State.Mods.Where(m => _checked.Contains(m.Id))];

    [RelayCommand]
    private Task Refresh() => RunAsync("Analizando la biblioteca", State.ReloadLibraryAsync);

    /// <summary>
    /// The main button. The package is always rebuilt from scratch with exactly the ticked mods (clean install); with nothing
    /// ticked that leaves the game vanilla: the engine removes pak01_dir.vpk and its gameinfo.txt line, the mods folder stays.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanApply))]
    private Task Apply() => RunAsync("Preparando el paquete Versus", () =>
    {
        // Mods already packaged keep the load order they had (and the conflicts it settled); new ones go after them.
        List<string> order = [.. Context.RequireGame().Engine.GetMountState().ModIds];
        var enable = Chosen().Where(ModPresentation.CanPackage).OrderBy(m => order.IndexOf(m.Id) is var i and >= 0 ? i : order.Count).ToList();
        var working = Action switch
        {
            PackageAction.Create => "Creando el paquete",
            PackageAction.Update => "Actualizando el paquete",
            _ => "Dejando el juego vanilla",
        };
        return BuildPackageAsync(enable, [], [], working, cleanInstall: true, vanilla: Action == PackageAction.Vanilla);
    });

    /// <summary>Old «Desactivar»: takes the ticked (or highlighted) mods out of the package and keeps them switched off.</summary>
    [RelayCommand]
    private Task Disable() => RunAsync("Desactivando", async () =>
    {
        var mods = Chosen();
        if (mods.Count == 0 || !Dialogs.Confirm("Quitar del juego",
                $"Se quitarán del paquete y se desactivarán por completo {Count(mods.Count, "mod", "mods")}:{Environment.NewLine}{string.Join(Environment.NewLine, mods.Take(8).Select(m => "• " + m.DisplayTitle))}{Environment.NewLine}{Environment.NewLine}Los archivos no se borran. ¿Continuar?"))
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
    /// <param name="vanilla">«Dejar Vanilla»: the summary window says the package is removed, not built.</param>
    private async Task BuildPackageAsync(List<ModRecord> enable, List<ModRecord> disable, List<ModRecord> release, string working, bool cleanInstall = false, bool vanilla = false)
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
        if (!Dialogs.ConfirmPackage(summary, vanilla))
        {
            Status = "Cancelado: no se ha cambiado nada.";
            return;
        }

        Status = $"{working}: {Count(plan.Included.Count, "mod", "mods")}…";
        var progress = MountProgressTo(working);
        var result = await Task.Run(() => engine.ApplyVersusPlan(plan, progress));
        _checked.Clear();
        _chosenPriority = null;
        _chosenRemoved = null;

        // The library never saves packages in «Paquetes de mods»; the one it installs is not any saved package.
        Context.RequireGame().Packages.ClearActive();
        await State.ReloadLibraryAsync();
        Status = result.Mounted.Count == 0
            ? "✓ Paquete Versus quitado: el juego vuelve a como estaba."
            : $"✓ Paquete instalado con {Count(result.Mounted.Count, "mod", "mods")}" +
              (result.Excluded.Count > 0 ? $" · {Count(result.Excluded.Count, "no incluido", "no incluidos")}" : string.Empty) +
              ". Reinicia el juego para verlo.";
    }

    /// <summary>
    /// «Seleccionar todos», safe for public matches and silent: ticks only the plainly compatible mods that can be packaged.
    /// Maps and local mods are locked already; host-only, VScript and anything with a warning or an unknown result is left
    /// for the user to tick by hand. Mods already in the package are left as they are.
    /// </summary>
    [RelayCommand]
    private void SelectCompatible()
    {
        var candidates = State.Mods.Where(m => !m.Mounted && !_checked.Contains(m.Id) && ModPresentation.CanPackage(m)
            && !ModItemViewModel.IsHostOnly(m) && !m.UsesVScript);
        var targets = PackageGuide.SelectAllCompatible(candidates, _conflicts.Keys.ToHashSet(StringComparer.Ordinal)).Automatic;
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
        Status = targets.Count == 0 ? "No hay mods nuevos que marcar." : $"✓ {Count(targets.Count, "mod marcado", "mods marcados")}.";
    }

    /// <summary>Title and text of the offer «Desmarcar todos» makes when only the package is left ticked (also used by --screenshots).</summary>
    public const string VanillaOfferTitle = "Dejar Vanilla";

    public static string VanillaOfferText(int packaged) =>
        $"Solo quedan marcados los mods de tu paquete ({packaged}). «Desmarcar todos» no los desmarca, para que no deshagas el paquete sin querer.\n\n" +
        "¿Quieres quitar el paquete y dejar el juego vanilla? Antes verás un resumen y nada cambia hasta que aceptes. Tus mods no se borran.";

    /// <summary>
    /// «Desmarcar todos»: unticks everything except the mods already in the package (one click must not undo the package). When
    /// only those are left ticked, it offers «Dejar Vanilla» instead of making the user untick them one by one.
    /// </summary>
    [RelayCommand]
    private async Task ClearSelection()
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
        if (packaged.Count == 0)
        {
            return;
        }

        if (removed > 0)
        {
            Status = "Los mods de tu paquete siguen marcados. Para quitarlos todos y dejar el juego vanilla, pulsa otra vez «Desmarcar todos»; para quitar uno, desmárcalo en su casilla.";
            return;
        }

        if (State.GameRunning)
        {
            Status = "Cierra L4D2 para dejar el juego vanilla.";
            return;
        }

        if (Dialogs.Confirm(VanillaOfferTitle, VanillaOfferText(packaged.Count), confirmText: "Dejar Vanilla"))
        {
            // Same as the main button with nothing ticked; the ticks only change if the user accepts the summary.
            await RunAsync("Preparando el paquete Versus", () => BuildPackageAsync([], [], [], "Dejando el juego vanilla", cleanInstall: true, vanilla: true));
        }
    }

    /// <summary>«Guía»: the three steps of the page in plain words.</summary>
    [RelayCommand]
    private void ShowGuide() => Dialogs.Info("Cómo crear tu paquete Versus",
        "1. Marca los mods que quieres usar. «Seleccionar todos» marca solo los seguros para partidas públicas: deja fuera los «Solo si eres Host» y los locales, que puedes marcar a mano.\n\n" +
        "2. Si dos mods cambian lo mismo, pulsa «Ver conflictos de mods» y arrastra el que prefieras arriba.\n\n" +
        "3. Pulsa «Crear paquete». Los mods de tu paquete aparecen marcados: si marcas o desmarcas alguno, el botón pasa a «Actualizar paquete», y si lo desmarcas todo, a «Dejar Vanilla». Verás un resumen y nada cambia hasta que aceptes.\n\n" +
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
                $"El addon reemplaza {Count(plan.Conflicts.Count, "archivo", "archivos")} que ya usan otros mods activos, por ejemplo:{Environment.NewLine}" +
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
            ExternalApps.OpenWorkshopPage(id);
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

        if (plan.Conflicts.Count > 0 && !Dialogs.Confirm("Conflictos detectados", $"Reemplaza {Count(plan.Conflicts.Count, "archivo", "archivos")} de mods activos. ¿Instalar de todos modos?"))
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
        var chosen = library.Where(m => _checked.Contains(m.Id) && ModPresentation.CanPackage(m)).ToList();
        if (chosen.Count > 0 || library.Any(m => m.Mounted))
        {
            // Same plan «Crear e instalar paquete» would make: the ticked mods alone (or, with none, the installed package).
            var plan = await Task.Run(() => engine.PlanVersus(chosen, [], library, _chosenPriority, _chosenRemoved, cleanInstall: chosen.Count > 0));
            ShowConflicts(plan);
            if (plan.Conflicts.Count == 0 && plan.ModelMixes.Count == 0)
            {
                ConflictText = plan.IdenticalFiles.Count > 0
                    ? (plan.IdenticalFiles.Count == 1 ? "Sin conflictos. 1 archivo compartido es idéntico: no es un problema." : $"Sin conflictos. {plan.IdenticalFiles.Count} archivos compartidos son idénticos: no son un problema.")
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
            .Select(g => $"{g.Key}: {Count(g.Count(), "archivo", "archivos")}")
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
            Guard(() => ExternalApps.OpenWorkshopPage(id));
        }
    }

    [RelayCommand]
    private void OpenLocation()
    {
        if (Selected?.Mod.FullPath is { } path && File.Exists(path))
        {
            Guard(() => ExternalApps.ShowInExplorer(path));
        }
    }

    /// <summary>«1 archivo», «3 archivos»: no «(s)» on screen (auditoría de interfaz §4.2).</summary>
    internal static string Count(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";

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

}
