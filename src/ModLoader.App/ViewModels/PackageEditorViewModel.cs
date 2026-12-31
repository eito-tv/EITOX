using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Modpacks;
using ModLoader.Services;

namespace ModLoader.App.ViewModels;

/// <summary>What the editor hands back: only applied by the caller, after the user pressed «Guardar».</summary>
public sealed record PackageEditResult(string? Description, IReadOnlyList<ModRef> Mods);

/// <summary>One mod of the package being edited (it may be missing from the library).</summary>
public sealed partial class PackageEntryViewModel(ModRef reference, ModRecord? mod, bool versus) : ObservableObject
{
    public ModRef Ref { get; } = reference;
    public ModRecord? Mod { get; } = mod;
    public string Title => Mod?.DisplayTitle ?? Ref.Title ?? Ref.FileName;
    public string? Preview => ModPhoto.Of(Mod);
    public string Size => Mod is null ? "—" : ModItemViewModel.FormatSize(Mod.SizeBytes);

    public Tone Tone => Mod is null ? Tone.Warn : versus && !Mod.VersusCompatible ? Tone.Bad : ModPresentation.ToneOf(ModPresentation.Status(Mod, false));

    public string Note => Mod is null ? Lang.T("No lo tienes: se usará sin él.")
        : versus && !Mod.VersusCompatible ? Lang.F($"Se queda fuera: {Lang.Show(Mod.VersusBlockReason)}")
        : ModPresentation.Label(ModPresentation.Status(Mod, false));

    [ObservableProperty]
    private int _position;
}

/// <summary>A library mod that can be added to the package.</summary>
public sealed class AvailableModViewModel(ModRecord mod, bool versus)
{
    public ModRecord Mod { get; } = mod;
    public string Title => Mod.DisplayTitle;
    public string? Preview => ModPhoto.Of(Mod);
    public string Size => ModItemViewModel.FormatSize(Mod.SizeBytes);
    public bool CanAdd => versus ? Mod.VersusCompatible : Mod.IsValid;
    public Tone Tone => CanAdd ? ModPresentation.ToneOf(ModPresentation.Status(Mod, false)) : Tone.Bad;
    public string StatusText => CanAdd ? ModPresentation.ShortLabel(ModPresentation.Status(Mod, false)) : ModPresentation.Label(ModPresentation.Status(Mod, false));
    public string Reason => CanAdd ? ModPresentation.Headline(ModPresentation.Status(Mod, false), false) : Lang.Show(Mod.VersusBlockReason) ?? Lang.T("No se puede añadir.");
}

/// <summary>
/// «Editar contenido» of a package: its mods in priority order (drag to reorder, first wins shared files) and a searchable
/// list of the library to add more. Blocked mods are shown with the reason and cannot be added.
/// </summary>
public sealed partial class PackageEditorViewModel : ObservableObject
{
    private readonly IReadOnlyList<ModRecord> _library;
    private readonly bool _versus;

    public PackageEditorViewModel(Profile profile, IReadOnlyList<ModRecord> library, string? cover)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(library);
        _library = library;
        _versus = ModPackageService.IsVersusPackage(profile);
        Name = profile.Name;
        Cover = cover;
        Description = profile.Description ?? string.Empty;
        foreach (var r in profile.Mods)
        {
            Entries.Add(new PackageEntryViewModel(r, library.FirstOrDefault(r.Matches), _versus));
        }

        Refresh();
    }

    public string Name { get; }
    public string? Cover { get; }
    public ObservableCollection<PackageEntryViewModel> Entries { get; } = [];
    public ObservableCollection<AvailableModViewModel> Available { get; } = [];

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private string _query = string.Empty;

    /// <summary>Hide mods that cannot go into this package (on by default, so the list stays short).</summary>
    [ObservableProperty]
    private bool _onlyUsable = true;

    [ObservableProperty]
    private string _summary = string.Empty;

    [ObservableProperty]
    private PackageEntryViewModel? _selectedEntry;

    partial void OnQueryChanged(string value) => RefreshAvailable();

    partial void OnOnlyUsableChanged(bool value) => RefreshAvailable();

    [RelayCommand]
    private void Add(AvailableModViewModel item)
    {
        if (item is null || !item.CanAdd || Entries.Any(e => e.Mod?.Id == item.Mod.Id))
        {
            return;
        }

        Entries.Add(new PackageEntryViewModel(ModRef.From(item.Mod), item.Mod, _versus));
        Refresh();
    }

    [RelayCommand]
    private void Remove(PackageEntryViewModel entry)
    {
        if (entry is not null && Entries.Remove(entry))
        {
            Refresh();
        }
    }

    [RelayCommand]
    private void MoveUp(PackageEntryViewModel entry) => MoveTo(entry, Entries.IndexOf(entry) - 1);

    [RelayCommand]
    private void MoveDown(PackageEntryViewModel entry) => MoveTo(entry, Entries.IndexOf(entry) + 1);

    public void MoveTo(PackageEntryViewModel entry, int index)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var from = Entries.IndexOf(entry);
        var to = Math.Clamp(index, 0, Entries.Count - 1);
        if (from < 0 || from == to)
        {
            return;
        }

        Entries.Move(from, to);
        SelectedEntry = entry;
        Refresh();
    }

    public PackageEditResult Result() =>
        new(string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(), [.. Entries.Select(e => e.Mod is null ? e.Ref : ModRef.From(e.Mod))]);

    private void Refresh()
    {
        for (var i = 0; i < Entries.Count; i++)
        {
            Entries[i].Position = i + 1;
        }

        var present = Entries.Where(e => e.Mod is not null).Select(e => e.Mod!).ToList();
        var usable = _versus ? present.Count(m => m.VersusCompatible) : present.Count;
        var left = Entries.Count - usable;
        Summary = $"{LibraryViewModel.Count(Entries.Count, Lang.T("mod"), Lang.T("mods"))} · {ModItemViewModel.FormatSize(present.Sum(m => m.SizeBytes))}"
                  + (left > 0 ? Lang.F($" · {left} se quedan fuera") : string.Empty);
        RefreshAvailable();
    }

    private void RefreshAvailable()
    {
        var inside = Entries.Where(e => e.Mod is not null).Select(e => e.Mod!.Id).ToHashSet(StringComparer.Ordinal);
        Available.Clear();
        foreach (var m in _library.Where(m => !inside.Contains(m.Id))
                     .Where(m => Query.Length == 0 || m.DisplayTitle.Contains(Query, StringComparison.CurrentCultureIgnoreCase) || m.FileName.Contains(Query, StringComparison.OrdinalIgnoreCase))
                     .Select(m => new AvailableModViewModel(m, _versus))
                     .Where(a => !OnlyUsable || a.CanAdd)
                     .OrderBy(a => a.Title, StringComparer.CurrentCultureIgnoreCase))
        {
            Available.Add(m);
        }
    }
}
