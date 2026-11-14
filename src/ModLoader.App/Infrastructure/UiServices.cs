using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using ModLoader.App.Views;
using ModLoader.Core;
using ModLoader.Sprays;

namespace ModLoader.App.Infrastructure;

/// <summary>All user-facing prompts go through here so view models stay testable and destructive actions always ask.</summary>
public interface IDialogService
{
    bool Confirm(string title, string message, bool danger = false, string? confirmText = null);
    void Info(string title, string message);
    void ShowError(string title, string message);

    /// <summary>Two real answers plus Cancel: true = <paramref name="primary"/>, false = <paramref name="secondary"/>, null = cancelled.</summary>
    bool? Choose(string title, string message, string primary, string secondary);
    string? OpenFile(string filter);
    IReadOnlyList<string> OpenFiles(string filter);
    string? SaveFile(string filter, string defaultName);
    string? PickFolder(string title);

    /// <summary>Shows the conflicts and load-order window; true when the user accepts (choices are left in the view model).</summary>
    bool ResolveConflicts(ModLoader.App.ViewModels.ConflictResolutionViewModel resolution);

    /// <summary>Shows what the package will contain (warnings, conflicts, exclusions) before writing; true to go ahead.</summary>
    /// <param name="vanilla">«Dejar Vanilla»: the window explains that the package is removed instead of built.</param>
    bool ConfirmPackage(ModLoader.Services.PackageSummary summary, bool vanilla = false);

    /// <summary>Asks for one line of text; null when cancelled.</summary>
    string? Prompt(string title, string message, string placeholder);

    /// <summary>«Editar contenido» of a mod package; null when cancelled (nothing is saved by the window itself).</summary>
    ModLoader.App.ViewModels.PackageEditResult? EditPackage(ModLoader.App.ViewModels.PackageEditorViewModel editor);
}

public sealed class DialogService : IDialogService
{
    // Operations may run on worker threads; every dialog is marshalled to the UI (STA) thread that owns the window.
    private static T OnUi<T>(Func<T> show)
    {
        var dispatcher = Application.Current.Dispatcher;
        return dispatcher.CheckAccess() ? show() : dispatcher.Invoke(show);
    }

    // EITOX's own notices (Views/EitoxDialog): silent, themed, and the safe answer is the default on destructive ones.
    public bool Confirm(string title, string message, bool danger = false, string? confirmText = null) => OnUi(() =>
        EitoxDialog.Show(Application.Current.MainWindow, danger ? DialogKind.Danger : DialogKind.Question, title, message,
            confirmText ?? (danger ? "Sí, continuar" : "Continuar")) == DialogChoice.Primary);

    public void Info(string title, string message) => OnUi(() =>
        EitoxDialog.Show(Application.Current.MainWindow, DialogKind.Info, title, message, "Entendido", cancel: null));

    public void ShowError(string title, string message) => OnUi(() =>
        EitoxDialog.Show(Application.Current.MainWindow, DialogKind.Error, title, message, "Entendido", cancel: null));

    public bool? Choose(string title, string message, string primary, string secondary) => OnUi<bool?>(() =>
        EitoxDialog.Show(Application.Current.MainWindow, DialogKind.Question, title, message, primary, secondary) switch
        {
            DialogChoice.Primary => true,
            DialogChoice.Secondary => false,
            _ => null,
        });

    public bool ResolveConflicts(ModLoader.App.ViewModels.ConflictResolutionViewModel resolution) => OnUi(() =>
        new ModLoader.App.Views.ConflictsWindow(resolution) { Owner = Application.Current.MainWindow }.ShowDialog() == true);

    public bool ConfirmPackage(ModLoader.Services.PackageSummary summary, bool vanilla = false) => OnUi(() =>
        new ModLoader.App.Views.PackageSummaryWindow(summary, vanilla) { Owner = Application.Current.MainWindow }.ShowDialog() == true);

    public string? Prompt(string title, string message, string placeholder) => OnUi(() =>
    {
        var w = new ModLoader.App.Views.PromptWindow(title, message, placeholder) { Owner = Application.Current.MainWindow };
        return w.ShowDialog() == true ? w.Value : null;
    });

    public ModLoader.App.ViewModels.PackageEditResult? EditPackage(ModLoader.App.ViewModels.PackageEditorViewModel editor) => OnUi(() =>
        new PackageEditorWindow(editor) { Owner = Application.Current.MainWindow }.ShowDialog() == true ? editor.Result() : null);

