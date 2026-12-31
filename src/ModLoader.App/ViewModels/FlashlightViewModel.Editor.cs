using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services.Editing;
using ModLoader.Services.Flashlight;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>The canvas of «Linterna» and its tools. What each one does is in <see cref="FlashlightEditor"/>.</summary>
public sealed partial class FlashlightViewModel
{
    private const int WallWidth = 232, WallHeight = 232;

    private readonly FlashlightEditor _editor = new();

    /// <summary>The controls are being moved by what was undone or opened: they do not write back.</summary>
    private bool _isShowing;

    /// <summary>The canvas and what is done on it.</summary>
    public LayerTools Tools { get; private set; } = null!;

    /// <summary>The model of «Quitar fondo» is being downloaded: the window shows «Cancelar».</summary>
    [ObservableProperty]
    private bool _isDownloadingModel;

    [RelayCommand]
    private static void CancelModelDownload() => SubjectModel.CancelDownload();

    private void SetUpEditor()
    {
        Dials =
        [
            _size = new Dial(Lang.T("Tamaño"), 30, FlashlightPainter.MostSize, " %", v => _editor.SetLook(l => l with { Size = v }, "size")),
            _brightness = new Dial(Lang.T("Brillo"), -100, 100, string.Empty, v => _editor.SetLook(l => l with { Brightness = v }, "brightness")),
            _softness = new Dial(Lang.T("Orilla suave"), 0, 100, " %", v => _editor.SetLook(l => l with { Softness = v }, "softness")),
        ];
        LightLevel = new Dial(Lang.T("Fuerza de la luz"), 5, 100, " %", v => _editor.SetLook(l => l with { LightLevel = v }, "level"));
        Lights = Options(l => l.Light, (l, v) => l with { Light = v },
            (LightKind.None, Lang.T("Sin luz"), Lang.T("Solo alumbra tu imagen")), (LightKind.Smooth, Lang.T("Luz redonda"), Lang.T("Una luz lisa detrás de tu imagen")), (LightKind.Picture, Lang.T("La del juego"), Lang.T("La luz original, detrás de tu imagen")));
        Rings = Options(l => l.Ring, (l, v) => l with { Ring = v },
            (RingKind.None, Lang.T("Sin aro"), string.Empty), (RingKind.Rainbow, Lang.T("Arcoíris"), string.Empty), (RingKind.Color, Lang.T("Un color"), string.Empty));
        LightColor = new ColorChoice(0xFFFFFF, Swatch.Black, () => FromPalette(LightColor!, c => _editor.SetLook(l => l with { LightColor = c }, "light-color")));
        RingColor = new ColorChoice(new FlashlightLook().RingColor, Swatch.Black, () => FromPalette(RingColor!, c => _editor.SetLook(l => l with { RingColor = c }, "ring-color")));
        Shapes =
        [
            .. new[] { (LightShape.Heart, Lang.T("Corazón"), 0xFF4D6D), (LightShape.Star, Lang.T("Estrella"), 0xFFD65A), (LightShape.Bolt, Lang.T("Rayo"), 0xFFE14D), (LightShape.Moon, Lang.T("Luna"), 0xBFD9FF) }
                .Select(s => new QuickTouch(s.Item2, Lang.T("Ponla en tu linterna"), WicImageLoader.ToBitmap(LightShapes.Draw(s.Item1, s.Item3, 48)),
                    () => _editor.AddStamp(new DesignLayer { Shape = s.Item1, Color = s.Item3 }, LightShapes.Draw(s.Item1, s.Item3)))),
        ];
        Tools = new LayerTools(_editor, new LayerHost(Context, Dialogs, "linterna", Lang.T("La linterna no se mueve: usamos un cuadro de tu animación."), () => IsEditing, RunAsync, text => Status = text, d => IsDownloadingModel = d)) { Shapes = Shapes };
        Touches =
        [
            Touch(Lang.T("Más grande"), Lang.T("Abre más"), l => l with { Size = Math.Min(FlashlightPainter.MostSize, l.Size + 25) }),
            Touch(Lang.T("Más brillante"), Lang.T("Alumbra más"), l => l with { Brightness = Math.Min(100, l.Brightness + 35) }),
            Touch(Lang.T("Más oscura"), Lang.T("Alumbra menos"), l => l with { Brightness = Math.Max(-100, l.Brightness - 35) }),
            Touch(Lang.T("Más suave"), Lang.T("Se desvanece hacia la orilla"), l => l with { Softness = Math.Min(100, l.Softness + 35) }),
            Touch(Lang.T("Cálida"), Lang.T("Como un foco antiguo"), l => l with { LightColor = 0xFFD9A0 }),
            Touch(Lang.T("Fría"), Lang.T("Blanca azulada"), l => l with { LightColor = 0xBFDDFF }),
        ];
        _editor.Changed += (_, _) => Show();
        Show();
    }

    private QuickTouch Touch(string name, string hint, Func<FlashlightLook, FlashlightLook> change) => new(name, hint, null, () => _editor.SetLook(change));

