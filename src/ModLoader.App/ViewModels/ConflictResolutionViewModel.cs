using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.Install;
using ModLoader.Library;

namespace ModLoader.App.ViewModels;

/// <summary>One mod in the load order. Higher in the list = wins every file it shares with mods below it.</summary>
public sealed partial class PriorityItemViewModel(ModRecord mod, Action changed) : ObservableObject
{
    public ModRecord Mod { get; } = mod;
    public string Title => Mod.DisplayTitle;
    public string? Preview => Mod.PreviewPath;

    /// <summary>What it changes, so the user knows what each place in the order keeps.</summary>
    public string Changes => ModLoader.Services.ModPresentation.WhatItDoes(Mod.Info?.Content ?? ModLoader.Vpk.AddonContent.None);

    /// <summary>First in the list: its files win every shared file («Mayor prioridad»).</summary>
    public bool IsTop => Position == 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTop))]
    private int _position;

    /// <summary>Unticked = left out of the package.</summary>
    [ObservableProperty]
    private bool _included = true;

    partial void OnIncludedChanged(bool value) => changed();
}

public sealed record ConflictModViewModel(ModRecord Mod, bool IsWinner, bool Included)
{
    public string Title => Mod.DisplayTitle;
    public string? Preview => Mod.PreviewPath;
    public string Badge => !Included ? "Fuera del paquete" : IsWinner ? "Se verá este" : "No se verá";
    public string Size => ModItemViewModel.FormatSize(Mod.SizeBytes);

    /// <summary>What this mod changes, so the user knows what each choice keeps.</summary>
    public string Changes => ModLoader.Services.ModPresentation.WhatItDoes(Mod.Info?.Content ?? ModLoader.Vpk.AddonContent.None);
}

/// <summary>A group of mods sharing files, re-evaluated locally whenever the order or the included set changes.</summary>
public sealed class ConflictGroupViewModel(ConflictGroup group)
{
    public ConflictGroup Group { get; } = group;
    public IReadOnlyList<ConflictModViewModel> Mods { get; private set; } = [];
    public string FilesSummary => $"{Group.Files.Count} archivo(s) en común · {string.Join(", ", Group.Kinds.Select(KindLabel))}";
    public string SampleFiles => string.Join(Environment.NewLine, Group.Files.Take(6).Select(f => f.InternalPath)) + (Group.Files.Count > 6 ? $"{Environment.NewLine}… y {Group.Files.Count - 6} más" : string.Empty);
    public string Consequence { get; private set; } = string.Empty;
    public bool Resolved { get; private set; }

    /// <summary>"Estos 2 mods cambian lo mismo…": the question in plain words.</summary>
    public string Intro => $"Estos {Group.Mods.Count} mods cambian lo mismo. Elige cuál quieres que se vea en el juego.";

    /// <summary>One mod's model with another's textures: shown small, only when it applies.</summary>
    public string? MixWarning => Group.Kinds.Contains(ConflictKind.Model) && Group.Kinds.Contains(ConflictKind.Material)
        ? "Mezclar modelo y textura puede verse raro."
        : null;

    /// <summary>"Se verá «X»": the mod the game will show, in one glance.</summary>
    public string WinnerText { get; private set; } = string.Empty;

    internal void Evaluate(IReadOnlyList<PriorityItemViewModel> order)
    {
        var included = order.Where(p => p.Included).Select(p => p.Mod.Id).ToList();
        var inGroup = Group.Mods.OrderBy(m => order.ToList().FindIndex(p => p.Mod.Id == m.Id)).ToList();
        var winner = inGroup.FirstOrDefault(m => included.Contains(m.Id));
        Mods = [.. inGroup.Select(m => new ConflictModViewModel(m, m.Id == winner?.Id, included.Contains(m.Id)))];
        var remaining = inGroup.Count(m => included.Contains(m.Id));
        Resolved = remaining < 2;
        WinnerText = winner is null ? "Ninguno se incluye" : remaining < 2 ? $"Queda «{winner.DisplayTitle}»" : $"Se verá «{winner.DisplayTitle}»";
        Consequence = remaining < 2
            ? "Resuelto: solo queda uno de estos mods en el paquete."
            : (Group with { Winner = winner!, Mods = [.. inGroup.Where(m => included.Contains(m.Id))] }).Consequence;
    }