    public string? OpenFile(string filter) => OnUi(() =>
    {
        var dlg = new OpenFileDialog { Filter = filter, CheckFileExists = true };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    });

    public IReadOnlyList<string> OpenFiles(string filter) => OnUi<IReadOnlyList<string>>(() =>
    {
        var dlg = new OpenFileDialog { Filter = filter, CheckFileExists = true, Multiselect = true };
        return dlg.ShowDialog() == true ? dlg.FileNames : [];
    });

    public string? SaveFile(string filter, string defaultName) => OnUi(() =>
    {
        var dlg = new SaveFileDialog { Filter = filter, FileName = defaultName, OverwritePrompt = true };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    });

    public string? PickFolder(string title) => OnUi(() =>
    {
        var dlg = new OpenFolderDialog { Title = title };
        return dlg.ShowDialog() == true ? dlg.FolderName : null;
    });
}

/// <param name="FramesPerSecond">Animated GIFs: the rate stored in the file (average frame delay); null for still images.</param>
/// <param name="TotalSeconds">Animated GIFs: length of the whole animation.</param>
/// <param name="TotalFrames">Animated GIFs: frames in the file (more than <paramref name="Frames"/> when the file had more than the maximum).</param>
public sealed record LoadedImage(IReadOnlyList<RgbaImage> Frames, int? FramesPerSecond, double TotalSeconds = 0, int TotalFrames = 1);

/// <summary>Decodes PNG/JPEG/BMP/GIF/WebP (installed codecs) through WIC into RGBA frames. Animated GIFs are composited.</summary>
public static class WicImageLoader
{
    /// <param name="sampleFps">
    /// Animated GIFs: keep only the frames on screen at this rate (from the GIF's real timing); null keeps every frame.
    /// At most <paramref name="maxFrames"/> are kept either way.
    /// </param>
    /// <param name="pixelBudget">
    /// Animated GIFs: pixels all kept frames may hold together; bigger frames are reduced (aspect kept) as they are decoded,
    /// so a long, large GIF never needs more memory than this (4 bytes per pixel).
    /// </param>
    public static LoadedImage Load(string path, int maxFrames = 64, int? sampleFps = null, long pixelBudget = 48_000_000)
    {
        using var stream = File.OpenRead(path);
        // Frames are decoded one by one while the file stays open: decoding a big GIF up front would hold every frame twice.
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand);
        if (decoder is GifBitmapDecoder && decoder.Frames.Count > 1)
        {
            var delays = GifDelaysMs(decoder);
            var keep = sampleFps is { } fps ? ImageOps.SampleAtRate(delays, fps, maxFrames) : [.. Enumerable.Range(0, Math.Min(maxFrames, delays.Count))];
            var fileFps = Math.Clamp((int)Math.Round(1000 / delays.Average()), 1, 30);
            // Never more than 1024 × 1024 per frame (nothing needs more), and all frames together within the budget.
            var maxPixels = Math.Clamp(pixelBudget / Math.Max(1, keep.Count), 64 * 64, 1024 * 1024);
            return new LoadedImage(ComposeGif(decoder, keep, maxPixels), fileFps, delays.Sum() / 1000.0, decoder.Frames.Count);
        }

