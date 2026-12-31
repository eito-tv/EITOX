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
using ModLoader.Services.Mods;
using ModLoader.Services.Sounds;
using ModLoader.Vpk;

namespace ModLoader.App.ViewModels;

public sealed record TagChip(string Text, Tone Tone, string Reason);

public sealed partial class ModItemViewModel(ModRecord mod, LibraryStore store, Action? favoriteChanged = null, Action<ModItemViewModel>? selectionChanged = null) : ObservableObject
{
    public ModRecord Mod { get; } = mod;
    public string Title => EitoxAddons.IsCompanion(Mod.FileName) ? Lang.Show(Mod.DisplayTitle) : Mod.DisplayTitle;
    public string? KnownAuthor => string.IsNullOrWhiteSpace(Mod.Info?.Author) ? null : Mod.Info!.Author!.Trim();
    public string Author => KnownAuthor is { } a ? Lang.F($"por {a}") : Lang.T("Sin autor");
    public ModGroup Group => ModPresentation.Group(store.CategoryOf(Mod), Mod.Info?.Content ?? AddonContent.None);
    public string CategoryName => ModPresentation.GroupLabel(Group);

    /// <summary>Its drawing and its colour.</summary>
    public ModGroupLook Look => ModGroupLook.Of(Group);
    public bool IsLocal => Mod.Source == ModSource.Local;
    public string SourceLabel => IsLocal ? Lang.T("De tu PC") : "Workshop";
    public string Subtitle => KnownAuthor is { } a ? $"{CategoryName} · {a}" : CategoryName;
    public string Location => Mod.FullPath;

    public string InstallState => Mod.Mounted ? Lang.T("Puesto") : Mod.EnabledInAddonList == true ? Lang.T("Puesto suelto") : Lang.T("Sin usar");

    /// <summary>Green in the package, blue loading on its own; «sin usar» is the normal state, so it stays quiet (grey).</summary>
    public Tone InstallTone => Mod.Mounted ? Tone.Good : Mod.EnabledInAddonList == true ? Tone.Info : Tone.Muted;
    public string InstallStateText => ModPresentation.InstallState(Mod)
        + (!Mod.Mounted && Mod.EnabledInAddonList == true && CanSelect ? Lang.T(" Si lo pones en el paquete, ya no irá suelto.") : string.Empty);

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
    [NotifyPropertyChangedFor(nameof(Status), nameof(StatusLabel), nameof(StatusShort), nameof(StatusTone), nameof(Headline), nameof(Advice), nameof(CheckTip), nameof(Explanation), nameof(Points), nameof(Problems), nameof(Recommendation), nameof(Tags), nameof(NeedsAttention))]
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

    /// <summary>The one thing to know before using it; null when there is nothing to say.</summary>
    public string? Advice => InPackage ? null
        : ConflictsWith is { } other && CanSelect ? Lang.F($"Cambia lo mismo que «{other}». Al ponerlo eliges cuál se ve.")
        : LockReason ?? (Status == CompatStatus.Compatible ? null : Problems.Count > 0 ? Problems[0].Text : Recommendation);