    private List<EasyOption> Options<T>(Func<FlashlightLook, T> read, Func<FlashlightLook, T, FlashlightLook> write, params (T Value, string Label, string Detail)[] options) =>
        [.. options.Select(o => new EasyOption(o.Label, o.Detail, () => EqualityComparer<T>.Default.Equals(read(_editor.State.Look), o.Value), () => ChooseLook(l => write(l, o.Value))))];

    private void ChooseLook(Func<FlashlightLook, FlashlightLook> change)
    {
        // «La del juego» needs its picture the first time.
        if (change(_editor.State.Look).Light is LightKind.Picture && _editor.State.LightPicture is null)
        {
            if (_gamePicture is { } game)
            {
                _editor.SetLightPicture(FlashlightPainter.Upright(game));
            }
            else
            {
                Status = Lang.T("No pudimos leer la linterna de tu juego.");
            }

            return;
        }

        _editor.SetLook(change);
    }

    private void FromPalette(ColorChoice choice, Action<int> change)
    {
        if (!_isShowing)
        {
            change(choice.Rgb);
        }
    }

    // ---------- What the controls show ----------

    private Dial _size = null!, _brightness = null!, _softness = null!;

    public IReadOnlyList<Dial> Dials { get; private set; } = [];
    public Dial LightLevel { get; private set; } = null!;
    public IReadOnlyList<EasyOption> Lights { get; private set; } = [];
    public IReadOnlyList<EasyOption> Rings { get; private set; } = [];
    public ColorChoice LightColor { get; private set; } = null!;
    public ColorChoice RingColor { get; private set; } = null!;

    public IReadOnlyList<QuickTouch> Shapes { get; private set; } = [];

    /// <summary>For a light without pictures: what one would ask of the game's own.</summary>
    public IReadOnlyList<QuickTouch> Touches { get; private set; } = [];

    public bool HasRingColor => _editor.State.Look.Ring is RingKind.Color;
    public bool HasLight => _editor.State.Look.Light is not LightKind.None;
    public bool HasSmoothLight => _editor.State.Look.Light is LightKind.Smooth;

    /// <summary>Nothing done yet: ways to start, over the canvas.</summary>
    public bool ShowStart => IsEditing && !Tools.HasLayers && _design is null && !_editor.IsDirty && _editor.State.Look.Light is LightKind.Smooth;

    /// <summary>What can be added, beside the canvas; before there is something, over it.</summary>
    public bool ShowRail => IsEditing && !ShowStart;

    private void Show()
    {
        _isShowing = true;
        try
        {
            var look = _editor.State.Look;
            _size.Show(look.Size);
            _brightness.Show(look.Brightness);
            _softness.Show(look.Softness);
            LightLevel.Show(look.LightLevel);
            LightColor.Rgb = look.LightColor;
            RingColor.Rgb = look.RingColor;
            foreach (var option in Lights.Concat(Rings))
            {
                option.Refresh();
            }
        }
        finally
        {
            _isShowing = false;
        }

        OnPropertyChanged(string.Empty); // every place and every switch depends on the same state
        Repaint();
    }

    // ---------- How it is seen ----------

    [ObservableProperty]
    private BitmapSource? _wall;

    /// <summary>«Ver la del juego»: to compare.</summary>
    [ObservableProperty]
    private bool _isComparing;

    /// <summary>What the player should know of how it looks, at most one thing.</summary>
    [ObservableProperty]
    private string? _lightNote;

    private int _wanted, _painted;
    private bool _isPainting;

    partial void OnIsComparingChanged(bool value) => Repaint();

    /// <summary>Paints outside the interface; what changes meanwhile is painted once, at the end.</summary>
    private async void Repaint()
    {
        _wanted++;
        if (_isPainting)
        {
            return;
        }

        _isPainting = true;
        try
        {
            while (_painted != _wanted)
            {
                var version = _wanted;
                var (state, own, locked) = (_editor.State, _gameLight, Locked?.Picture);
                var game = IsComparing && CanCompare ? _gamePicture : null;
                var (canvas, wall, painted) = await Task.Run(() =>
                {
                    var result = FlashlightEditor.Paint(state, (int)FlashlightEditor.CanvasSize, own);
                    var image = locked ?? result.Image;
                    return (WicImageLoader.ToBitmap(image), WicImageLoader.ToBitmap(FlashlightPainter.OnWall(game ?? image, WallWidth, WallHeight)), result);
                });
                _painted = version;
                Tools.Picture = canvas;
                Wall = wall;
                LightNote = locked is not null ? null
                    : painted.IsAlmostDark ? Lang.T("Casi no alumbra: súbele el brillo o la luz de atrás. En la linterna, el negro no se ve.")
                    : null;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OutOfMemoryException)
        {
            Context.Log.Error("linterna", "Pintar la linterna", ex);
        }
        finally
        {
            _isPainting = false;
        }
    }
}