        return new LoadedImage([ToRgba(decoder.Frames[0])], null);
    }

    /// <summary>The frame itself when it holds at most <paramref name="maxPixels"/> pixels, otherwise reduced to that (aspect kept).</summary>
    private static RgbaImage Shrink(RgbaImage frame, long maxPixels)
    {
        var pixels = (long)frame.Width * frame.Height;
        if (pixels <= maxPixels)
        {
            return frame;
        }

        var k = Math.Sqrt((double)maxPixels / pixels);
        return ImageOps.Fit(frame, Math.Max(1, (int)(frame.Width * k)), Math.Max(1, (int)(frame.Height * k)), FitMode.Stretch);
    }

    /// <summary>GIF delays are in hundredths of a second; 0 or 1 means «as fast as possible», which viewers play at 10 (as browsers do).</summary>
    private static List<int> GifDelaysMs(BitmapDecoder decoder) =>
        [.. decoder.Frames
            .Select(f => Convert.ToInt32((f.Metadata as BitmapMetadata)?.GetQuery("/grctlext/Delay") ?? 10, CultureInfo.InvariantCulture))
            .Select(d => (d <= 1 ? 10 : d) * 10)];

    public static RgbaImage ToRgba(BitmapSource source)
    {
        var bgra = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        var w = bgra.PixelWidth;
        var h = bgra.PixelHeight;
        var px = new byte[w * h * 4];
        bgra.CopyPixels(px, w * 4, 0);
        for (var i = 0; i < px.Length; i += 4)
        {
            (px[i], px[i + 2]) = (px[i + 2], px[i]);
        }

        return new RgbaImage(w, h, px);
    }

    public static BitmapSource ToBitmap(RgbaImage img)
    {
        ArgumentNullException.ThrowIfNull(img);
        var px = (byte[])img.Pixels.Clone();
        for (var i = 0; i < px.Length; i += 4)
        {
            (px[i], px[i + 2]) = (px[i + 2], px[i]);
        }

        var bmp = BitmapSource.Create(img.Width, img.Height, 96, 96, PixelFormats.Bgra32, null, px, img.Width * 4);
        bmp.Freeze();
        return bmp;
    }

    /// <summary>Composites the GIF frame by frame (every frame is needed for the disposal rules) and keeps those in <paramref name="keep"/>.</summary>
    private static List<RgbaImage> ComposeGif(BitmapDecoder decoder, IReadOnlyList<int> keep, long maxPixels)
    {
        var wanted = new HashSet<int>(keep);
        var last = keep.Count == 0 ? -1 : keep.Max();
        var first = decoder.Frames[0];
        var width = first.PixelWidth;
        var height = first.PixelHeight;
        if (decoder.Metadata is BitmapMetadata meta)
        {
            width = Convert.ToInt32(meta.GetQuery("/logscrdesc/Width") ?? width, CultureInfo.InvariantCulture);
            height = Convert.ToInt32(meta.GetQuery("/logscrdesc/Height") ?? height, CultureInfo.InvariantCulture);
        }

        var canvas = new RgbaImage(width, height);
        var frames = new Dictionary<int, RgbaImage>();
        for (var index = 0; index <= last; index++)
        {
            var frame = decoder.Frames[index];
            var fm = frame.Metadata as BitmapMetadata;
            var left = Convert.ToInt32(fm?.GetQuery("/imgdesc/Left") ?? 0, CultureInfo.InvariantCulture);
            var top = Convert.ToInt32(fm?.GetQuery("/imgdesc/Top") ?? 0, CultureInfo.InvariantCulture);
            var disposal = Convert.ToInt32(fm?.GetQuery("/grctlext/Disposal") ?? 0, CultureInfo.InvariantCulture);
            var piece = ToRgba(frame);
            var before = disposal == 3 ? (byte[])canvas.Pixels.Clone() : null;
            var src = piece.Pixels;
            var dst = canvas.Pixels;
            for (var y = 0; y < piece.Height && top + y < height; y++)
            {
                for (var x = 0; x < piece.Width && left + x < width; x++)
                {
                    var si = ((y * piece.Width) + x) * 4;
                    if (src[si + 3] > 0)
                    {
                        Buffer.BlockCopy(src, si, dst, (((top + y) * width) + left + x) * 4, 4);
                    }
                }
            }

            if (wanted.Contains(index))
            {
                frames[index] = Shrink(new RgbaImage(width, height, (byte[])canvas.Pixels.Clone()), maxPixels);
            }

            if (disposal == 2)
            {
                for (var y = 0; y < piece.Height && top + y < height && left < width; y++)
                {
                    Array.Clear(dst, (((top + y) * width) + left) * 4, Math.Min(piece.Width, width - left) * 4);
                }
            }
            else if (before is not null)
            {
                before.CopyTo(canvas.Pixels, 0);
            }
        }

        return [.. keep.Select(i => frames[i])];
    }
}