    /// <summary>What can be done with it from its card.</summary>
    public bool CanPut => CanSelect && !InPackage;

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
                    VersusTag.Map => new TagChip(Lang.T("Mapa"), Tone.Info, Lang.Show(f.Reason)),
                    VersusTag.VScript => new TagChip(Lang.T("Usa scripts"), Tone.Info, Lang.Show(f.Reason)),
                    VersusTag.Silence => new TagChip(Lang.T("Silencia sonidos"), Tone.Info, Lang.Show(f.Reason)),
                    VersusTag.Gameplay => new TagChip(Lang.T("Solo si eres Host"), Tone.Warn,
                        Lang.F($"{Lang.Show(f.Reason)} Solo cuenta en las partidas que creas tú. «Marcar todos» no lo marca: hazlo tú si vas a ser el host.")),
                    _ => null,
                };
                if (chip is not null && chips.All(c => c.Text != chip.Text))
                {
                    chips.Add(chip);
                }
            }

            if (ConflictsWith is not null)
            {
                chips.Add(new(Lang.T("Choca con otro"), Tone.Warn, Lang.F($"Cambia lo mismo que: {ConflictsWith}. Solo se verá uno.")));
            }

            if (CanInstallLocally)
            {
                chips.Add(new(Lang.T("Puede ir suelto"), Tone.Info, Lang.F($"Solo cambia {LocalResourcesText.ToLowerInvariant()}: funciona sin paquete.")));
            }

            if (DuplicateNote is not null)
            {
                chips.Add(new(Lang.T("Repetido"), Tone.Info, DuplicateNote));
            }

            return chips;
        }
    }

    public string Size => FormatSize(Mod.SizeBytes);
    public bool InPackage => Mod.Mounted;
    public string? Preview => ModPhoto.Of(Mod);

    public void RefreshPhoto() => OnPropertyChanged(nameof(Preview));

    public string Description => Mod.Workshop?.Description ?? (EitoxAddons.IsCompanion(Mod.FileName) ? Lang.Show(Mod.Info?.Description) : Mod.Info?.Description) ?? Lang.T("Sin descripción.");
    public bool IsValid => Mod.IsValid;
    public string Errors => string.Join(Environment.NewLine, Mod.Errors.Select(Lang.Show));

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
    private string _filesSummary = Lang.T("Leyendo archivos…");

    [ObservableProperty]
    private string _fileList = string.Empty;

    /// <summary>"Los brazos de los personajes", "las texturas de las armas"… as a checklist (from the file paths).</summary>
    [ObservableProperty]
    private IReadOnlyList<string> _changeAreas = [];

    /// <summary>The same with drawings: «Armas», «Sonidos»…</summary>
    [ObservableProperty]
    private IReadOnlyList<ModGroupLook> _changes = [];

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
            var paths = await Task.Run(() => WeaponLight.WithoutHelpers(VpkArchive.Open(Mod.FullPath).Entries.Select(e => e.Path).Order(StringComparer.Ordinal)));
            var areas = ModPresentation.DescribeFiles(paths);
            ChangeAreas = [.. areas.Take(6).Select(a => char.ToUpperInvariant(a[0]) + a[1..])];
            var groups = ModPresentation.GroupsOf(paths);
            Changes = [.. (groups.Count > 0 ? groups : [Group]).Take(6).Select(ModGroupLook.Of)];
            FileCount = paths.Count.ToString(CultureInfo.CurrentCulture);
            if (areas.Count > 0)
            {
                WhatItChanges = Lang.F($"Este mod modifica {ModPresentation.JoinEs([.. areas.Take(4)])}{(areas.Count > 4 ? Lang.T(" y más") : string.Empty)}.");
            }

            var folders = paths.GroupBy(p => p.Contains('/', StringComparison.Ordinal) ? p[..p.IndexOf('/', StringComparison.Ordinal)] : Lang.T("(raíz)"))
                .OrderByDescending(g => g.Count())
                .Select(g => $"{g.Key} {g.Count()}");
            FilesSummary = $"{LibraryViewModel.Count(paths.Count, Lang.T("archivo"), Lang.T("archivos"))}: {string.Join(" · ", folders)}";
            FileList = string.Join(Environment.NewLine, paths.Take(200)) + (paths.Count > 200 ? Lang.F($"{Environment.NewLine}… y {paths.Count - 200} más") : string.Empty);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException or InvalidDataException)
        {
            FilesSummary = Lang.T("No se pudo leer este mod.");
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
public sealed class CategoryFilter(ModGroup? group, string? label = null) : FilterOption(label ?? ModPresentation.GroupLabel(group!.Value), group is null)
{
    public ModGroup? Group { get; } = group;

    /// <summary>Its drawing; null for «Todos».</summary>
    public ModGroupLook? Look { get; } = group is { } g ? ModGroupLook.Of(g) : null;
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
    private readonly Func<Task> _findGame;

    public LibraryViewModel(AppState state, Func<Task> findGame)
        : base(state)
    {
        _findGame = findGame;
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
            else if (e.PropertyName == nameof(AppState.HideFlashlights))
            {
                foreach (var item in _itemCache.Values.Where(i => ModPhoto.IsFlashlight(i.Mod)))
                {
                    item.RefreshPhoto();
                }
            }
            else if (e.PropertyName == nameof(AppState.IsCompact))
            {
                // A narrow window folds the filters on its own; widening it opens them again.
                FiltersCollapsed = State.IsCompact;
            }
            else if (e.PropertyName == nameof(AppState.Reading))
            {
                OnPropertyChanged(nameof(IsFirstReading));
                OnPropertyChanged(nameof(IsStart));
            }
            else if (e.PropertyName == nameof(AppState.WaitingMods))
            {
                OnPropertyChanged(nameof(WaitingText));
            }
        };
        CategoryFilters =
        [
            new(null, Lang.T("Todos los mods")),
            new(ModGroup.Weapons),
            new(ModGroup.Characters),
            new(ModGroup.Infected),
            new(ModGroup.Textures),
            new(ModGroup.Models),
            new(ModGroup.Sounds),
            new(ModGroup.Interface),
            new(ModGroup.Effects),
            new(ModGroup.Maps),
            new(ModGroup.Scripts),
            new(ModGroup.Other),
        ];
        CompatFilters =
        [
            new(CompatFilter.All, Lang.T("Todos"), null),
            new(CompatFilter.Compatible, Lang.T("Sirven en Versus"), Tone.Good),
            new(CompatFilter.CampaignOnly, Lang.T("Solo campaña"), Tone.Campaign),
            new(CompatFilter.Warnings, Lang.T("Con avisos"), Tone.Warn),
            new(CompatFilter.Packaged, Lang.T("Puestos"), Tone.Info),
            new(CompatFilter.Incompatible, Lang.T("No sirven en Versus"), Tone.Bad),
            new(CompatFilter.Unknown, Lang.T("Sin revisar"), Tone.Info),
            new(CompatFilter.Conflicts, Lang.T("Chocan con otro"), Tone.Warn),
            new(CompatFilter.LocalCapable, Lang.T("Pueden ir sueltos"), Tone.Info),
        ];
        OriginFilters = [new(null, Lang.T("Todos"), ""), new(ModSource.Workshop, "Workshop", ""), new(ModSource.Local, Lang.T("De tu PC"), "")];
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

    public override string Title => Lang.T("Mis mods");
    public override string Sprite => "menu/mods";
    public override string Glyph => "";
    public override SectionLook Look => SectionLooks.Mods;

    public ObservableCollection<ModItemViewModel> Items { get; } = [];

    /// <summary>There is nothing to show yet because the mods are being read.</summary>
    public bool IsFirstReading => Items.Count == 0 && State.Reading is not null;

    /// <summary>No mods at all: the page only says how to get the first ones.</summary>
    public bool IsStart => TotalCount == 0 && State.GameFound && State.Reading is null;

    /// <summary>There are mods, but the search or the filters hide them all.</summary>
    public bool IsNoMatch => TotalCount > 0 && Items.Count == 0;

    public string WaitingText => State.WaitingMods switch
    {
        0 => string.Empty,
        1 => Lang.T("1 mod de Steam está por llegar. Abre el juego y espera un momento en su menú: ahí se descarga."),
        var n => Lang.F($"{n} mods de Steam están por llegar. Abre el juego y espera un momento en su menú: ahí se descargan."),
    };

    public IReadOnlyList<CategoryFilter> CategoryFilters { get; }
    public IReadOnlyList<CompatFilterOption> CompatFilters { get; }
    public IReadOnlyList<OriginFilter> OriginFilters { get; }

    /// <summary>"Todos", "Armas, Personajes" or "3 seleccionadas": shown on each closed section of the side panel.</summary>
    public string CategorySummary => SummaryOf(CategoryFilters);
    public string CompatSummary => SummaryOf(CompatFilters);
    public string OriginSummary => SummaryOf(OriginFilters);

    /// <summary>Same order as <see cref="LibrarySort"/>.</summary>
    public IReadOnlyList<string> Sorts { get; } = [Lang.T("Por título"), Lang.T("Por fecha"), Lang.T("Por tamaño"), Lang.T("Por categoría")];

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
    [NotifyPropertyChangedFor(nameof(IsStart))]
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
    [NotifyPropertyChangedFor(nameof(ShowsWeight), nameof(CapacityPercent), nameof(CapacityPercentText), nameof(Capacity), nameof(CapacityWarning))]
    private long _selectedBytes;

    /// <summary>Most players never get near the limit: the bar comes out past 1 GB, a quarter of it.</summary>
    public bool ShowsWeight => SelectedBytes >= VersusPlan.MaxPackageBytes / 4;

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
        PackageAction.Create => Lang.T("Poner en el juego"),
        PackageAction.Update => Lang.T("Guardar cambios"),
        _ => Lang.T("Quitar todos"),
    };

    public string ActionTip => Action switch
    {
        PackageAction.Create => Lang.T("Pone en el juego los mods marcados. Antes verás un resumen."),
        PackageAction.Update => Lang.T("Deja en el juego justo los mods marcados. Antes verás un resumen."),
        _ => Lang.T("Quita tus mods del juego y lo deja como vino. Tus mods no se borran."),
    };

    /// <summary>Protected mode (game closed) and something to do; the weight never disables it (over 4 GB the summary blocks).</summary>
    public bool CanApply => !State.GameRunning && Action switch
    {
        PackageAction.Create => _checked.Count > 0,
        PackageAction.Update => PackageChanged,
        _ => true,
    };

    /// <summary>Why nothing can be installed right now (empty when it can), shown above the action buttons.</summary>
    public string BlockedText => State.GameRunning ? Lang.T("Cierra el juego para poder cambiar mods")
        : HasPackage && _checked.Count > 0 && !PackageChanged ? Lang.T("Ya están todos en el juego")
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
    private void ShowLimitInfo() => Dialogs.Info(Lang.T("¿Cuánto cabe?"), PackageGuide.LimitInfo);

    [ObservableProperty]
    private string _selectionText = Lang.T("ninguno");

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

    /// <summary>What was in the game the last time the mods were read.</summary>
    private HashSet<string> _inGame = [];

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
        return on.Count == 0 ? section[0].Label : on.Count <= 2 ? string.Join(", ", on) : Lang.F($"{on.Count} seleccionadas");
    }

    /// <summary>Item view models by mod id, reused between rebuilds while the record is the same (keeps the loaded file list).</summary>
    private readonly Dictionary<string, ModItemViewModel> _itemCache = new(StringComparer.Ordinal);

    private void Rebuild()
    {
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
            : !State.GameFound ? Lang.T("No encontramos Left 4 Dead 2 en esta PC.")
            : mods.Count == 0 ? string.Empty // the first steps are there instead (IsStart)
            : Lang.T("Ningún mod coincide con lo que buscas.");
        OnPropertyChanged(nameof(IsStart));
        OnPropertyChanged(nameof(IsNoMatch));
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
            ? Lang.T("Ningún mod marcado")
            : $"{Count(chosen.Count, Lang.T("marcado"), Lang.T("marcados"))} ({SelectedSizeText})" + (warn > 0 ? Lang.F($" · {warn} con avisos") : string.Empty);
        RefreshActions();
    }

    private void UpdatePackage()
    {
        var gs = Context.GameServices;
        PackagePath = gs is null ? string.Empty : Path.Combine(gs.Engine.MountDir, InstallEngine.PakName);
        var packaged = State.Mods.Where(m => m.Mounted).ToList();
        _packageOutdated = File.Exists(PackagePath) && packaged.Any(m => m.ModifiedUtc > File.GetLastWriteTimeUtc(PackagePath));
        PackageText = gs is null ? Lang.T("Juego no encontrado")
            : packaged.Count == 0 ? Lang.T("Marca los que quieras y ponlos en el juego.")
            : Lang.F($"{Count(packaged.Count, Lang.T("mod puesto"), Lang.T("mods puestos"))} en tu juego.");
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
            Status = Lang.Show(ex.Message);
            Context.Log.Error("library", "No se pudo preparar la lista de mods", ex);
        }
    }

    private async Task OnLibraryReloadedAsync()
    {
        var before = _checked.ToHashSet(StringComparer.Ordinal);
        var ticks = PackageGuide.Ticks(before, _inGame, State.Mods);
        _checked.Clear();
        _checked.UnionWith(ticks);
        _inGame = State.Mods.Where(m => m.Mounted).Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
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
                : (odd.Count == 1 ? Lang.T("Hay 1 archivo en tu carpeta de mods que el juego no usa: ") : Lang.F($"Hay {odd.Count} archivos en tu carpeta de mods que el juego no usa: ")) +
                  string.Join("; ", odd.Take(4).Select(o => $"{Path.GetFileName(o.Path)} ({Lang.Show(o.Reason)})")) + (odd.Count > 4 ? "…" : string.Empty);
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
    private Task Refresh() => RunAsync("Revisando tus mods", State.ReloadLibraryAsync);

    /// <summary>
    /// The main button. The package is always rebuilt from scratch with exactly the ticked mods (clean install); with nothing
    /// ticked that leaves the game vanilla: the engine removes pak01_dir.vpk and its gameinfo.txt line, the mods folder stays.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanApply))]
    private Task Apply() => RunAsync("Preparando tus mods", () =>
    {
        // Mods already packaged keep the load order they had (and the conflicts it settled); new ones go after them.
        List<string> order = [.. Context.RequireGame().Engine.GetMountState().ModIds];
        var enable = Chosen().Where(ModPresentation.CanPackage).OrderBy(m => order.IndexOf(m.Id) is var i and >= 0 ? i : order.Count).ToList();
        var working = Action switch
        {
            PackageAction.Create => Lang.T("Poniendo tus mods en el juego"),
            PackageAction.Update => Lang.T("Guardando los cambios"),
            _ => Lang.T("Quitando tus mods del juego"),
        };
        return BuildPackageAsync(enable, [], [], working, cleanInstall: true, vanilla: Action == PackageAction.Vanilla);
    });

    /// <summary>Old «Desactivar»: takes the ticked (or highlighted) mods out of the package and keeps them switched off.</summary>
    [RelayCommand]
    private Task Disable() => RunAsync("Quitando mods", async () =>
    {
        var mods = Chosen();
        if (mods.Count == 0 || !Dialogs.Confirm(Lang.T("Quitar del juego"),
                Lang.F($"Vas a quitar {Count(mods.Count, Lang.T("mod"), Lang.T("mods"))} del juego:{Environment.NewLine}{string.Join(Environment.NewLine, mods.Take(8).Select(m => "• " + m.DisplayTitle))}{Environment.NewLine}{Environment.NewLine}Los archivos no se borran.")))
        {
            return;
        }

        await BuildPackageAsync([], mods, [], Lang.T("Quitando mods"));
    });

    /// <summary>From its card: it is ticked and goes into the game with the ones already ticked.</summary>
    [RelayCommand]
    private async Task Put()
    {
        if (Selected is { CanPut: true } mod)
        {
            mod.IsSelected = true;
            if (ApplyCommand.CanExecute(null))
            {
                await ApplyCommand.ExecuteAsync(null);
            }
        }
    }

    /// <summary>Takes the highlighted mod out of the package and gives it back the loading it had before (separately, or off).</summary>
    [RelayCommand]
    private Task Release() => RunAsync("Quitándolo del juego", async () =>
    {
        if (Selected?.Mod is not { Mounted: true } mod)
        {
            return;
        }

        await BuildPackageAsync([], [], [mod], Lang.T("Quitándolo del juego"));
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
                Status = Lang.T("Cancelado: no se ha cambiado nada.");
                return;
            }

            plan = await Task.Run(() => engine.PlanVersus(enable, disable, library, resolution.Priority, resolution.Removed, release, cleanInstall));
        }

        var summary = PackageGuide.Summarize(plan, mountedIds);
        if (!Dialogs.ConfirmPackage(summary, vanilla))
        {
            Status = Lang.T("Cancelado: no se ha cambiado nada.");
            return;
        }

        Status = $"{working}: {Count(plan.Included.Count, Lang.T("mod"), Lang.T("mods"))}…";
        var progress = MountProgressTo(working);
        var result = await Task.Run(() => engine.ApplyVersusPlan(plan, progress));
        _checked.Clear();
        _chosenPriority = null;
        _chosenRemoved = null;

        // The library never saves packages in «Paquetes de mods»; the one it installs is not any saved package.
        Context.RequireGame().Packages.ClearActive();
        await State.ReloadLibraryAsync();
        ResultSound = result.Mounted.Count == 0 ? UiSound.Unload : UiSound.PackageReady;
        Status = result.Mounted.Count == 0
            ? Lang.T("✓ Listo: el juego quedó como vino, sin mods.")
            : Lang.F($"✓ Listo: {Count(result.Mounted.Count, Lang.T("mod puesto"), Lang.T("mods puestos"))} en el juego") +
              (result.Excluded.Count > 0 ? Lang.F($" ({result.Excluded.Count} se quedaron fuera)") : string.Empty) +
              Lang.T(". Se ven al abrir el juego.");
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
        Status = targets.Count == 0 ? Lang.T("Ya está todo marcado.") : $"✓ {Count(targets.Count, Lang.T("mod marcado"), Lang.T("mods marcados"))}.";
    }

    /// <summary>Title and text of the offer «Desmarcar todos» makes when only the package is left ticked (also used by --screenshots).</summary>
    public static string VanillaOfferTitle => Lang.T("¿Quitar todos tus mods del juego?");

    public static string VanillaOfferText(int packaged) =>
        Lang.F($"Solo quedan marcados los que ya tienes puestos ({packaged}).\n\n") +
        Lang.T("Si los quitas, el juego queda como vino. Tus mods no se borran y puedes volver a ponerlos.");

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
            Status = Lang.T("Quedan marcados los que ya tienes puestos. Pulsa otra vez «Desmarcar todos» para quitarlos también.");
            return;
        }

        if (State.GameRunning)
        {
            Status = Lang.T("Cierra el juego para poder quitar tus mods.");
            return;
        }

        if (Dialogs.Confirm(VanillaOfferTitle, VanillaOfferText(packaged.Count), confirmText: Lang.T("Quitar todos")))
        {
            // Same as the main button with nothing ticked; the ticks only change if the user accepts the summary.
            await RunAsync("Preparando tus mods", () => BuildPackageAsync([], [], [], Lang.T("Quitando tus mods del juego"), cleanInstall: true, vanilla: true));
        }
    }

    /// <summary>«Guía»: the three steps of the page in plain words.</summary>
    [RelayCommand]
    private void ShowGuide() => Dialogs.Info(Lang.T("Cómo poner mods"),
        Lang.T("¿Aún no tienes? Pulsa «Añadir mods».\n\n" +
        "1. Marca los mods que quieras. «Marcar todos» elige solo los que sirven en cualquier partida.\n\n" +
        "2. Si dos cambian lo mismo, en «Ver choques» eliges cuál se ve.\n\n" +
        "3. Pulsa «Poner en el juego», mira el resumen y acepta. ¡A jugar!\n\n" +
        "Para quitar uno, desmárcalo y guarda los cambios. Nunca se borra nada."));

    /// <summary>Everything that hides mods goes away at once.</summary>
    [RelayCommand]
    private void ClearFilters()
    {
        Query = string.Empty;
        FavoritesOnly = EnabledOnly = SelectedOnly = false;
        ShowCompat(CompatFilter.All);
    }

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
    private void BrowseWorkshop() => Guard(ExternalApps.OpenWorkshop);

    [RelayCommand]
    private Task FindGame() => _findGame();

    [RelayCommand]
    private Task Install() =>
        Dialogs.OpenFiles(Lang.T("Mods de Left 4 Dead 2 (*.vpk, *.zip)|*.vpk;*.zip")) is { Count: > 0 } files ? AddFiles(files) : Task.CompletedTask;

    /// <summary>Files, ZIPs or folders, chosen or dropped on the page. What cannot go in is told at the end, all together.</summary>
    [RelayCommand]
    private Task AddFiles(IReadOnlyList<string> paths) => RunAsync("Añadiendo tus mods", async () =>
    {
        var engine = Context.RequireGame().Engine;
        if (State.GameRunning)
        {
            Status = Lang.T("Cierra el juego para poder añadir mods.");
            return;
        }

        using var files = await Task.Run(() => ModFiles.Open(paths, Path.Combine(Context.Paths.Cache, $"entrada-{Guid.NewGuid():N}")));
        var problems = files.Problems.Select(p => Lang.Show(p)).ToList();
        var loose = State.Mods.Where(m => m.EnabledInAddonList == true).ToList();
        var added = 0;
        foreach (var file in files.Vpks)
        {
            try
            {
                var plan = await Task.Run(() => engine.PlanInstall(file, null, loose));
                if (ModPresentation.WhyNot(plan) is { } why)
                {
                    problems.Add(why);
                }
                else if (plan.Conflicts.Count == 0 || ConfirmClash(plan, loose))
                {
                    await Task.Run(() => engine.Install(plan));
                    added++;
                }
            }
            catch (ModLoaderException ex)
            {
                Context.Log.Error("library", $"No se pudo añadir {Path.GetFileName(file)}", ex);
                problems.Add($"«{Path.GetFileName(file)}»: {Lang.Show(ex.Message)}");
            }
        }

        if (added > 0)
        {
            await State.ReloadLibraryAsync();
            Status = added == 1 ? Lang.T("✓ Mod añadido y puesto. Se ve al abrir el juego.") : Lang.F($"✓ {added} mods añadidos y puestos. Se ven al abrir el juego.");
        }

        if (problems.Count > 0)
        {
            Dialogs.ShowError(added == 0 ? Lang.T("No se pudo añadir") : Lang.T("Algunos no se pudieron añadir"),
                string.Join(Environment.NewLine + Environment.NewLine, problems.Take(6)) + (problems.Count > 6 ? Environment.NewLine + Environment.NewLine + Lang.F($"Y {problems.Count - 6} más.") : string.Empty));
        }
    });

    private bool ConfirmClash(InstallPlan plan, IReadOnlyList<ModRecord> loose)
    {
        var others = loose.Where(m => plan.Conflicts.Any(c => c.ModIds.Contains(m.Id))).Select(m => Lang.F($"«{m.DisplayTitle}»")).Take(3).ToList();
        return Dialogs.Confirm(Lang.T("Choca con otro mod"), Lang.F($"«{Path.GetFileName(plan.SourcePath)}» cambia lo mismo que {ModPresentation.JoinEs(others)}: solo se verá uno.\n\n¿Añadirlo de todos modos?"));
    }

    [RelayCommand]
    private Task DownloadWorkshopPrompt()
    {
        var input = Dialogs.Prompt(Lang.T("Descargar del Workshop"), Lang.T("Pega el enlace del mod en steamcommunity.com o escribe su número."), "https://steamcommunity.com/sharedfiles/filedetails/?id=…");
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
            Dialogs.ShowError("Workshop", Lang.T("Pega el enlace del mod o escribe su número."));
            return;
        }

        var found = await Context.Workshop.GetDetailsAsync([id]);
        var details = found.Count > 0 ? found[0] : null;
        if (details is null)
        {
            Dialogs.ShowError("Workshop", Lang.F($"Steam no encuentra el mod {id}. Puede ser privado, estar borrado o ser de otro juego."));
            return;
        }

        if (details.FileUrl is null)
        {
            Dialogs.Info("Workshop", Lang.F($"«{details.Title}» solo se puede bajar suscribiéndote. Te abrimos su página en Steam."));
            ExternalApps.OpenWorkshopPage(id);
            return;
        }

        var sizeMb = (details.FileSize ?? 0) / 1024d / 1024;
        if (!Dialogs.Confirm(Lang.T("Descargar del Workshop"), Lang.F($"«{details.Title}»\n{sizeMb:0.0} MB desde Steam.\n\nEITOX comprueba que llegue completo antes de añadirlo.")))
        {
            return;
        }

        var progress = new Progress<DownloadProgress>(p =>
            Status = Lang.F($"Descargando… {p.Received / 1024d / 1024:0.0} / {sizeMb:0.0} MB"));
        var file = await Context.Downloader.DownloadAsync(details, progress);
        var engine = Context.RequireGame().Engine;
        var plan = await Task.Run(() => engine.PlanInstall(file, $"{id}.vpk", State.Mods.Where(m => m.EnabledInAddonList == true)));
        if (!plan.CanApply)
        {
            Dialogs.ShowError(Lang.T("No se puede añadir"), string.Join(Environment.NewLine, plan.BlockingReasons()));
            return;
        }

        if (plan.Conflicts.Count > 0 && !Dialogs.Confirm(Lang.T("Choca con otro mod"), Lang.F($"Cambia {Count(plan.Conflicts.Count, Lang.T("cosa"), Lang.T("cosas"))} que ya cambian otros mods puestos. ¿Añadirlo de todos modos?")))
        {
            return;
        }

        await Task.Run(() => engine.Install(plan));
        WorkshopInput = string.Empty;
        await State.ReloadLibraryAsync();
    });

    [RelayCommand]
    private Task Uninstall() => RunAsync("Borrando el mod", async () =>
    {
        var mod = Selected?.Mod;
        if (mod is null)
        {
            return;
        }

        if (mod.Source == ModSource.Workshop)
        {
            Dialogs.Info(Lang.T("Mod del Workshop"), Lang.T("Este mod es de Steam. Para borrarlo, cancela la suscripción en su página."));
            OpenInSteam();
            return;
        }

        if (!Dialogs.Confirm(Lang.T("Borrar mod"), Lang.F($"«{mod.DisplayTitle}» se va a la papelera de EITOX. Puedes recuperarlo en «Reparar»."), danger: true))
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
    private Task FindConflicts() => RunAsync("Buscando choques", async () =>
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
                    ? Lang.T("Todo bien: ningún mod choca con otro.")
                    : Lang.T("Todo bien: ningún mod choca con otro.");
                Status = ConflictText;
                return;
            }

            var resolution = new ConflictResolutionViewModel(plan);
            if (!Dialogs.ResolveConflicts(resolution))
            {
                Status = Lang.T("Cancelado: no ha cambiado nada.");
                return;
            }

            if (chosen.Count > 0)
            {
                _chosenPriority = resolution.Priority;
                _chosenRemoved = resolution.Removed;
                Status = Lang.T("✓ Guardado. Se aplica al ponerlos en el juego.");
                return;
            }

            if (!resolution.Changed)
            {
                Status = Lang.T("No ha cambiado nada.");
                return;
            }

            _chosenPriority = resolution.Priority;
            _chosenRemoved = resolution.Removed;
            await BuildPackageAsync([], [], [], Lang.T("Guardando lo que elegiste"));
            return;
        }

        var active = library.Where(m => m.IsActive).ToList();
        var conflicts = await Task.Run(() => ConflictDetector.FindConflicts(active));
        var titles = library.ToDictionary(m => m.Id, m => m.DisplayTitle);
        var lines = conflicts.GroupBy(c => string.Join(" ↔ ", c.ModIds.Select(id => titles.GetValueOrDefault(id, id))))
            .Select(g => $"{g.Key}: {Count(g.Count(), Lang.T("archivo"), Lang.T("archivos"))}")
            .ToList();
        ConflictText = lines.Count == 0 ? Lang.T("Ningún choque. Marca mods para revisarlos.") : string.Join(Environment.NewLine, lines);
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
    private Task InstallLocal() => RunAsync("Poniéndolo suelto", async () =>
    {
        if (Selected?.Mod is not { } mod)
        {
            return;
        }

        var how = mod.Source == ModSource.Workshop
            ? Lang.T("El juego lo usará sin paquete, también en el menú. Tu suscripción de Steam no cambia.")
            : Lang.T("El juego lo usará sin paquete, también en el menú.");
        if (!Dialogs.Confirm(Lang.T("Ponerlo suelto"),
                Lang.F($"«{mod.DisplayTitle}» solo cambia {ModPresentation.LocalResourcesText(mod).ToLowerInvariant()}.{Environment.NewLine}{Environment.NewLine}{how}{Environment.NewLine}{Environment.NewLine}Mientras vaya suelto no se puede poner en un paquete."),
                confirmText: Lang.T("Ponerlo suelto")))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Engine.InstallAsLocal(mod, State.Mods));
        await State.ReloadLibraryAsync();
        Status = Lang.F($"✓ «{mod.DisplayTitle}» ya está puesto, suelto.");
    });

    [RelayCommand]
    private Task RemoveLocal() => RunAsync("Quitándolo", async () =>
    {
        if (Selected?.Mod is not { } mod)
        {
            return;
        }

        var copy = mod.LocalCopyPath is not null || mod.LocalCopyOf is not null;
        if (!Dialogs.Confirm(Lang.T("Dejar de usarlo suelto"), copy
                ? Lang.T("La copia se va a la papelera de EITOX y el mod de Steam vuelve a como estaba.")
                : Lang.T("El archivo no se borra. Después podrás ponerlo en un paquete."), confirmText: Lang.T("Quitar")))
        {
            return;
        }

        await Task.Run(() => Context.RequireGame().Engine.RemoveLocalInstall(mod));
        await State.ReloadLibraryAsync();
        Status = Lang.F($"✓ «{mod.DisplayTitle}» ya no va suelto.");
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
