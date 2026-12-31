using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services;
using ModLoader.Services.Editing;
using ModLoader.Services.Flashlight;
using ModLoader.Services.OwnMods;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>A row of «Capas», the one on top first.</summary>
public sealed record LayerRow(string Id, string Name, string Glyph, bool IsSelected, bool IsVisible, bool CanMoveUp, bool CanMoveDown);

/// <summary>What the tools need from their page.</summary>
/// <param name="StillNote">What is said when a GIF or a video is reduced to one of its frames.</param>
/// <param name="CanEdit">What is open can be changed.</param>
/// <param name="Downloading">The model of «Quitar fondo» is on its way: the window shows «Cancelar».</param>
/// <param name="Run">The page's way of working: its message, its bar and its errors.</param>
public sealed record LayerHost(ModLoaderContext Context, IDialogService Dialogs, string Noun, string StillNote, Func<bool> CanEdit, Func<string, Func<Task>, Task> Run, Action<string> Say, Action<bool> Downloading);

/// <summary>
/// The canvas with layers of «Linterna» and «Steam»: its handles, its list and what can be done with the selected one. What each
/// tool does is in <see cref="LayerEditor"/>.
/// </summary>
public sealed partial class LayerTools : ObservableObject
{
    private readonly LayerEditor _editor;
    private readonly LayerHost _host;

    /// <summary>The controls are being moved by what was undone or opened: they do not write back.</summary>
    private bool _isShowing;

    public LayerTools(LayerEditor editor, LayerHost page)
    {
        ArgumentNullException.ThrowIfNull(editor);
        (_editor, _host) = (editor, page);
        Adjustments =
        [
            new Dial(Lang.T("Brillo"), -100, 100, string.Empty, v => _editor.Edit(e => e with { Brightness = v }, "brightness")),
            new Dial(Lang.T("Contraste"), -100, 100, string.Empty, v => _editor.Edit(e => e with { Contrast = v }, "contrast")),
            new Dial(Lang.T("Color"), -100, 100, string.Empty, v => _editor.Edit(e => e with { Saturation = v }, "saturation")),
            new Dial(Lang.T("Luz"), -100, 100, string.Empty, v => _editor.Edit(e => e with { Exposure = v }, "exposure")),
            new Dial(Lang.T("Nitidez"), 0, 100, string.Empty, v => _editor.Edit(e => e with { Sharpness = v }, "sharpness")),
        ];
        StampColor = new ColorChoice(0xFFFFFF, Swatch.Black, () =>
        {
            if (!_isShowing)
            {
                Restamp(StampColor!.Rgb, null);
            }
        });
        _editor.Changed += (_, _) => Refresh();
        Refresh();
    }

    /// <summary>Longest side kept of a picture.</summary>
    public int MostSide { get; init; } = PictureFiles.MaxEdge;

    /// <summary>Height of the letters as they are drawn, before they are placed.</summary>
    public double TextSize { get; init; } = TextStamp.UsualSize;

    /// <summary>Drawings ready to put; without them there is no «Formas».</summary>
    public IReadOnlyList<QuickTouch> Shapes { get; init; } = [];

    public bool HasShapes => Shapes.Count > 0;

    /// <summary>The canvas has edges to fill: «Rellenar», «Entera» and «Estirar» instead of «Centrar».</summary>
    public bool HasFits { get; init; }

    public bool HasNoFits => !HasFits;

    /// <summary>Says when a picture is tiny; a page that measures it by its place says it better.</summary>
    public bool WarnsTiny { get; init; } = true;

    /// <summary>Takes the logo off the corner; null where there is none.</summary>
    public Action? DropMark { get; init; }

    /// <summary>The logo is on the canvas now, painted by the page: its «✕» goes over it.</summary>
    [ObservableProperty]
    private bool _hasMark;

    public double MarkLeft => Watermark.Place(BoardWidth, LayerEditor.CanvasSize).X;
    public double MarkTop => Watermark.Place(BoardWidth, LayerEditor.CanvasSize).Y;
    public double MarkSide => Watermark.Place(BoardWidth, LayerEditor.CanvasSize).Side;

    [RelayCommand]
    private void TakeMarkOff() => DropMark?.Invoke();

    public double BoardWidth => _editor.CanvasWidth;

    /// <summary>With a little more on each side, so the handles on its edge can be caught.</summary>
    public double FrameWidth => BoardWidth + 16;

    /// <summary>What is on the canvas, painted by the page.</summary>
    [ObservableProperty]
    private BitmapSource? _picture;

