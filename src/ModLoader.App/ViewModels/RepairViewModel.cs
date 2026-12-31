using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Core;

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
    private readonly DiagnosticsViewModel _checkup;
    private readonly GameViewModel _copies;
    private readonly Action _openMods;

    public RepairViewModel(AppState state, GameViewModel copies, ActivityViewModel? history, Action openMods)
        : base(state)
    {
        _copies = copies;
        _openMods = openMods;
        var checkup = _checkup = new DiagnosticsViewModel(state)
        {
            Symptoms =
            [
                new("objetos/caja", Lang.T("No veo mis mods"), Lang.T("Buscamos por qué"), MissingModsCommand),
                new("objetos/tele", Lang.T("El juego no abre"), Lang.T("Probamos sin mods"), WontOpenCommand),
                new("objetos/pastillas", Lang.T("Borré algo sin querer"), Lang.T("Está en la papelera"), GoBackCommand),
                new("objetos/libreta", Lang.T("Algo quedó raro"), Lang.T("Volvemos a antes"), GoBackCommand),
            ],
        };
        _pages = history is null ? [checkup, copies] : [checkup, copies, history];
        Tabs = history is null ? [Lang.T("Arreglar"), Lang.T("Volver atrás")] : [Lang.T("Arreglar"), Lang.T("Volver atrás"), Lang.T("Historial")];
        foreach (var page in _pages)
        {
            page.PropertyChanged += OnTabChanged;
        }
    }

    public override string Title => Lang.T("Reparar");
    public override string Glyph => "\uE90F";
    public override SectionLook Look => SectionLooks.Repair;
    public override string Sprite => "menu/reparar";

    public IReadOnlyList<string> Tabs { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Active))]
    private int _tabIndex;

    /// <summary>The open tab: the window shows its progress and its messages.</summary>
    public override PageViewModel Active => _pages[Math.Clamp(TabIndex, 0, _pages.Count - 1)];

    async partial void OnTabIndexChanged(int value) => await Active.OnShownAsync();

    public override Task OnShownAsync() => Active.OnShownAsync();

    [RelayCommand]
    private void GoBack() => TabIndex = (int)RepairTab.Copies;

    /// <summary>A broken package is shown here with its button; otherwise the mods only have to be put again.</summary>
    [RelayCommand]
    private async Task MissingMods()
    {
        await _checkup.AnalyzeCommand.ExecuteAsync(null);
        if (_checkup.PackageIsWrong)
        {
            State.Notify(Lang.T("Encontramos por qué: arréglalo aquí abajo."), ToastKind.Warning);
            return;
        }

        _openMods();
        State.Notify(Lang.T("Tu juego está bien. Elige tus mods y ponlos otra vez."), ToastKind.Info);
    }

    /// <summary>First without mods; if it already has none, the game itself is what Steam has to look at.</summary>
    [RelayCommand]
    private async Task WontOpen()
    {
        if (Context.GameServices is not { } gs)
        {
            State.Notify(Lang.T("Dinos dónde está el juego en «Ajustes»."), ToastKind.Warning);
        }
        else if (await Task.Run(() => gs.Engine.GetMountState().IsMounted))
        {
            await _copies.UnmountCommand.ExecuteAsync(null);
        }
        else if (Dialogs.Confirm(Lang.T("El juego no abre"),
            Lang.T("Tu juego ya está sin los mods de EITOX, así que el fallo es de otra cosa.\n\nSteam puede revisarlo y volver a bajar lo que esté roto. Tarda unos minutos."),
            confirmText: Lang.T("Que lo revise Steam")))
        {
            Guard(ExternalApps.VerifyGame);
        }
    }

    /// <summary>The tabs cannot change while one of them works.</summary>
    private void OnTabChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IsBusy))
        {
            IsBusy = Active.IsBusy;
        }
    }
}
