using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.App.Infrastructure.Scenes;
using ModLoader.Config;
using ModLoader.Config.Autoexec;
using ModLoader.Core;

namespace ModLoader.App.ViewModels;

/// <summary>The three ways to change the same settings.</summary>
public enum ToolsView
{
    /// <summary>One theme at a time, with questions and ready answers.</summary>
    Easy,

    /// <summary>The same themes with every control the game has.</summary>
    All,

    /// <summary>The autoexec itself.</summary>
    File,
}

/// <summary>
/// «Autoexec»: nine themes, the game as it will look and what can be changed of the chosen one. Everything is a draft until
/// «Guardar y usar», which writes all of it as one change, with one copy to come back to.
/// </summary>
public sealed partial class ToolsViewModel : PageViewModel
{
    private bool _commandsRequested;

    public ToolsViewModel(AppState state, SceneChoice scenes)
        : base(state)
    {
        var catalog = new AutoexecCatalog();
        Scenes = scenes;
        Crosshair = new CrosshairToolModule(this, catalog.Crosshair);
        Fps = new FpsToolModule(this, catalog.Fps);
        Image = new ImageToolModule(this, catalog.Image);
        Controls = new ControlsToolModule(this, catalog.Controls);
        Vision = new InfectedVisionToolModule(this);
        Modules =
        [
            Crosshair,
            new GlowsToolModule(this, catalog.Glows),
            Image,
            new BindsToolModule(this, catalog.Binds),
            Controls,
            new AudioToolModule(this, catalog.Audio),
            Fps,
            new LerpToolModule(this, catalog.Lerp),
            Vision,
        ];
        _selectedModule = Crosshair;
        Crosshair.IsSelected = true;
        _view = Context.Settings.AllToolOptions ? ToolsView.All : ToolsView.Easy;
        File = new AutoexecViewModel(state, catalog);
        File.Written += Show;
        File.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AutoexecViewModel.IsDirty))
            {
                RefreshBar();
            }
        };
    }

    public override string Title => "Autoexec";
    public override string Sprite => "menu/personalizar";
    public override string Glyph => "\uE790";
    public override SectionLook Look => SectionLooks.Tools;
    public override PageViewModel Active => IsFile ? File : this;

    /// <summary>The place of the home page: the preview is in it.</summary>
    public SceneChoice Scenes { get; }

    public IReadOnlyList<ToolModuleViewModel> Modules { get; }
    public CrosshairToolModule Crosshair { get; }
    public FpsToolModule Fps { get; }
    public ImageToolModule Image { get; }
    public ControlsToolModule Controls { get; }
    public InfectedVisionToolModule Vision { get; }
    public AutoexecViewModel File { get; }

    /// <summary>The frames per second the blinking of the contours is timed for, until the player says theirs.</summary>
    public int LikelyFps => Fps.Likely;

    [ObservableProperty]
    private ToolModuleViewModel _selectedModule;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ViewIndex), nameof(IsFile), nameof(Active))]
    private ToolsView _view;

    [ObservableProperty]
    private bool _hasGame = true;

    public bool IsFile => View == ToolsView.File;

    /// <summary>The tab of the header, none with the autoexec open. Another one may have to ask first, so it changes when that is settled.</summary>
    public int ViewIndex
    {
        get => IsFile ? -1 : (int)View;
        set
        {
            if (value >= 0)
            {
                Application.Current?.Dispatcher.BeginInvoke(async () => await ShowViewAsync((ToolsView)value), DispatcherPriority.Input);
            }
        }
    }

    partial void OnSelectedModuleChanged(ToolModuleViewModel value)
    {
        foreach (var m in Modules)
        {
            m.IsSelected = m == value;
        }
    }

    partial void OnViewChanged(ToolsView value)
    {
        if (value != ToolsView.File)
        {
            Context.Settings.AllToolOptions = value == ToolsView.All;
            State.SaveSettings();
        }

        RefreshBar();
    }

    // ================================================================== lifecycle

    public override async Task OnShownAsync()
    {
        HasGame = Context.GameServices is not null;
        if (!HasGame)
        {
            return;
        }

        await ReloadAsync();
        if (!_commandsRequested)
        {
            // Slow the first time: it reads the commands the game knows. Only the editor uses them, to mark the rest.
            _commandsRequested = true;
            await Task.Run(Context.RequireGame().Autoexec.LoadGameCommands);
            File.Review();
        }
    }

    /// <summary>Opens the page on a theme (from the home page); null keeps the current one.</summary>
    public void Focus(string? moduleId)
    {
        if (moduleId is not null && Modules.FirstOrDefault(m => m.Id == moduleId) is { } module)
        {
            SelectedModule = module;
            ViewIndex = Context.Settings.AllToolOptions ? (int)ToolsView.All : (int)ToolsView.Easy;
        }
    }

    private async Task ReloadAsync()
    {
        if (Context.GameServices is not { } gs)
        {
            return;
        }

        AutoexecState? file = null;
        InfectedVisionStatus? vision = null;
        string? sight = null;
        var mods = State.Mods;
        await RunAsync("Leyendo tus ajustes", () =>
        {
            file = AutoexecState.Of(gs.Autoexec, gs.Autoexec.Read());
            vision = gs.InfectedVision.Status();
            sight = gs.Crosshair.Now(mods).Name;
        });
        Crosshair.Instead = sight;
        if (file is not null)
        {
            Show(file);
        }

        if (vision is not null)
        {
            Vision.Show(vision);
        }
    }

    private void Show(AutoexecState file)
    {
        // The contours go last: until the player says their FPS, they take them from «Fluidez».
        foreach (var m in Modules.OfType<AutoexecToolModule>().OrderBy(m => m is GlowsToolModule))
        {
            m.Load(file.Snapshot);
        }

        File.Show(file);
        RefreshBar();
    }

    // ================================================================== what is not saved

    private List<AutoexecToolModule> Pending => [.. Modules.OfType<AutoexecToolModule>().Where(m => m.HasPending)];

    /// <summary>There is something to save, in the themes or in the text of the file (never in both: changing of view asks first).</summary>
    public bool HasUnsaved => File.IsDirty || Pending.Count > 0;

    public string BarText => IsFile
        ? File.IsDirty ? Lang.T("Cambiaste el archivo y falta guardarlo.") : Lang.T("El archivo está guardado.")
        : Pending switch
        {
            [] => Lang.T("Todo está guardado."),
            [var one] => Lang.F($"Falta guardar: {one.Title}."),
            var several => Lang.F($"Falta guardar: {string.Join(", ", several.Take(several.Count - 1).Select(m => m.Title)) + Lang.T(" y ") + several[^1].Title}."),
        };

    public string BarHelp => HasUnsaved ? Lang.T("Antes se guarda una copia, por si te arrepientes.") : string.Empty;

    /// <summary>A draft changed.</summary>
    public void OnDraftChanged() => RefreshBar();

    private void RefreshBar()
    {
        OnPropertyChanged(nameof(HasUnsaved));
        OnPropertyChanged(nameof(BarText));
        OnPropertyChanged(nameof(BarHelp));
        SaveCommand.NotifyCanExecuteChanged();
        DiscardCommand.NotifyCanExecuteChanged();
        UndoLastCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(HasUnsaved))]
    private async Task Save()
    {
        if (File.IsDirty)
        {
            await File.SaveAsync();
            return;
        }

        if (Context.GameServices is not { } gs)
        {
            return;
        }

        var pending = Pending;
        var desired = pending.ToDictionary(m => m.Id, m => m.Desired());
        AutoexecState? file = null;
        await RunAsync("Guardando", () => file = AutoexecState.Of(gs.Autoexec, gs.Autoexec.ApplyModules(desired)));
        if (file is null)
        {
            return;
        }

        foreach (var m in pending)
        {
            m.DiscardDraft(); // so that loading shows what was written and not the draft
        }

        Show(file);
        Status = State.GameRunning ? Lang.T("✓ Guardado. Cierra y abre el juego para verlo.") : Lang.T("✓ Guardado. Lo verás la próxima vez que juegues.");
    }

    [RelayCommand(CanExecute = nameof(HasUnsaved))]
    private void Discard()
    {
        File.Discard();
        foreach (var m in Pending)
        {
            m.DiscardDraft();
        }
    }

    private bool CanUndoLast => !HasUnsaved && File.Copies.Count > 0;

    [RelayCommand(CanExecute = nameof(CanUndoLast))]
    private Task UndoLast() => File.RestoreBackupCommand.ExecuteAsync(File.Copies[0]);

    /// <summary>«Ver autoexec», and back to the way the player had it.</summary>
    [RelayCommand]
    private Task ToggleFile() => ShowViewAsync(!IsFile ? ToolsView.File : Context.Settings.AllToolOptions ? ToolsView.All : ToolsView.Easy);

    /// <summary>Between the themes and the file, what is not saved is saved or left first: both write the same file.</summary>
    private async Task ShowViewAsync(ToolsView view)
    {
        if (view != View && HasUnsaved && (IsFile || view == ToolsView.File))
        {
            switch (Dialogs.Choose(Lang.T("Cambios sin guardar"), Lang.F($"{BarText} ¿Lo guardamos antes de seguir?"), Lang.T("Guardar"), Lang.T("No guardar")))
            {
                case true:
                    await Save();
                    break;
                case false:
                    Discard();
                    break;
            }

            if (HasUnsaved)
            {
                view = View;
            }
        }

        View = view;
        OnPropertyChanged(nameof(ViewIndex)); // the tab goes back when it stays
    }

    // ================================================================== at once

    [RelayCommand]
    private void Select(ToolModuleViewModel module) => SelectedModule = module;

    /// <summary>A cfg dropped on the page.</summary>
    public async Task ImportAsync(string path)
    {
        if (HasGame)
        {
            await ShowViewAsync(ToolsView.File);
            if (IsFile)
            {
                await File.AnalyzeAsync(path);
            }
        }
    }

    /// <summary>Switches a theme off without losing it, or on again.</summary>
    public async void RequestToggle(ToolModuleViewModel module, bool on)
    {
        if (Context.GameServices is not { } gs)
        {
            return;
        }

        if (module is not AutoexecToolModule theme)
        {
            await SetVisionAsync(on);
            return;
        }

        if (on && !theme.IsSwitchedOff)
        {
            Status = Lang.T("Elige cómo lo quieres y pulsa «Guardar y usar».");
            return;
        }

        AutoexecState? file = null;
        await RunAsync(on ? $"Encendiendo {module.Title}" : $"Apagando {module.Title}", () => file = AutoexecState.Of(gs.Autoexec, gs.Autoexec.SetModuleEnabled(module.Id, on)));
        if (file is not null)
        {
            Show(file);
            Status = on ? Lang.F($"✓ {module.Title}: encendido.") : Lang.F($"{module.Title}: apagado. Enciéndelo cuando quieras.");
        }
    }

    /// <summary>The orange filter is not in the autoexec: it changes at once, with the game closed.</summary>
    public async Task SetVisionAsync(bool remove)
    {
        if (Context.GameServices is not { } gs)
        {
            return;
        }

        if (State.GameRunning)
        {
            Dialogs.Info(Vision.Title, Lang.T("Cierra el juego para poder cambiarlo."));
            Vision.Show(gs.InfectedVision.Status());
            return;
        }

        var question = remove
            ? Lang.T("Verás los colores normales del mapa cuando seas infectado. Solo cambia para ti y se puede deshacer.")
            : Lang.T("Vuelve el filtro de color que trae el juego.");
        if (!Dialogs.Confirm(remove ? Lang.T("Quitar el filtro naranja") : Lang.T("Volver al original"), question, confirmText: remove ? Lang.T("Quitar filtro") : Lang.T("Volver al original")))
        {
            Vision.Show(gs.InfectedVision.Status());
            return;
        }

        InfectedVisionStatus? status = null;
        await RunAsync(remove ? "Quitando el filtro" : "Volviendo al original", () =>
        {
            if (remove)
            {
                gs.InfectedVision.RemoveFilter();
            }
            else
            {
                gs.InfectedVision.Restore();
            }

            status = gs.InfectedVision.Status();
        });
        Vision.Show(status ?? gs.InfectedVision.Status());
        if (status is not null)
        {
            Status = remove ? Lang.T("✓ Filtro naranja quitado.") : Lang.T("✓ Vuelve el filtro del juego.");
        }
    }
}
