using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ModLoader.App.ViewModels;

public enum RepairTab
{
    Checkup,
    Copies,
    History,
}

/// <summary>
/// «Reparar»: one place for everything that brings the game back to health. It only holds three pages under tabs: the
/// check-up, the safety copies with the trash, and the history (not on the Beta).
/// </summary>
public sealed partial class RepairViewModel : PageViewModel
{
    private readonly IReadOnlyList<PageViewModel> _pages;

    public RepairViewModel(AppState state, DiagnosticsViewModel checkup, GameViewModel copies, ActivityViewModel? history)
        : base(state)
    {
        _pages = history is null ? [checkup, copies] : [checkup, copies, history];
        Tabs = history is null ? ["Revisión", "Copias y papelera"] : ["Revisión", "Copias y papelera", "Historial"];
        foreach (var page in _pages)
        {
            page.PropertyChanged += OnTabChanged;
        }
    }

    public override string Title => "Reparar";
    public override string Glyph => "\uE90F";
    public override string Sprite => "menu/reparar";

    public IReadOnlyList<string> Tabs { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Active))]
    private int _tabIndex;

    /// <summary>The open tab: the window shows its progress and its messages.</summary>
    public override PageViewModel Active => _pages[Math.Clamp(TabIndex, 0, _pages.Count - 1)];

    async partial void OnTabIndexChanged(int value) => await Active.OnShownAsync();

    public override Task OnShownAsync() => Active.OnShownAsync();

    /// <summary>The tabs cannot change while one of them works.</summary>
    private void OnTabChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IsBusy))
        {
            IsBusy = Active.IsBusy;
        }
    }
}