/// <summary>
/// The «Texto» of the spray editor drawn as a picture: bold letters of the chosen colour with an outline that always
/// contrasts with them (dark around light colours, light around dark ones), on transparency.
/// </summary>
public static class TextStamp
{
    public static RgbaImage Render(string text, string colorHex = "#FFFFFF")
    {
        const double size = 96;
        var fill = TryParseColor(colorHex, out var c) ? c : Colors.White;
        var light = (0.299 * fill.R) + (0.587 * fill.G) + (0.114 * fill.B) > 90;
        var outlineColor = light ? Color.FromRgb(12, 12, 16) : Color.FromRgb(245, 245, 245);
        var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Black, FontStretches.Normal);
        var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, size, Brushes.White, 1.0);
        var outline = size / 9;
        var geometry = formatted.BuildGeometry(new Point(outline, outline));
        var width = Math.Max(1, (int)Math.Ceiling(formatted.WidthIncludingTrailingWhitespace + (outline * 2)));
        var height = Math.Max(1, (int)Math.Ceiling(formatted.Height + (outline * 2)));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var pen = new Pen(new SolidColorBrush(outlineColor), outline * 2) { LineJoin = PenLineJoin.Round };
            dc.DrawGeometry(null, pen, geometry);
            dc.DrawGeometry(new SolidColorBrush(fill), null, geometry);
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return WicImageLoader.ToRgba(bitmap);
    }

    /// <summary>A colour written as #RRGGBB.</summary>
    public static bool TryParseColor(string? hex, out Color color)
    {
        color = Colors.White;
        if (hex is not { Length: 7 } || hex[0] != '#' || !int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
        {
            return false;
        }

        color = Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }
}

/// <summary>
/// Frames of a short video (.mp4, .webm) through Windows' own media player (no extra libraries): the first
/// <c>maxSeconds</c> are sampled at <c>fps</c>. WebM needs the «Extensiones de multimedia web» of Windows.
/// Runs on the UI thread (the player needs it) but awaits between frames, so the window keeps responding.
/// </summary>
public static class VideoFrameLoader
{
    public static readonly string[] Extensions = [".mp4", ".webm"];

    public static bool IsVideo(string path) => Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static async Task<LoadedImage> LoadAsync(string path, double maxSeconds, int fps, int maxEdge)
    {
        var player = new MediaPlayer { ScrubbingEnabled = true, IsMuted = true, Volume = 0 };
        var opened = new TaskCompletionSource();
        player.MediaOpened += (_, _) => opened.TrySetResult();
        player.MediaFailed += (_, e) => opened.TrySetException(e.ErrorException ?? new InvalidOperationException("formato no compatible"));
        try
        {
            player.Open(new Uri(Path.GetFullPath(path)));
            if (await Task.WhenAny(opened.Task, Task.Delay(TimeSpan.FromSeconds(20))) != opened.Task)
            {
                throw new ModLoaderException(ErrorCode.InvalidFormat, "El vídeo tarda demasiado en abrirse.");
            }

            try
            {
                await opened.Task;
            }
            catch (Exception ex) when (ex is not ModLoaderException)
            {
                throw new ModLoaderException(ErrorCode.Unsupported,
                    $"Windows no puede abrir este vídeo ({ex.Message}). Para WebM instala las «Extensiones de multimedia web» de Microsoft Store.");
            }

            // Playing a moment makes the first picture available; then every frame is reached by seeking while paused.
            player.Play();
            for (var i = 0; i < 40 && player.NaturalVideoWidth == 0; i++)
            {
                await Task.Delay(50);
            }

            player.Pause();
            if (player.NaturalVideoWidth == 0 || player.NaturalVideoHeight == 0)
            {
                throw new ModLoaderException(ErrorCode.InvalidFormat, "El vídeo no tiene imagen.");
            }

            var total = player.NaturalDuration.HasTimeSpan ? player.NaturalDuration.TimeSpan.TotalSeconds : maxSeconds;
            var seconds = Math.Min(total, maxSeconds);
            var count = Math.Max(1, (int)Math.Floor(seconds * fps));
            var k = Math.Min(1.0, (double)maxEdge / Math.Max(player.NaturalVideoWidth, player.NaturalVideoHeight));
            var w = Math.Max(1, (int)(player.NaturalVideoWidth * k));
            var h = Math.Max(1, (int)(player.NaturalVideoHeight * k));
            var frames = new List<RgbaImage>(count);
            for (var i = 0; i < count; i++)
            {
                player.Position = TimeSpan.FromSeconds(i / (double)fps);
                await Task.Delay(i == 0 ? 250 : 90);
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    dc.DrawVideo(player, new Rect(0, 0, w, h));
                }

                var target = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                target.Render(visual);
                frames.Add(WicImageLoader.ToRgba(target));
            }

            return new LoadedImage(frames, fps, seconds, (int)Math.Floor(total * fps));
        }
        finally
        {
            player.Close();
        }
    }
}