    public static string KindLabel(ConflictKind k) => k switch
    {
        ConflictKind.Model => "modelos",
        ConflictKind.Material => "texturas",
        ConflictKind.Sound => "sonidos",
        ConflictKind.Script => "scripts",
        ConflictKind.Particle => "partículas",
        ConflictKind.Interface => "interfaz",
        ConflictKind.Map => "mapas",
        _ => "otros",
    };
}

/// <summary>
/// Shown before writing a package that has overlapping files: which mods collide, on what, what will happen, and controls
/// to pick the mod to keep, reorder priorities or leave a mod out. Only the mods involved in a conflict are listed; the rest
/// of the package keeps its order. Nothing is overwritten silently.
/// </summary>
public sealed partial class ConflictResolutionViewModel : ObservableObject
{
    private readonly IReadOnlyList<string> _initialOrder;

    /// <summary>A batch button set the order: the conflicts left are decided, not pending.</summary>
    private bool _decided;

    public ConflictResolutionViewModel(VersusPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        Plan = plan;
        var involved = plan.Conflicts.SelectMany(c => c.Mods.Select(m => m.Id))
            .Concat(plan.ModelMixes.SelectMany(x => x.ModIds))
            .ToHashSet(StringComparer.Ordinal);
        foreach (var m in plan.Included.Where(m => involved.Contains(m.Id)))
        {
            Order.Add(new PriorityItemViewModel(m, Refresh));
        }

        _initialOrder = [.. plan.Included.Select(m => m.Id)];
        InvolvedText = $"{Order.Count} mod(s) implicados de {plan.Included.Count} en el paquete. Los demás no se ven afectados y mantienen su orden.";
        foreach (var g in plan.Conflicts)
        {
            Groups.Add(new ConflictGroupViewModel(g));
        }

        Excluded = [.. plan.Excluded.Select(e => $"{e.Mod.DisplayTitle}: {e.Reason}")];
        var titles = plan.Included.ToDictionary(m => m.Id, m => m.DisplayTitle);
        PotentialMixes = [.. plan.ModelMixes.Select(x =>
            $"{System.IO.Path.GetFileName(x.Model)}: piezas de {string.Join(" y ", x.ModIds.Select(id => titles.GetValueOrDefault(id, id)))}. Si se mezclan, el modelo puede verse roto; pon arriba el mod cuyo modelo prefieras.")];
        HarmlessNote = plan.IdenticalFiles.Count == 0 ? string.Empty
            : $"{plan.IdenticalFiles.Count} archivo(s) que comparten varios mods son idénticos: no son un problema y no se muestran como conflicto.";
        Refresh();
    }

    public VersusPlan Plan { get; }
    public ObservableCollection<PriorityItemViewModel> Order { get; } = [];
    public ObservableCollection<ConflictGroupViewModel> Groups { get; } = [];
    public IReadOnlyList<string> Excluded { get; }

    /// <summary>Potential conflicts: pieces of one model coming from different mods.</summary>
    public IReadOnlyList<string> PotentialMixes { get; }

    /// <summary>Shared files with identical content (harmless), reported so nothing is hidden.</summary>
    public string HarmlessNote { get; }

    [ObservableProperty]
    private string _headline = string.Empty;

    [ObservableProperty]
    private PriorityItemViewModel? _selectedItem;

    /// <summary>"3 mod(s) implicados de 40": the list shows only the mods that matter here.</summary>
    public string InvolvedText { get; }

    /// <summary>
    /// The whole package order: the involved mods take, in their new order, the places they already had; every other mod keeps
    /// its own place.
    /// </summary>
    public IReadOnlyList<string> Priority => VersusPlanner.MergePriority(_initialOrder, [.. Order.Select(o => o.Mod.Id)]);

    public IReadOnlySet<string> Removed => Order.Where(o => !o.Included).Select(o => o.Mod.Id).ToHashSet();
    public bool Changed => Removed.Count > 0 || !Priority.SequenceEqual(_initialOrder);

