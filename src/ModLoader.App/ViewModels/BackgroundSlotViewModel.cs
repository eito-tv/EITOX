using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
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
/// drawn with the same code that makes the final file (<see cref="BackgroundRenderer"/>). Only a video is adjusted here; a
/// picture is made in <see cref="MenuArtViewModel"/> (the adjustments of one from before are still respected).
/// </summary>
public sealed partial class BackgroundSlotViewModel : ObservableObject
{
    /// <summary>Width of the preview; the picture behind it is kept at most this wide, so dragging a slider stays smooth.</summary>
    public const int PreviewWidth = 768;

    private RgbaImage? _previewSource;
    private int _renderVersion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSource), nameof(IsEmpty), nameof(IsKept), nameof(Caption), nameof(IsPicture), nameof(HasMark))]
    private string? _sourcePath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPicture), nameof(HasMark))]
    private bool _isVideo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPicture), nameof(HasMark))]
    private bool _isBink;

    [ObservableProperty]
    private BitmapSource? _preview;

    /// <summary>The game's own background of this place, to see what is being changed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Behind))]
    private BitmapSource? _original;

    /// <summary>What the menu already has from this square, put another day: the file it came from may no longer be there.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(IsKept), nameof(Caption), nameof(BehindTitle), nameof(InviteText))]
    private MenuBackgroundSource? _inMenu;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Behind))]
    private BitmapSource? _inMenuPicture;

    /// <summary>The menu has backgrounds of the player: the game's own is not seen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Caption), nameof(BehindTitle))]
    private bool _isOriginalOut;

    /// <summary>Nothing of the player's here, neither open nor in the menu.</summary>
    public bool IsEmpty => !HasSource && InMenu is null;

    /// <summary>In the menu and not open to be changed.</summary>
    public bool IsKept => !HasSource && InMenu is not null;

    /// <summary>What is seen while nothing is open here.</summary>
    public BitmapSource? Behind => InMenu is null ? Original : InMenuPicture;

    public string Caption => HasSource ? Lang.F($"{Label} · tuyo") : InMenu is not null ? Lang.F($"{Label} · puesto") : IsOriginalOut ? Lang.F($"{Label} · libre") : Lang.F($"{Label} · original");

    public string BehindTitle => InMenu is not null ? Lang.T("Este es el tuyo, ya puesto") : IsOriginalOut ? Lang.T("Esta casilla está libre") : Lang.T("Este es el fondo original");

    public string InviteText => InMenu is not null ? Lang.T("Arrastra aquí otro") : Lang.T("Arrastra aquí el tuyo");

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

    /// <summary>Below it, stretched to the screen, it shows.</summary>
    private const int SmallWidth = 1000;

    public int SourceWidth { get; private set; }
    public int SourceHeight { get; private set; }
    public double VideoSeconds { get; private set; }

    /// <summary>Position among the five backgrounds (0–4).</summary>
    public int Index { get; init; }

    public string Label => Lang.F($"Fondo {Index + 1}");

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

    /// <summary>«Del 0:20 al 0:35 · 15 segundos», updated while the handles move.</summary>
    public string TrimText
    {
        get
        {
            if (!IsVideo || VideoSeconds <= 0)
            {
                return string.Empty;
            }

            var plan = PlanVideo(crossfade: false);
            return Lang.F($"Del {FormatDuration(plan.Start)} al {FormatDuration(plan.End)} · {plan.Seconds:0.#} segundos");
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

    /// <summary>What is kept of it; null when it is empty.</summary>
    public SavedBackground? Saved => SourcePath is { } path ? new SavedBackground(path, Edits, IsVideo ? TrimStart : null, IsVideo ? TrimEnd : null, _name) : null;

    /// <summary>What the player calls it: the name of its file or, of one made here, the one it was given.</summary>
    public string? SourceName => _name ?? Path.GetFileName(SourcePath);

    /// <summary>«Fondo 1» is saved in Spanish, alone or among others; what the player called theirs stays as it is.</summary>
    [return: NotNullIfNotNull(nameof(names))]
    public static string? Shown(string? names) => names is null ? null : string.Join(" · ", names.Split(" · ").Select(n => OwnName().IsMatch(n) ? Lang.Show(n) : n));

    [GeneratedRegex(@"^Fondo \d+$")]
    private static partial Regex OwnName();

    /// <summary>Of a picture made with <see cref="MenuArtViewModel"/>, whose file is always called the same.</summary>
    private string? _name;

    public bool IsPicture => HasSource && !IsVideo && !IsBink;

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
    public async Task LoadAsync(string file, BackgroundEdits? edits = null, double? trimStart = null, double? trimEnd = null, string? name = null)
    {
        Thumbnails = [];
        if (IsReadyBink(file))
        {
            MenuBackgroundService.ValidateBink(file);
            SetSource(file, video: false, bink: true, width: 0, height: 0, seconds: 0, preview: null, edits: null);
            Info = Lang.F($"{Path.GetFileName(file)} · ya viene listo para el juego: se pone tal cual");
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
        SetSource(file, video: false, bink: false, image.Width, image.Height, 0, small, edits, name);
    }

    private void SetSource(string file, bool video, bool bink, int width, int height, double seconds, RgbaImage? preview, BackgroundEdits? edits, string? name = null)
    {
        _name = name;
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
            Info = Shown(SourceName)
                + (video ? Lang.F($" · dura {FormatDuration(seconds)} · sin sonido") : string.Empty)
                + (width < SmallWidth ? Lang.T(" · es pequeño: puede verse borroso") : string.Empty);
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
        if (!IsVideo || SourceWidth == 0)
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
        if (IsVideo)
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

    /// <summary>The logo of the corner; null without it. Only on pictures: a video is converted as it is.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMark))]
    private RgbaImage? _mark;

    public bool HasMark => Mark is not null && IsPicture;

    partial void OnMarkChanged(RgbaImage? value) => _ = RenderAsync();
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
        var (edits, mark) = (Edits, HasMark ? Mark : null);
        var plan = StillPlan.For(SourceWidth, SourceHeight);
        var height = (int)Math.Round(PreviewWidth * plan.OutputHeight / (double)plan.OutputWidth);
        var bitmap = await Task.Run(() =>
        {
            var img = BackgroundRenderer.Render(source, edits, PreviewWidth, height, mark);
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