/// <summary>Creates .lnk files through the Windows IShellLink COM interface (no scripts, no PowerShell).</summary>
public static class ShortcutService
{
    public static string CreateDesktopShortcut(string name, string target, string arguments, string? iconPath, string description)
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var safe = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        var lnk = Path.Combine(desktop, $"EITOX - {safe}.lnk");
        var link = (IShellLinkW)new ShellLink();
        try
        {
            link.SetPath(target);
            link.SetArguments(arguments);
            link.SetWorkingDirectory(Path.GetDirectoryName(target)!);
            link.SetDescription(description);
            if (iconPath is not null)
            {
                link.SetIconLocation(iconPath, 0);
            }

            ((IPersistFile)link).Save(lnk, true);
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }

        return lnk;
    }

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszFile, int cch, IntPtr pfd, int fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszName, int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszDir, int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszArgs, int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszIconPath, int cch, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
        void Resolve(IntPtr hwnd, int fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }
}

public sealed class SeverityToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        ModLoader.Diagnostics.Severity.Error => Application.Current.Resources["Danger"],
        ModLoader.Diagnostics.Severity.Warning => Application.Current.Resources["Warn"],
        _ => Application.Current.Resources["Accent"],
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>
/// Status colours. Parameter "bg" gives the soft background, "line" a soft outline, "glyph" the status icon (so a state
/// never depends on colour alone); otherwise the text colour.
/// </summary>
public sealed class TagToneToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var tone = value is ModLoader.Services.Tone t ? t : ModLoader.Services.Tone.Info;
        if (parameter is "glyph")
        {
            return tone switch
            {
                ModLoader.Services.Tone.Good => "",
                ModLoader.Services.Tone.Warn => "",
                ModLoader.Services.Tone.Campaign => "",
                ModLoader.Services.Tone.Bad => "",
                _ => "",
            };
        }

        var key = tone switch
        {
            ModLoader.Services.Tone.Good => "Ok",
            ModLoader.Services.Tone.Warn => "Warn",
            ModLoader.Services.Tone.Campaign => "Orange",
            ModLoader.Services.Tone.Bad => "Danger",
            ModLoader.Services.Tone.Muted => "TextDim",
            _ => "Blue",
        };
        var brush = (SolidColorBrush)Application.Current.Resources[key];
        if (parameter is not ("bg" or "line"))
        {
            return brush;
        }

        var soft = new SolidColorBrush(Color.FromArgb(parameter is "bg" ? (byte)0x24 : (byte)0x66, brush.Color.R, brush.Color.G, brush.Color.B));
        soft.Freeze();
        return soft;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class NullToCollapsedConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var visible = !(value is null || (value is string s && s.Length == 0) || (value is bool b && !b) || (value is int n && n == 0));
        if (parameter is "invert")
        {
            visible = !visible;
        }

        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>
/// Width of each card in the library grid: as many columns of about <see cref="MinCard"/> px as fit in the available width,
/// sharing what is left, so the row is always full whatever the window size.
/// </summary>
public sealed class CardWidthConverter : IValueConverter
{
    private const double MinCard = 230;

    /// <summary>Room the list keeps for its vertical scrollbar and borders.</summary>
    private const double Chrome = 24;

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not double listWidth || listWidth <= Chrome)
        {
            return double.NaN;
        }

        var width = listWidth - Chrome;
        var columns = Math.Max(1, Math.Floor(width / MinCard));
        return Math.Floor(width / columns);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>
/// Loads an image file without locking it; returns null on any decode failure. Decoded images are kept (frozen, so they
/// can be shared) keyed by path, width and write time: rebuilding the list after a search no longer re-reads every preview.
/// </summary>
public sealed class PathToImageConverter : IValueConverter
{
    private const int MaxCached = 400;
    private static readonly Dictionary<(string Path, int Width, long Stamp), BitmapImage> Cache = new();
    private static readonly Lock Gate = new();

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string path || !File.Exists(path))
        {
            return null;
        }

        var width = parameter is string w && int.TryParse(w, out var px) ? px : 320;
        var key = (path, width, File.GetLastWriteTimeUtc(path).Ticks);
        lock (Gate)
        {
            if (Cache.TryGetValue(key, out var hit))
            {
                return hit;
            }
        }

        try
        {
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            img.DecodePixelWidth = width;
            img.UriSource = new Uri(path);
            img.EndInit();
            img.Freeze();
            lock (Gate)
            {
                if (Cache.Count >= MaxCached)
                {
                    Cache.Clear(); // simple and bounded: a library bigger than the cache just decodes again
                }

                Cache[key] = img;
            }

            return img;
        }
        catch (Exception ex) when (ex is NotSupportedException or IOException or FileFormatException or ArgumentException)
        {
            return null;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
