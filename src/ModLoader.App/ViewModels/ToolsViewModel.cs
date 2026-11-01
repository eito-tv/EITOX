using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Config;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>One editable console variable bound to a slider or checkbox.</summary>
public sealed partial class CvarItem(CvarSpec spec) : ObservableObject
{
    public CvarSpec Spec { get; } = spec;
    public string Label => Spec.Label;
    public string Name => Spec.Name;
    public bool IsToggle => Spec.Kind == CvarKind.Toggle;
    public double Step => Spec.Kind == CvarKind.Fractional ? 0.1 : 1;
    public string VerifiedText => Spec.Verified ? string.Empty : "sin verificar en consola";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Display), nameof(IsOn))]
    private double _value = spec.Default;

    public bool IsOn
    {
        get => Value >= 0.5;
        set => Value = value ? 1 : 0;
    }

    public string Display => Spec.Format(Math.Clamp(Value, Spec.Min, Spec.Max));
}

public sealed partial class ToolsViewModel : PageViewModel
{
    public ToolsViewModel(AppState state)
        : base(state)
    {
        foreach (var c in ToolCvars.Crosshair)
        {
            var item = new CvarItem(c);
            item.PropertyChanged += (_, _) => OnPropertyChanged(nameof(CrosshairPreview));
            Crosshair.Add(item);
        }

        foreach (var v in ToolCvars.Visual)
        {
            Visual.Add(new CvarItem(v));
        }
    }

    public override string Title => "Herramientas";
    public override string Glyph => "";

    /// <summary>Open tab (0 Autoexec, 1 Mira, 2 Cámara, 3 Visual, 4 Sprays); set from the home page cards.</summary>
    [ObservableProperty]
    private int _selectedTab;

    public ObservableCollection<CvarItem> Crosshair { get; } = [];
    public ObservableCollection<CvarItem> Visual { get; } = [];
    public ObservableCollection<string> Presets { get; } = [];

    public Brush CrosshairPreview
    {
        get
        {
            byte V(string n) => (byte)Math.Clamp(Crosshair.First(c => c.Name == n).Value, 0, 255);
            var b = new SolidColorBrush(Color.FromArgb(V("cl_crosshair_alpha"), V("cl_crosshair_red"), V("cl_crosshair_green"), V("cl_crosshair_blue")));
            b.Freeze();
            return b;
        }
    }

    [ObservableProperty]
    private string _cameraKey = "V";

    [ObservableProperty]
    private string _cameraConflicts = string.Empty;

    [ObservableProperty]
    private string? _selectedPreset;

    [ObservableProperty]
    private string _presetContent = string.Empty;

    [ObservableProperty]
    private string _newPresetName = string.Empty;

    [ObservableProperty]
    private string _managedBlocks = string.Empty;

    // Spray studio
    [ObservableProperty]
    private string _sprayName = "mi_spray";

    [ObservableProperty]
    private int _spraySizeIndex = 2;

    [ObservableProperty]
    private int _sprayFitIndex;

    [ObservableProperty]
    private int _sprayFps = 10;

    [ObservableProperty]
    private BitmapSource? _sprayPreview;

    [ObservableProperty]
    private string _sprayInfo = "Elige una imagen (PNG, JPG, BMP, GIF animado…).";

    private IReadOnlyList<RgbaImage> _sprayFrames = [];
    private SprayResult? _lastSpray;

    public IReadOnlyList<int> SpraySizes { get; } = [64, 128, 256, 512];
    public IReadOnlyList<string> SprayFits { get; } = ["Ajustar (bandas transparentes)", "Rellenar (recortar)", "Estirar"];

    partial void OnSelectedPresetChanged(string? value)
    {
        if (value is not null)
        {
            PresetContent = Context.RequireGame().Config.ReadPreset(value);
        }
    }

    public override Task OnShownAsync()
    {
        if (Context.GameServices is null)
        {
            return Task.CompletedTask;
        }

        Presets.Clear();
        foreach (var p in Context.GameServices.Config.ListPresets())
        {
            Presets.Add(p);
        }

        DescribeBlocks();
        RefreshSprays();
        return Task.CompletedTask;
    }

    private void DescribeBlocks()
    {
        var sections = Context.RequireGame().Config.LoadAutoexec().Sections;
        ManagedBlocks = sections.Count == 0 ? "autoexec.cfg no tiene bloques de ModLoader." : "Bloques de ModLoader en autoexec.cfg: " + string.Join(", ", sections);
    }

    private static Dictionary<string, double> Values(IEnumerable<CvarItem> items) => items.ToDictionary(i => i.Name, i => i.Value);

