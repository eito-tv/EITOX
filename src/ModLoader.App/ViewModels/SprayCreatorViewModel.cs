using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Core;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>A spray of «Mis Sprays» (<c>left4dead2\sprays</c>); the thumbnail and details are read in the background.</summary>
public sealed partial class SprayEntry(SprayFile file) : ObservableObject
{
    public SprayFile File { get; } = file;
    public string FileName => File.Name + ".vtf";
    public bool IsOverLimit => File.Bytes > SprayBuilder.GameLimitBytes;

    [ObservableProperty]
    private string _details = "Leyendo…";

    [ObservableProperty]
    private BitmapSource? _thumbnail;
}

/// <summary>
/// «Creador de Sprays»: an image or GIF is laid out on a 256×256 canvas (drag to move, corners or wheel to scale),
/// optionally without its background or transparent margins, and converted to VTF with the size and format chosen
/// automatically (DXT1 opaque / DXT5 with transparency, never above 512 KB). The result is rebuilt shortly after every change
/// so the status line always shows the real file. Installing and removing go through <see cref="SprayInstaller"/>.
/// </summary>
public sealed partial class SprayCreatorViewModel : PageViewModel
{
    public const double CanvasSize = SprayBuilder.CanvasSize;
    public const string ImageFilter = "Imágenes|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp;*.tif;*.tiff";

    /// <summary>Larger sources are scaled down on load: the canvas never needs more (even zoomed 4×) and editing stays fast.</summary>
    private const int MaxSourceEdge = 1024;

    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff"];

    private readonly DispatcherTimer _player = new();
    private readonly Dictionary<string, (DateTime Stamp, BitmapSource? Thumb, string Details)> _thumbs = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<RgbaImage> _original = [];
    private IReadOnlyList<RgbaImage> _working = [];
    private IReadOnlyList<BitmapSource> _bitmaps = [];
    private int _frame;
    private Rect _gestureStart;
    private int _buildVersion;

    public SprayCreatorViewModel(AppState state)
        : base(state)
    {
        _player.Tick += (_, _) =>
        {
            if (_bitmaps.Count > 1)
            {
                _frame = (_frame + 1) % _bitmaps.Count;
                CanvasImage = _bitmaps[_frame];
            }
        };
    }

    public override string Title => "Sprays";
    public override string Glyph => "";