    public IReadOnlyList<Dial> Adjustments { get; }

    /// <summary>Of the text or the shape that is selected.</summary>
    public ColorChoice StampColor { get; }

    public ObservableCollection<LayerRow> Layers { get; } = [];

    public bool CanEdit => _host.CanEdit();
    public bool HasLayers => _editor.State.Layers.Count > 0;
    public bool HasNoLayers => !HasLayers;
    public bool ShowsLayers => CanEdit && HasLayers;
    public bool HasSelection => _editor.Selected is not null;
    public bool IsPictureSelected => _editor.Selected?.Design is { Text: null, Shape: null };
    public bool IsStampSelected => _editor.Selected?.Design is { Text: not null } or { Shape: not null };
    public bool IsTextSelected => _editor.Selected?.Design.Text is not null;
    public bool ShowHandles => CanEdit && _editor.Selected is { Design.Visible: true };
    public bool ShowGuideX => _editor.GuideX is not null;
    public bool ShowGuideY => _editor.GuideY is not null;
    public double GuideX => _editor.GuideX ?? 0;
    public double GuideY => _editor.GuideY ?? 0;
    public double SelLeft => _editor.SelectedBox?.X ?? 0;
    public double SelTop => _editor.SelectedBox?.Y ?? 0;
    public double SelWidth => _editor.SelectedBox?.Width ?? 0;
    public double SelHeight => _editor.SelectedBox?.Height ?? 0;
    public double SelRight => _editor.SelectedBox?.Right ?? 0;
    public double SelBottom => _editor.SelectedBox?.Bottom ?? 0;
    public double SelMiddleX => SelLeft + (SelWidth / 2);
    public double SelMiddleY => SelTop + (SelHeight / 2);

    [ObservableProperty]
    private bool _isGesturing;

    /// <summary>«Recortar»: the handles cut.</summary>
    public bool IsCutting
    {
        get => _editor.IsCutting;
        set
        {
            _editor.IsCutting = value && IsPictureSelected;
            OnPropertyChanged();
        }
    }

    /// <summary>Shows what the editor has; also when the page opens something that cannot be changed.</summary>
    public void Refresh()
    {
        _isShowing = true;
        try
        {
            if (_editor.Selected is { } layer)
            {
                var e = layer.Design.Edits;
                int[] values = [e.Brightness, e.Contrast, e.Saturation, e.Exposure, e.Sharpness];
                for (var i = 0; i < values.Length; i++)
                {
                    Adjustments[i].Show(values[i]);
                }

                StampColor.Rgb = layer.Design.Color;
                if (layer.Design.Text is { } text && StampText.Trim() != text)
                {
                    StampText = text;
                }
            }
        }
        finally
        {
            _isShowing = false;
        }

        if (!IsGesturing)
        {
            ShowLayers();
        }

        OnPropertyChanged(string.Empty); // every place and every switch depends on the same state
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
    }

    private void ShowLayers()
    {
        var layers = _editor.State.Layers;
        var rows = layers.Select((l, i) => new LayerRow(l.Id,
            l.Design.Text is { } text ? Lang.F($"«{text}»") : l.Design.Shape is { } shape ? ShapeName(shape) : Lang.T("Imagen"),
            l.Design.Text is not null ? "\uE8D2" : l.Design.Shape is not null ? "\uE734" : "\uE8B9",
            l.Id == _editor.State.SelectedId, l.Design.Visible, i < layers.Count - 1, i > 0)).Reverse().ToList();
        if (!rows.SequenceEqual(Layers))
        {
            Layers.Clear();
            rows.ForEach(Layers.Add);
        }
    }

    private static string ShapeName(LightShape shape) => shape switch
    {
        LightShape.Heart => Lang.T("Corazón"),
        LightShape.Star => Lang.T("Estrella"),
        LightShape.Bolt => Lang.T("Rayo"),
        _ => Lang.T("Luna"),
    };

    // ---------- Pictures ----------

    [RelayCommand]
    private Task PickImage() => _host.Dialogs.OpenFile(PictureFiles.Filter) is { } file ? LoadFile(file) : Task.CompletedTask;

    /// <summary>«Cambiar»: another picture in the place of the selected one.</summary>
    [RelayCommand]
    private Task ChangeImage() => _host.Dialogs.OpenFile(PictureFiles.Filter) is { } file ? LoadAsync(file, _editor.State.SelectedId) : Task.CompletedTask;