    [RelayCommand]
    private Task ApplyCrosshair() => RunAsync("Aplicando mira", () => { Context.RequireGame().Config.ApplyCrosshair(Values(Crosshair)); DescribeBlocks(); });

    [RelayCommand]
    private Task RemoveCrosshair() => RunAsync("Quitando mira", () => { Context.RequireGame().Config.RemoveBlock(ConfigManager.SectionCrosshair); DescribeBlocks(); });

    [RelayCommand]
    private Task ApplyVisual() => RunAsync("Aplicando ajustes visuales", () => { Context.RequireGame().Config.ApplyVisual(Values(Visual)); DescribeBlocks(); });

    [RelayCommand]
    private Task RemoveVisual() => RunAsync("Quitando ajustes visuales", () => { Context.RequireGame().Config.RemoveBlock(ConfigManager.SectionVisual); DescribeBlocks(); });

    [RelayCommand]
    private Task CheckCamera() => RunAsync("Comprobando tecla", () =>
    {
        var conflicts = Context.RequireGame().Config.FindKeyConflicts(CameraKey, ConfigManager.SectionCamera);
        CameraConflicts = conflicts.Count == 0 ? "La tecla está libre." : string.Join(Environment.NewLine, conflicts.Select(c => $"«{c.Key}» ya ejecuta «{c.ExistingCommand}» en {c.File}"));
    });

    [RelayCommand]
    private Task ApplyCamera() => RunAsync("Aplicando cámara", () =>
    {
        var config = Context.RequireGame().Config;
        var conflicts = config.FindKeyConflicts(CameraKey, ConfigManager.SectionCamera);
        if (conflicts.Count > 0 && !Dialogs.Confirm("Tecla ocupada", $"La tecla {CameraKey} ya está asignada:\n{string.Join("\n", conflicts.Select(c => $"{c.ExistingCommand} ({c.File})"))}\n\n¿Reasignarla a la cámara en tercera persona?"))
        {
            return;
        }

        config.ApplyCamera(CameraKey);
        CameraConflicts = $"Tecla {CameraKey.ToUpperInvariant()} → thirdpersonshoulder";
        DescribeBlocks();
    });

    [RelayCommand]
    private Task RemoveCamera() => RunAsync("Quitando cámara", () => { Context.RequireGame().Config.RemoveBlock(ConfigManager.SectionCamera); DescribeBlocks(); });

    [RelayCommand]
    private Task ImportPreset() => RunAsync("Importando preset", async () =>
    {
        var file = Dialogs.OpenFile("Configuración de Source (*.cfg)|*.cfg");
        if (file is null)
        {
            return;
        }

        Context.RequireGame().Config.ImportPreset(file);
        await OnShownAsync();
    });

    [RelayCommand]
    private Task SavePreset() => RunAsync("Guardando preset", async () =>
    {
        var name = string.IsNullOrWhiteSpace(NewPresetName) ? SelectedPreset : NewPresetName;
        if (string.IsNullOrWhiteSpace(name))
        {
            Dialogs.Info("Presets", "Escribe un nombre para el preset.");
            return;
        }

        Context.RequireGame().Config.SavePreset(name, PresetContent);
        NewPresetName = string.Empty;
        await OnShownAsync();
    });

    [RelayCommand]
    private Task ActivatePreset() => RunAsync("Activando preset", () =>
    {
        if (SelectedPreset is null)
        {
            return;
        }

        Context.RequireGame().Config.ActivatePreset(SelectedPreset);
        DescribeBlocks();
    });

    [RelayCommand]
    private Task RemovePresetBlock() => RunAsync("Quitando preset", () => { Context.RequireGame().Config.RemoveBlock(ConfigManager.SectionPreset); DescribeBlocks(); });

    [RelayCommand]
    private Task DeletePreset() => RunAsync("Eliminando preset", async () =>
    {
        if (SelectedPreset is null || !Dialogs.Confirm("Eliminar preset", $"¿Eliminar el preset «{SelectedPreset}»?", danger: true))
        {
            return;
        }

        Context.RequireGame().Config.DeletePreset(SelectedPreset, userConfirmed: true);
        PresetContent = string.Empty;
        await OnShownAsync();
    });

    [RelayCommand]
    private Task PickSprayImage() => RunAsync("Cargando imagen", async () =>
    {
        var file = Dialogs.OpenFile("Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif;*.tiff");
        if (file is null)
        {
            return;
        }

        _sprayFrames = await Task.Run(() => WicImageLoader.Load(file));
        SprayName = SprayBuilder.SanitizeName(Path.GetFileNameWithoutExtension(file));
        await BuildSpray();
    });