    public ObservableCollection<SprayEntry> Library { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FileHint))]
    private string _sprayName = string.Empty;

    [ObservableProperty]
    private bool _hasImage;

    /// <summary>A GIF with more than one frame: only then the FPS slider is shown.</summary>
    [ObservableProperty]
    private bool _isAnimated;

    [ObservableProperty]
    private int _fps = 10;

    [ObservableProperty]
    private BitmapSource? _canvasImage;

    // Image rectangle in canvas pixels (0–256); it may stick out of the canvas, the overflow is cut.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ImageRight))]
    private double _imageLeft;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ImageBottom))]
    private double _imageTop;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ImageRight))]
    private double _imageWidth;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ImageBottom))]
    private double _imageHeight;

    public double ImageRight => ImageLeft + ImageWidth;
    public double ImageBottom => ImageTop + ImageHeight;

    [ObservableProperty]
    private bool _autoTrim = true;

    [ObservableProperty]
    private bool _isBuilding;

    [ObservableProperty]
    private string _resultText = "Sin imagen";

    [ObservableProperty]
    private string _formatText = "Formato: automático (DXT1 o DXT5)";

    [ObservableProperty]
    private bool _isTransparent;

    [ObservableProperty]
    private bool _isOverLimit;

    [ObservableProperty]
    private string _resultHint = string.Empty;

    [ObservableProperty]
    private string _libraryCount = string.Empty;

    [ObservableProperty]
    private string _libraryHint = string.Empty;

    public string FileHint => $"Se guardará como {SprayBuilder.SanitizeName(SprayName)}.vtf";

    public static bool IsSupportedImage(string path) => ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public override Task OnShownAsync() => RefreshLibraryAsync();

    partial void OnSprayNameChanged(string value) => ScheduleBuild();

    partial void OnFpsChanged(int value)
    {
        _player.Interval = TimeSpan.FromSeconds(1.0 / Math.Clamp(value, 1, 60));
        ScheduleBuild();
    }

    partial void OnAutoTrimChanged(bool value)
    {
        if (value && HasImage)
        {
            Trim();
        }
    }

    // ---------- Loading ----------

    [RelayCommand]
    private Task PickImage()
    {
        var file = Dialogs.OpenFile(ImageFilter);
        return file is null ? Task.CompletedTask : LoadFile(file);
    }

    [RelayCommand]
    private Task LoadFile(string path) => RunAsync("Cargando imagen", async () =>
    {
        if (!IsSupportedImage(path))
        {
            throw new ModLoaderException(ErrorCode.Unsupported, "Ese archivo no es una imagen compatible (PNG, JPG, GIF, BMP o WEBP).");
        }

        var loaded = await Task.Run(() => Decode(path));
        _original = loaded.Frames;
        IsAnimated = loaded.Frames.Count > 1;
        if (loaded.FramesPerSecond is { } fps)
        {
            Fps = fps;
        }

        SprayName = SprayBuilder.SanitizeName(Path.GetFileNameWithoutExtension(path));
        var frames = AutoTrim ? ImageOps.TrimTransparent(_original) : _original;
        SetWorking(frames, fit: true);
    });

    private static LoadedImage Decode(string path)
    {
        LoadedImage loaded;
        try
        {
            loaded = WicImageLoader.Load(path);
        }
        catch (Exception ex) when (ex is NotSupportedException or FormatException or ArgumentException or InvalidOperationException)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, $"No se pudo leer la imagen: {ex.Message}");
        }

        var first = loaded.Frames[0];
        var edge = Math.Max(first.Width, first.Height);
        if (edge <= MaxSourceEdge)
        {
            return loaded;
        }

        var w = Math.Max(1, (int)Math.Round(first.Width * (double)MaxSourceEdge / edge));
        var h = Math.Max(1, (int)Math.Round(first.Height * (double)MaxSourceEdge / edge));
        return loaded with { Frames = [.. loaded.Frames.Select(f => ImageOps.Fit(f, w, h, FitMode.Stretch))] };
    }

    // ---------- Editing ----------

    [RelayCommand]
    private Task RemoveBackground() => RunAsync("Quitando el fondo", async () =>
    {
        if (!HasImage)
        {
            return;
        }

        if (BackgroundRemover.EstimateBackground(_working[0]) is null)
        {
            Status = "El borde ya es transparente: no hay fondo que quitar.";
            return;
        }

        var source = _working;
        var autoTrim = AutoTrim;
        var result = await Task.Run(() =>
        {
            var cleared = BackgroundRemover.Remove(source);
            return autoTrim ? ImageOps.TrimTransparent(cleared) : cleared;
        });
        SetWorking(result, fit: autoTrim);
        Status = "Fondo eliminado. «Restaurar» lo devuelve.";
    });

    [RelayCommand]
    private void Restore()
    {
        if (_original.Count > 0)
        {
            SetWorking(_original, fit: true);
        }
    }

    [RelayCommand]
    private void Trim()
    {
        if (!HasImage)
        {
            return;
        }

        var trimmed = ImageOps.TrimTransparent(_working);
        if (trimmed[0].Width == _working[0].Width && trimmed[0].Height == _working[0].Height)
        {
            Status = "No hay márgenes transparentes que recortar.";
            return;
        }

        SetWorking(trimmed, fit: true);
    }

    /// <summary>Centres the whole image on the canvas at the largest size that fits.</summary>
    [RelayCommand]
    private void FitToCanvas()
    {
        if (!HasImage)
        {
            return;
        }

        var w = _working[0].Width;
        var h = _working[0].Height;
        var s = Math.Min(CanvasSize / w, CanvasSize / h);
        SetRect((CanvasSize - (w * s)) / 2, (CanvasSize - (h * s)) / 2, w * s, h * s);
    }

    private void SetWorking(IReadOnlyList<RgbaImage> frames, bool fit)
    {
        var sameSize = _working.Count > 0 && _working[0].Width == frames[0].Width && _working[0].Height == frames[0].Height;
        _working = frames;
        _bitmaps = [.. frames.Select(WicImageLoader.ToBitmap)];
        _frame = 0;
        CanvasImage = _bitmaps[0];
        HasImage = true;
        if (fit || !sameSize)
        {
            FitToCanvas();
        }

        _player.Interval = TimeSpan.FromSeconds(1.0 / Math.Clamp(Fps, 1, 60));
        if (_bitmaps.Count > 1)
        {
            _player.Start();
        }
        else
        {
            _player.Stop();
        }

        ScheduleBuild();
    }

    // ---------- Canvas gestures (called by the view; coordinates in canvas pixels) ----------

    public void BeginGesture() => _gestureStart = new Rect(ImageLeft, ImageTop, ImageWidth, ImageHeight);

    /// <summary>Moves the image by the total drag since <see cref="BeginGesture"/>.</summary>
    public void MoveBy(double dx, double dy)
    {
        if (HasImage)
        {
            SetRect(_gestureStart.X + dx, _gestureStart.Y + dy, _gestureStart.Width, _gestureStart.Height);
        }
    }

    /// <summary>Scales from a corner (0 top-left, 1 top-right, 2 bottom-right, 3 bottom-left) keeping the aspect ratio; the opposite corner stays put.</summary>
    public void ResizeCorner(int corner, Point at)
    {
        if (!HasImage)
        {
            return;
        }

        var s = _gestureStart;
        var left = corner is 0 or 3;
        var top = corner is 0 or 1;
        var anchorX = left ? s.Right : s.Left;
        var anchorY = top ? s.Bottom : s.Top;
        var f = Math.Max(Math.Abs(at.X - anchorX) / s.Width, Math.Abs(at.Y - anchorY) / s.Height);
        f = ClampScale(s.Width, f);
        var w = s.Width * f;
        var h = s.Height * f;
        SetRect(left ? anchorX - w : anchorX, top ? anchorY - h : anchorY, w, h);
    }

    /// <summary>Mouse wheel: scales around the pointer.</summary>
    public void ZoomAt(Point at, double factor)
    {
        if (!HasImage)
        {
            return;
        }

        var f = ClampScale(ImageWidth, factor);
        SetRect(at.X - ((at.X - ImageLeft) * f), at.Y - ((at.Y - ImageTop) * f), ImageWidth * f, ImageHeight * f);
    }

    /// <summary>Keeps the image between 8 px and 8 canvases wide.</summary>
    private static double ClampScale(double width, double factor) => Math.Clamp(width * factor, 8, CanvasSize * 8) / width;

    private void SetRect(double left, double top, double width, double height)
    {
        ImageLeft = left;
        ImageTop = top;
        ImageWidth = width;
        ImageHeight = height;
        ScheduleBuild();
    }

    // ---------- Conversion ----------

    private sealed record BuildInput(IReadOnlyList<RgbaImage> Frames, Rect Placement, string Name, int Fps);

    private sealed record BuildOutput(SprayResult Spray, bool Empty);

    private BuildInput Capture() => new(_working, new Rect(ImageLeft, ImageTop, ImageWidth, ImageHeight), SprayName, Fps);

    private static BuildOutput Build(BuildInput input)
    {
        var size = (int)CanvasSize;
        var sx = input.Placement.Width / input.Frames[0].Width;
        var sy = input.Placement.Height / input.Frames[0].Height;
        var canvas = input.Frames.Select(f => ImageOps.Place(f, size, size, sx, sy, input.Placement.X, input.Placement.Y)).ToList();
        var empty = canvas.All(f => ImageOps.VisibleBounds(f) is null);
        return new BuildOutput(SprayBuilder.BuildForGame(input.Name, canvas, input.Fps), empty);
    }

    /// <summary>Rebuilds the VTF a moment after the last change (drags fire many changes) and shows its real size and format.</summary>
    private void ScheduleBuild()
    {
        if (!HasImage)
        {
            return;
        }

        _ = BuildPreviewAsync(++_buildVersion);
    }

    /// <summary>Any change made meanwhile bumps <see cref="_buildVersion"/>, and this build then gives way to the newer one.</summary>
    private async Task BuildPreviewAsync(int version)
    {
        IsBuilding = true;
        try
        {
            await Task.Delay(300);
            if (version != _buildVersion)
            {
                return;
            }

            var input = Capture();
            var output = await Task.Run(() => Build(input));
            if (version == _buildVersion)
            {
                ShowResult(output);
            }
        }
        catch (ModLoaderException ex)
        {
            ResultText = ex.Message;
        }
        finally
        {
            if (version == _buildVersion)
            {
                IsBuilding = false;
            }
        }
    }

    private void ShowResult(BuildOutput output)
    {
        var spray = output.Spray;
        var info = spray.Info;
        ResultText = string.Format(CultureInfo.CurrentCulture, "{0}×{1} · {2} · {3:0.0} KB{4}",
            info.Width, info.Height, FormatName(info.Format), spray.Vtf.Length / 1024d, info.Frames > 1 ? $" · {info.Frames} fotogramas" : string.Empty);
        IsTransparent = info.Format == VtfFormat.Dxt5;
        FormatText = IsTransparent ? "Formato detectado: DXT5 (con transparencia)" : "Formato detectado: DXT1 (sin transparencia)";
        IsOverLimit = spray.Vtf.Length > SprayBuilder.GameLimitBytes;
        ResultHint = output.Empty ? "El lienzo está vacío: mueve la imagen dentro del cuadro."
            : IsOverLimit ? "Supera 512 KB: el juego no mostrará este spray."
            : string.Join(" ", spray.Warnings);
    }

    public static string FormatName(VtfFormat format) => (uint)format switch
    {
        0 => "RGBA8888",
        2 => "RGB888",
        3 => "BGR888",
        12 => "BGRA8888",
        13 => "DXT1",
        14 => "DXT3",
        15 => "DXT5",
        var n => $"formato {n}",
    };

    // ---------- Installing ----------

    [RelayCommand]
    private Task Install() => RunAsync("Instalando spray", async () =>
    {
        if (!HasImage)
        {
            Dialogs.Info("Sprays", "Primero arrastra una imagen o haz clic en el recuadro para elegirla.");
            return;
        }

        if (State.GameRunning)
        {
            Dialogs.Info("Sprays", "Cierra Left 4 Dead 2 para instalar sprays: el juego tiene abiertos sus archivos.");
            return;
        }

        var gs = Context.RequireGame();
        var input = Capture();
        var output = await Task.Run(() => Build(input));
        var spray = output.Spray;
        ShowResult(output);
        if (output.Empty)
        {
            Dialogs.ShowError("Sprays", "El lienzo está vacío: mueve la imagen dentro del cuadro antes de instalar.");
            return;
        }

        if (spray.Vtf.Length > SprayBuilder.GameLimitBytes)
        {
            Dialogs.ShowError("Sprays", "El spray supera 512 KB y el juego no lo mostraría.");
            return;
        }

        var replace = false;
        if (gs.Sprays.Exists(spray.Name))
        {
            if (!gs.Sprays.IsOwned(spray.Name))
            {
                Dialogs.ShowError("Sprays", $"Ya hay un spray «{spray.Name}» que no instaló EITOX. Cambia el nombre para no sobrescribirlo.");
                return;
            }

            if (!Dialogs.Confirm("Reemplazar spray", $"Ya instalaste un spray llamado «{spray.Name}». ¿Reemplazarlo por el nuevo? (Se guarda una copia antes.)"))
            {
                return;
            }

            replace = true;
        }

        var lines = await Task.Run(() => gs.Sprays.Install(spray, replaceOwn: replace));
        await RefreshLibraryAsync();
        Status = $"Spray «{spray.Name}» instalado.";
        if (Dialogs.Confirm("Spray instalado", $"«{spray.Name}» ya aparece en el menú de sprays del juego (Opciones → Multijugador).\n\n¿Usarlo también como tu spray ahora? (cl_logofile en autoexec.cfg)", confirmText: "Usar ahora"))
        {
            gs.Config.ApplyBlock("spray", lines);
        }
    });

    // ---------- Mis Sprays ----------

    [RelayCommand]
    private Task Delete(SprayEntry? entry) => RunAsync("Quitando spray", async () =>
    {
        if (entry is null)
        {
            return;
        }

        if (State.GameRunning)
        {
            Dialogs.Info("Sprays", "Cierra Left 4 Dead 2 para quitar sprays: el juego tiene abiertos sus archivos.");
            return;
        }

        if (!Dialogs.Confirm("Quitar spray",
            $"¿Mover «{entry.FileName}» a la papelera de EITOX?\n\nTambién se quitan sus archivos del menú de sprays del juego (materials/vgui/logos/custom y UI), si existen. Podrás recuperarlo todo desde la página Juego.",
            danger: true, confirmText: "Mover a la papelera"))
        {
            return;
        }

        var gs = Context.RequireGame();
        var name = entry.File.Name;
        var moved = await Task.Run(() => gs.Sprays.Remove(name, userConfirmed: true));
        if (gs.Config.LoadAutoexec().GetBlock("spray") is { } block && block.Any(l => l.Contains($"/{name}.vtf", StringComparison.OrdinalIgnoreCase)))
        {
            gs.Config.RemoveBlock("spray");
        }

        await RefreshLibraryAsync();
        Status = $"«{entry.FileName}» está en la papelera ({moved.Count} archivo(s)).";
    });

    [RelayCommand]
    private void OpenFolder()
    {
        if (Context.GameServices?.Sprays.SpraysDir is { } dir && Directory.Exists(dir))
        {
            System.Diagnostics.Process.Start("explorer.exe", dir)?.Dispose();
        }
    }

    private async Task RefreshLibraryAsync()
    {
        if (Context.GameServices is not { } gs)
        {
            Library.Clear();
            LibraryCount = string.Empty;
            LibraryHint = "No se ha encontrado Left 4 Dead 2.";
            return;
        }

        var files = await Task.Run(gs.Sprays.ListLibrary);
        Library.Clear();
        foreach (var f in files)
        {
            Library.Add(new SprayEntry(f));
        }

        LibraryCount = files.Count == 1 ? "1 archivo" : $"{files.Count} archivos";
        LibraryHint = files.Count == 0 ? "Aún no hay sprays en left4dead2\\sprays." : string.Empty;
        foreach (var entry in Library.ToList())
        {
            var (thumb, details) = await Task.Run(() => ReadThumbnail(entry.File));
            entry.Thumbnail = thumb;
            entry.Details = details;
        }
    }

    private (BitmapSource? Thumb, string Details) ReadThumbnail(SprayFile file)
    {
        var stamp = System.IO.File.GetLastWriteTimeUtc(file.Path);
        lock (_thumbs)
        {
            if (_thumbs.TryGetValue(file.Path, out var cached) && cached.Stamp == stamp)
            {
                return (cached.Thumb, cached.Details);
            }
        }

        BitmapSource? thumb = null;
        string details;
        try
        {
            var data = System.IO.File.ReadAllBytes(file.Path);
            var info = VtfFile.ReadInfo(data);
            details = string.Format(CultureInfo.CurrentCulture, "{0}×{1} · {2} · {3:0.0} KB{4}",
                info.Width, info.Height, FormatName(info.Format), file.Bytes / 1024d, info.Frames > 1 ? $" · {info.Frames} fotogramas" : string.Empty);
            try
            {
                thumb = WicImageLoader.ToBitmap(ImageOps.Fit(VtfFile.ReadFrames(data)[0], 48, 48, FitMode.Contain));
            }
            catch (ModLoaderException)
            {
                // Formats EITOX does not decode still list their details, with a placeholder icon.
            }
        }
        catch (Exception ex) when (ex is ModLoaderException or IOException or UnauthorizedAccessException)
        {
            details = "No se pudo leer el archivo";
        }

        lock (_thumbs)
        {
            _thumbs[file.Path] = (stamp, thumb, details);
        }

        return (thumb, details);
    }
}