    /// <summary>Puts <paramref name="keep"/> above every other mod of its group, so its files win.</summary>
    [RelayCommand]
    private void Keep(ConflictModViewModel keep)
    {
        ArgumentNullException.ThrowIfNull(keep);
        var group = Groups.First(g => g.Mods.Contains(keep));
        var firstIndex = group.Group.Mods.Select(m => IndexOf(m.Id)).Min();
        var item = Order[IndexOf(keep.Mod.Id)];
        item.Included = true;
        Order.Move(Order.IndexOf(item), Math.Min(firstIndex, Order.IndexOf(item)));
        Refresh();
    }

    [RelayCommand]
    private void Remove(ConflictModViewModel mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        Order[IndexOf(mod.Mod.Id)].Included = false;
    }

    [RelayCommand]
    private void MoveUp(PriorityItemViewModel item) => Move(item, -1);

    [RelayCommand]
    private void MoveDown(PriorityItemViewModel item) => Move(item, +1);

    private void Move(PriorityItemViewModel item, int delta)
    {
        ArgumentNullException.ThrowIfNull(item);
        var i = Order.IndexOf(item);
        var j = i + delta;
        if (i < 0 || j < 0 || j >= Order.Count)
        {
            return;
        }

        Order.Move(i, j);
        SelectedItem = item;
        Refresh();
    }

    /// <summary>«Priorizar más recientes»: the most recently updated mod wins every conflict it is in.</summary>
    [RelayCommand]
    private void PreferNewest() => Reorder(Order.OrderByDescending(o => Updated(o.Mod)));

    /// <summary>
    /// «Resolver todo automáticamente»: every conflict goes to the most complete mod (the biggest one, the newest on a tie), so
    /// a whole replacement is not mixed with pieces of another. Every mod stays in the package.
    /// </summary>
    [RelayCommand]
    private void ResolveAll()
    {
        foreach (var o in Order)
        {
            o.Included = true;
        }

        Reorder(Order.OrderByDescending(o => o.Mod.SizeBytes).ThenByDescending(o => Updated(o.Mod)));
    }

    private static DateTime Updated(ModRecord m) => m.Workshop?.TimeUpdated?.UtcDateTime ?? m.ModifiedUtc;

    private void Reorder(IEnumerable<PriorityItemViewModel> sorted)
    {
        var list = sorted.ToList();
        for (var i = 0; i < list.Count; i++)
        {
            Order.Move(Order.IndexOf(list[i]), i);
        }

        _decided = true;
        Refresh();
    }

    /// <summary>Drag and drop in the list: puts <paramref name="item"/> at <paramref name="index"/>.</summary>
    public void MoveTo(PriorityItemViewModel item, int index)
    {
        ArgumentNullException.ThrowIfNull(item);
        var from = Order.IndexOf(item);
        var to = Math.Clamp(index, 0, Order.Count - 1);
        if (from < 0 || from == to)
        {
            return;
        }

        Order.Move(from, to);
        SelectedItem = item;
        Refresh();
    }

    private int IndexOf(string id) => Order.ToList().FindIndex(o => o.Mod.Id == id);

    private void Refresh()
    {
        for (var i = 0; i < Order.Count; i++)
        {
            Order[i].Position = i + 1;
        }

        foreach (var g in Groups)
        {
            g.Evaluate(Order);
        }

        // ItemsControl over immutable group view models: re-insert to refresh their bindings.
        var snapshot = Groups.ToList();
        Groups.Clear();
        foreach (var g in snapshot.OrderBy(g => g.Resolved))
        {
            Groups.Add(g);
        }

        var open = Groups.Count(g => !g.Resolved);
        var count = Plan.Included.Count - Removed.Count;
        Headline = open == 0 ? $"Todo decidido · {count} mod(s) en el paquete"
            : _decided ? $"Ya elegimos por ti en {open} caso(s). Revísalo y acepta · {count} mod(s) en el paquete"
            : $"{open} caso(s) en los que dos mods cambian lo mismo · {count} mod(s) en el paquete";
    }
}