    [RelayCommand]
    private Task LoadFile(string file) => LoadAsync(file, null);

    private Task LoadAsync(string file, string? instead) => !CanEdit ? Task.CompletedTask : _host.Run("Cargando la imagen", async () =>
    {
        if (!PictureFiles.IsSupported(file))
        {
            throw new ModLoaderException(ErrorCode.Unsupported, "Ese archivo no sirve. Usa PNG, JPG, GIF, BMP o WEBP.");
        }

        var frames = (VideoFrameLoader.IsVideo(file) ? await VideoFrameLoader.LoadAsync(file, 2, 5, Math.Max(1024, MostSide / 2)) : await Task.Run(() => PictureFiles.Decode(file, 24, MostSide))).Frames;
        Put(frames[frames.Count / 2], instead);
        if (frames.Count > 1)
        {
            _host.Say(_host.StillNote);
        }
    });

    private void Put(RgbaImage picture, string? instead = null)
    {
        if (instead is not null)
        {
            _editor.ChangePicture(instead, picture);
        }
        else
        {
            _editor.AddPicture(picture);
        }

        if (WarnsTiny && Math.Max(picture.Width, picture.Height) < 128)
        {
            _host.Say(Lang.F($"Tu imagen es muy pequeña ({picture.Width} × {picture.Height}): puede verse borrosa."));
        }
    }

    [RelayCommand]
    private void Paste()
    {
        if (!CanEdit)
        {
            return;
        }

        try
        {
            if (Clipboard.ContainsFileDropList() && Clipboard.GetFileDropList().Cast<string>().FirstOrDefault(PictureFiles.IsSupported) is { } file)
            {
                _ = LoadFile(file);
                return;
            }

            if (PictureFiles.FromClipboard() is { } image)
            {
                Put(PictureFiles.LimitSize([image], MostSide)[0]);
                return;
            }
        }
        catch (Exception ex) when (ex is ModLoaderException or FormatException or NotSupportedException or ArgumentException)
        {
            _host.Context.Log.Error(_host.Noun, "Pegar imagen", ex);
            _host.Dialogs.ShowError(Lang.T("Pegar imagen"), ex is ModLoaderException ? Lang.Show(ex.Message) : Lang.F($"No se pudo pegar la imagen ({ex.Message})."));
            return;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException or InvalidOperationException)
        {
            // The clipboard is busy with another program: nothing to paste this time.
        }

        _host.Say(Lang.T("No has copiado ninguna imagen."));
    }

    [RelayCommand]
    private Task RemoveBackground() => _host.Run("Quitando el fondo", async () =>
    {
        if (_editor.Selected is not { } layer)
        {
            return;
        }

        var segmenter = await SubjectModel.EnsureAsync(_host.Context.Paths, _host.Dialogs, _host.Say, _host.Downloading);
        var clean = await Task.Run(() => BackgroundRemover.Remove([layer.Source], segmenter is null ? null : segmenter.Mask)[0]);
        var left = await Task.Run(() => Enumerable.Range(0, clean.Width * clean.Height).Count(i => clean.Pixels[(i * 4) + 3] > 32) / (double)(clean.Width * clean.Height));
        if (left < 0.005)
        {
            _host.Say(Lang.T("No pudimos quitar el fondo sin dañar la imagen. Prueba con una de fondo liso."));
            return;
        }

        _editor.ReplaceSource(layer.Id, clean);
        _host.Say(Lang.T("Fondo quitado. «Deshacer» lo devuelve."));
    });

    // ---------- Tools ----------

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => _editor.Undo();

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => _editor.Redo();

    private bool CanUndo => CanEdit && _editor.CanUndo;
    private bool CanRedo => CanEdit && _editor.CanRedo;

    [RelayCommand]
    private void Rotate() => _editor.Edit(e => e.RotatedRight());

    [RelayCommand]
    private void Mirror() => _editor.Edit(e => e.Mirrored());

    [RelayCommand]
    private void Fit() => _editor.Fit();

    /// <summary>«Rellenar», «Entera» or «Estirar».</summary>
    [RelayCommand]
    private void FitTo(FitMode mode) => _editor.Fit(mode);

    [RelayCommand]
    private void ResetAdjustments() => _editor.Edit(e => e.WithoutColor());

    /// <summary>The words of the selected text; they are drawn as they are written.</summary>
    [ObservableProperty]
    private string _stampText = string.Empty;

