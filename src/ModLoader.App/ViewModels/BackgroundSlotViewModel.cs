using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Backgrounds;
using ModLoader.Core;
using ModLoader.Sprays;

namespace ModLoader.App.ViewModels;

/// <summary>
/// One background in «Menú principal › Fondo»: the chosen picture, video or ready-made .bik, its adjustments and a preview
/// drawn with the same code that makes the final file (<see cref="BackgroundRenderer"/>).
/// </summary>
public sealed partial class BackgroundSlotViewModel : ObservableObject
{
    /// <summary>Width of the preview; the picture behind it is kept at most this wide, so dragging a slider stays smooth.</summary>
    public const int PreviewWidth = 768;

    private RgbaImage? _previewSource;
    private int _renderVersion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSource), nameof(IsPicture), nameof(CanEditFrame), nameof(CanDarkenAndBlur))]
    private string? _sourcePath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPicture), nameof(CanEditFrame), nameof(CanDarkenAndBlur))]
    private bool _isVideo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPicture), nameof(CanEditFrame), nameof(CanDarkenAndBlur))]
    private bool _isBink;

    [ObservableProperty]
    private BitmapSource? _preview;

    /// <summary>The game's own background of this place, to see what is being changed.</summary>
    [ObservableProperty]
    private BitmapSource? _original;

    [ObservableProperty]
    private string _info = string.Empty;

    [ObservableProperty]
    private double _zoom = 1;

    [ObservableProperty]
    private double _panX;

    [ObservableProperty]
    private double _panY;

    [ObservableProperty]
    private int _brightness;

    [ObservableProperty]
    private int _contrast;

    [ObservableProperty]
    private int _saturation;

    [ObservableProperty]
    private int _darken;

    [ObservableProperty]
    private int _blur;

    public int SourceWidth { get; private set; }
    public int SourceHeight { get; private set; }
    public double VideoSeconds { get; private set; }

    /// <summary>Position among the five backgrounds (0–4).</summary>
    public int Index { get; init; }

    public string Label => string.Create(CultureInfo.CurrentCulture, $"Fondo {Index + 1}");

    /// <summary>Start of the part of the video that becomes the background, in seconds.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrimText))]
    private double _trimStart;

    /// <summary>End of that part, in seconds.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrimText))]
    private double _trimEnd;

    /// <summary>The quality level chosen on the page (the same for every background).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrimText), nameof(MaxPartSeconds))]
    private VideoQuality _quality = VideoQuality.Balanced;

    [ObservableProperty]
    private IReadOnlyList<BitmapSource> _thumbnails = [];

    /// <summary>The longest part the chosen level takes.</summary>
    public double MaxPartSeconds => VideoQualityLevel.Of(Quality).MaxSeconds;

    /// <summary>«Del 0:20 al 0:35 · 15 s · unos 37 MB», updated while the handles move.</summary>
    public string TrimText
    {
        get
        {
            if (!IsVideo || VideoSeconds <= 0)
            {
                return string.Empty;
            }

            var plan = PlanVideo(crossfade: false);
            return string.Create(CultureInfo.CurrentCulture,
                $"Del {FormatDuration(plan.Start)} al {FormatDuration(plan.End)} · {plan.Seconds:0.#} s · unos {plan.EstimatedBytes / 1024d / 1024:0} MB");
        }
    }

    /// <summary>What RAD will be asked for: frame, colour, the chosen part and the page's quality level.</summary>
    public VideoPlan PlanVideo(bool crossfade) =>
        VideoPlan.For(SourceWidth, SourceHeight, VideoSeconds, Edits, TrimStart, TrimEnd, Quality, crossfade);

    partial void OnQualityChanged(VideoQuality value)
    {
        // A part longer than the new level allows is shortened from its start.
        if (IsVideo && TrimEnd - TrimStart > MaxPartSeconds)
        {
            TrimEnd = TrimStart + MaxPartSeconds;
        }
    }

    /// <summary>Moves one end of the part, keeping it at least 1 s long and within the level's longest part.</summary>
    public void SetTrim(double start, double end, bool movingStart)
    {
        if (!IsVideo)
        {
            return;
        }

        start = Math.Clamp(start, 0, Math.Max(0, VideoSeconds - VideoPlan.MinSeconds));
        end = Math.Clamp(end, Math.Min(VideoSeconds, start + VideoPlan.MinSeconds), VideoSeconds);
        if (end - start > MaxPartSeconds)
        {
            if (movingStart)
            {
                end = start + MaxPartSeconds;
            }
            else
            {
                start = end - MaxPartSeconds;
            }
        }

        TrimStart = start;
        TrimEnd = end;
    }

    public bool HasSource => SourcePath is not null;
    public bool IsPicture => HasSource && !IsVideo && !IsBink;

    /// <summary>Frame, light and colour: pictures and videos (a ready-made .bik is applied as it is).</summary>
    public bool CanEditFrame => HasSource && !IsBink;

    /// <summary>RAD has no left-side darkening or blur, so videos only get frame, brightness, saturation and positive contrast.</summary>
    public bool CanDarkenAndBlur => IsPicture;

    public BackgroundEdits Edits => new()
    {
        Zoom = Zoom,
        PanX = PanX,
        PanY = PanY,
        Brightness = Brightness,
        Contrast = Contrast,
        Saturation = Saturation,
        Darken = IsPicture ? Darken : 0,
        Blur = IsPicture ? Blur : 0,
    };

    public static bool IsSupportedImage(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp";

    public static bool IsReadyBink(string path) => string.Equals(Path.GetExtension(path), ".bik", StringComparison.OrdinalIgnoreCase);

    public static bool IsSupported(string path) => IsSupportedImage(path) || VideoProbe.IsVideo(path) || IsReadyBink(path);

    /// <summary>Opens a picture, video or .bik; throws a ModLoaderException with a readable message when it cannot.</summary>
    public async Task LoadAsync(string file, BackgroundEdits? edits = null, double? trimStart = null, double? trimEnd = null)
    {
        Thumbnails = [];
        if (IsReadyBink(file))
        {
            MenuBackgroundService.ValidateBink(file);
            SetSource(file, video: false, bink: true, width: 0, height: 0, seconds: 0, preview: null, edits: null);
            Info = $"{Path.GetFileName(file)} · ya viene listo para el juego: se pone tal cual";
            Preview = null;
            return;
        }

        if (VideoProbe.IsVideo(file))
        {
            var video = await VideoProbe.ProbeAsync(file, PreviewWidth);
            _ = VideoPlan.For(video.Width, video.Height, video.Seconds);
            SetSource(file, video: true, bink: false, video.Width, video.Height, video.Seconds, WicImageLoader.ToRgba(video.Frame), edits);
            // By default the first seconds that fit the quality level, never a part picked at random.
            var start = trimStart ?? 0;
            SetTrim(start, trimEnd ?? start + MaxPartSeconds, movingStart: true);
            Thumbnails = await VideoProbe.ThumbnailsAsync(file, video.Seconds, 10);
            return;
        }

        var image = await Task.Run(() => WicImageLoader.Load(file).Frames[0]);
        _ = StillPlan.For(image.Width, image.Height);
        var small = image.Width > PreviewWidth * 1.25
            ? ImageOps.Fit(image, (int)(PreviewWidth * 1.25), (int)Math.Round(image.Height * (PreviewWidth * 1.25) / image.Width), FitMode.Stretch)
            : image;
        SetSource(file, video: false, bink: false, image.Width, image.Height, 0, small, edits);
    }

    private void SetSource(string file, bool video, bool bink, int width, int height, double seconds, RgbaImage? preview, BackgroundEdits? edits)
    {
        _previewSource = preview;
        SourceWidth = width;
        SourceHeight = height;
        VideoSeconds = seconds;
        IsVideo = video;
        IsBink = bink;
        SourcePath = file;
        ApplyEdits(edits ?? BackgroundEdits.None);
        if (!bink)
        {
            var plan = StillPlan.For(width, height);
            var kind = video
                ? string.Create(CultureInfo.CurrentCulture, $"{FormatDuration(seconds)} · sin sonido")
                : "imagen";
            Info = string.Create(CultureInfo.CurrentCulture,
                $"{Path.GetFileName(file)} · {width}x{height} · {kind} · sale a {plan.OutputWidth}x{plan.OutputHeight}");
        }
    }

    /// <summary>The slot without a file.</summary>
    public void Clear()
    {
        _previewSource = null;
        SourcePath = null;
        IsVideo = IsBink = false;
        Preview = null;
        Info = string.Empty;
        Thumbnails = [];
        TrimStart = TrimEnd = 0;
        ApplyEdits(BackgroundEdits.None);
    }

    [RelayCommand]
    private void Reset() => ApplyEdits(BackgroundEdits.None);

    /// <summary>Moves the frame by a fraction of the preview (dragging the picture moves it with the pointer).</summary>
    public void PanBy(double dx, double dy)
    {
        if (!CanEditFrame || SourceWidth == 0)
        {
            return;
        }

        var plan = StillPlan.For(SourceWidth, SourceHeight, Edits);
        var spareX = SourceWidth - plan.CropWidth;
        var spareY = SourceHeight - plan.CropHeight;
        // Pan -1…1 covers the spare room; a drag of the whole preview moves the frame by its own width.
        if (spareX > 0)
        {
            PanX = Math.Clamp(PanX - (dx * plan.CropWidth * 2 / spareX), -1, 1);
        }

        if (spareY > 0)
        {
            PanY = Math.Clamp(PanY - (dy * plan.CropHeight * 2 / spareY), -1, 1);
        }
    }

    public void ZoomBy(double factor)
    {
        if (CanEditFrame)
        {
            Zoom = Math.Clamp(Zoom * factor, 1, BackgroundEdits.MaxZoom);
        }
    }

    private void ApplyEdits(BackgroundEdits e)
    {
        _suspendRender = true;
        Zoom = e.Zoom;
        PanX = e.PanX;
        PanY = e.PanY;
        Brightness = e.Brightness;
        Contrast = e.Contrast;
        Saturation = e.Saturation;
        Darken = e.Darken;
        Blur = e.Blur;
        _suspendRender = false;
        _ = RenderAsync();
    }

    private bool _suspendRender;

    partial void OnZoomChanged(double value) => _ = RenderAsync();
    partial void OnPanXChanged(double value) => _ = RenderAsync();
    partial void OnPanYChanged(double value) => _ = RenderAsync();
    partial void OnBrightnessChanged(int value) => _ = RenderAsync();
    partial void OnContrastChanged(int value) => _ = RenderAsync();
    partial void OnSaturationChanged(int value) => _ = RenderAsync();
    partial void OnDarkenChanged(int value) => _ = RenderAsync();
    partial void OnBlurChanged(int value) => _ = RenderAsync();

    /// <summary>Redraws the preview off the UI thread; only the newest request is shown.</summary>
    private async Task RenderAsync()
    {
        if (_suspendRender || _previewSource is not { } source || SourceWidth == 0)
        {
            return;
        }

        var version = ++_renderVersion;
        var edits = Edits;
        var plan = StillPlan.For(SourceWidth, SourceHeight);
        var height = (int)Math.Round(PreviewWidth * plan.OutputHeight / (double)plan.OutputWidth);
        var bitmap = await Task.Run(() =>
        {
            var img = BackgroundRenderer.Render(source, edits, PreviewWidth, height);
            var bmp = WicImageLoader.ToBitmap(img);
            bmp.Freeze();
            return bmp;
        });
        if (version == _renderVersion)
        {
            Preview = bitmap;
        }
    }

    private static string FormatDuration(double seconds) =>
        TimeSpan.FromSeconds(seconds).ToString(seconds >= 3600 ? @"h\:mm\:ss" : @"m\:ss", CultureInfo.InvariantCulture);
}