    [RelayCommand]
    private Task BuildSpray() => RunAsync("Convirtiendo a VTF", async () =>
    {
        if (_sprayFrames.Count == 0)
        {
            return;
        }

        var options = new SprayOptions { Size = SpraySizes[SpraySizeIndex], Fit = (FitMode)SprayFitIndex, FramesPerSecond = SprayFps };
        var frames = _sprayFrames;
        var name = SprayName;
        _lastSpray = await Task.Run(() => SprayBuilder.Build(name, frames, options));
        // Preview the actual compressed result (decoded back from the VTF) so the user sees DXT artefacts honestly.
        SprayPreview = WicImageLoader.ToBitmap(VtfFile.ReadFrames(_lastSpray.Vtf)[0]);
        SprayInfo = string.Format(CultureInfo.CurrentCulture, "{0} · {1}×{1} · {2} fotograma(s) · {3} · {4:0.0} KB{5}",
            _lastSpray.Name, _lastSpray.Info.Width, _lastSpray.Info.Frames, _lastSpray.Info.Format, _lastSpray.Vtf.Length / 1024d,
            _lastSpray.Warnings.Count > 0 ? Environment.NewLine + string.Join(Environment.NewLine, _lastSpray.Warnings) : string.Empty);
    });

    [RelayCommand]
    private Task SaveSprayFiles() => RunAsync("Guardando VTF", () =>
    {
        if (_lastSpray is null)
        {
            return;
        }

        var path = Dialogs.SaveFile("Valve Texture (*.vtf)|*.vtf", _lastSpray.Name + ".vtf");
        if (path is null)
        {
            return;
        }

        File.WriteAllBytes(path, _lastSpray.Vtf);
        File.WriteAllText(Path.ChangeExtension(path, ".vmt"), _lastSpray.Vmt);
    });

    [RelayCommand]
    private Task InstallSpray() => RunAsync("Instalando spray", () =>
    {
        if (_lastSpray is null)
        {
            return;
        }

        var gs = Context.RequireGame();
        var replace = false;
        if (gs.Sprays.Exists(_lastSpray.Name))
        {
            if (!gs.Sprays.IsOwned(_lastSpray.Name))
            {
                Dialogs.ShowError("Sprays", $"Ya hay un spray «{_lastSpray.Name}» que no instaló ModLoader. Cambia el nombre para no sobrescribirlo.");
                return;
            }

            if (!Dialogs.Confirm("Reemplazar spray", $"Ya instalaste un spray llamado «{_lastSpray.Name}». ¿Reemplazarlo por el nuevo? (Se guarda una copia antes.)"))
            {
                return;
            }

            replace = true;
        }

        var lines = gs.Sprays.Install(_lastSpray, replaceOwn: replace);
        RefreshSprays();
        if (Dialogs.Confirm("Spray instalado", $"Copiado a materials/vgui/logos/{_lastSpray.Name}.vtf.\n\n¿Seleccionarlo también como tu spray (cl_logofile en autoexec.cfg)?"))
        {
            gs.Config.ApplyBlock("spray", lines);
            DescribeBlocks();
        }
    });

    public ObservableCollection<InstalledSpray> InstalledSprays { get; } = [];

    [ObservableProperty]
    private InstalledSpray? _selectedInstalledSpray;

    private void RefreshSprays()
    {
        var installed = Context.GameServices?.Sprays.ListInstalled() ?? [];
        void Apply()
        {
            InstalledSprays.Clear();
            foreach (var s in installed)
            {
                InstalledSprays.Add(s);
            }
        }

        if (System.Windows.Application.Current?.Dispatcher is { } d && !d.CheckAccess())
        {
            d.Invoke(Apply);
        }
        else
        {
            Apply();
        }
    }

    [RelayCommand]
    private Task RemoveSpray() => RunAsync("Quitando spray", () =>
    {
        if (SelectedInstalledSpray is not { } spray)
        {
            Dialogs.Info("Sprays", "Selecciona un spray instalado de la lista.");
            return;
        }

        if (!Dialogs.Confirm("Quitar spray", $"¿Mover el spray «{spray.Name}» a la papelera de ModLoader? Podrás recuperarlo desde la página Juego.", danger: true))
        {
            return;
        }

        var gs = Context.RequireGame();
        gs.Sprays.Uninstall(spray.Name, userConfirmed: true);
        if (gs.Config.LoadAutoexec().GetBlock("spray") is { } block && block.Any(l => l.Contains($"/{spray.Name}.vtf", StringComparison.OrdinalIgnoreCase)))
        {
            gs.Config.RemoveBlock("spray");
        }

        RefreshSprays();
        DescribeBlocks();
    });
}