    partial void OnStampTextChanged(string value)
    {
        if (!_isShowing && value.Trim() is { Length: > 0 } text)
        {
            Restamp(null, text);
        }
    }

    [RelayCommand]
    private void AddText() => _editor.AddStamp(new DesignLayer { Text = "EITOX" }, TextStamp.Render("EITOX", size: TextSize));

    /// <summary>Draws the selected text or shape again, with another colour or other words.</summary>
    private void Restamp(int? color, string? text)
    {
        if (_editor.Selected?.Design is not { } design)
        {
            return;
        }

        design = design with { Color = color ?? design.Color, Text = design.Text is null ? null : text ?? design.Text };
        if (design.Shape is { } shape)
        {
            _editor.ChangeStamp(design, LightShapes.Draw(shape, design.Color), "stamp");
        }
        else if (design.Text is { } words)
        {
            _editor.ChangeStamp(design, TextStamp.Render(words, Swatch.Hex(design.Color), TextSize), "stamp");
        }
    }

    [RelayCommand]
    private void SelectLayer(LayerRow row) => _editor.Select(row.Id);

    [RelayCommand]
    private void ToggleLayer(LayerRow row) => _editor.ToggleVisible(row.Id);

    [RelayCommand]
    private void LayerUp(LayerRow row) => _editor.MoveLayer(row.Id, up: true);

    [RelayCommand]
    private void LayerDown(LayerRow row) => _editor.MoveLayer(row.Id, up: false);

    [RelayCommand]
    private void DeleteLayer(LayerRow? row)
    {
        if (CanEdit && (row?.Id ?? _editor.State.SelectedId) is { } id)
        {
            _editor.Remove(id);
        }
    }

    // ---------- The canvas, from the view ----------

    public bool SelectAt(Point at) => CanEdit && _editor.SelectAt(at.X, at.Y);

    public void BeginGesture()
    {
        IsGesturing = CanEdit && HasSelection;
        _editor.BeginGesture();
    }

    public void MoveBy(double dx, double dy, bool snap) => _editor.MoveBy(dx, dy, snap);

    public void Resize(CanvasHandle handle, Point at, bool snap) => _editor.Resize(handle, at.X, at.Y, snap);

    public void EndGesture()
    {
        IsGesturing = false;
        _editor.EndGesture();
    }

    public void ZoomAt(Point at, double factor)
    {
        if (CanEdit)
        {
            _editor.ZoomAt(at.X, at.Y, factor);
        }
    }

    /// <summary>The arrows: a pixel at a time, ten with Shift.</summary>
    public void Nudge(double dx, double dy)
    {
        if (CanEdit && HasSelection && !IsCutting)
        {
            _editor.BeginGesture();
            _editor.MoveBy(dx, dy, snap: false);
            _editor.EndGesture();
        }
    }
}

/// <summary>The pictures of a design on their way from and to its folder.</summary>
public static class DesignPictures
{
    /// <summary>Null when the file is gone or damaged: the design is opened without it.</summary>
    public static RgbaImage? Read<T>(DesignStore<T> store, T design, string? file, IOperationLog log)
        where T : OwnDesign
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(log);
        try
        {
            return file is not null && store.Read(design, file) is { } png ? PictureFiles.FromPng(png) : null;
        }
        catch (ModLoaderException ex)
        {
            log.Warn("editor", $"{design.Name}: {ex.Message}");
            return null;
        }
    }

    /// <summary>A saved layer ready for the editor; null when its picture is missing. In the interface: it draws texts.</summary>
    public static EditorLayer? Ready(DesignLayer layer, RgbaImage? stored, double textSize = TextStamp.UsualSize)
    {
        ArgumentNullException.ThrowIfNull(layer);
        var source = layer.Text is { } text ? TextStamp.Render(text, Swatch.Hex(layer.Color), textSize) : layer.Shape is { } shape ? LightShapes.Draw(shape, layer.Color) : stored;
        return source is null ? null : new EditorLayer(Guid.NewGuid().ToString("N"), source, layer.Edits.Apply(source), layer);
    }

    /// <summary>As files, those that are not in the folder yet.</summary>
    public static Dictionary<string, byte[]> New(IEnumerable<(string? File, RgbaImage? Picture)> pictures, IReadOnlySet<string> stored) =>
        pictures.Where(p => p is { File: not null, Picture: not null } && !stored.Contains(p.File)).DistinctBy(p => p.File).ToDictionary(p => p.File!, p => PictureFiles.ToPng(p.Picture!));
}
