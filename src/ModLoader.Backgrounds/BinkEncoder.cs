using System.Diagnostics;
using System.Globalization;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Backgrounds;

/// <summary>
/// How a picture becomes a menu background: a frame with the output's 16:9 shape (by default the largest one, centred; the
/// player can zoom and move it, see <see cref="BackgroundEdits"/>), at most 1920 wide. A smaller picture keeps its size: the
/// game stretches the video to the screen anyway, and enlarging it here only makes the file heavier.
/// <para>
/// Both sides are multiples of 16, so 1080p becomes 1920x1088. L4D2's Bink player works on 16-pixel blocks and shows the
/// padding of a 1080-high video as a strip of green and purple garbage at the bottom (Eito saw about 8 px, 2026-11-27); the
/// game's own backgrounds are 1280x720, a multiple of 16, and have none. The 8 extra rows are 0,7 % taller, which the game's
/// stretch to the screen does not show.
/// </para>
/// </summary>
public sealed record StillPlan(int CropX, int CropY, int CropWidth, int CropHeight, int OutputWidth, int OutputHeight)
{
    /// <summary>Largest output width. The game's own backgrounds are 1280x720; 1920 keeps a photo sharp on a 1080p screen.</summary>
    public const int MaxWidth = 1920;

    /// <summary>The Bink player's block size: both output sides are a multiple of it.</summary>
    public const int Block = 16;

    /// <summary>Smallest picture accepted (anything smaller would look like a blur in the menu).</summary>
    public const int MinWidth = 320;
    public const int MinHeight = 180;

    /// <summary>Output size for a picture of this size: 16:9 rounded to <see cref="Block"/>, never wider than the picture allows.</summary>
    public static (int Width, int Height) OutputSize(int width, int height)
    {
        var available = Math.Min(width, height * 16 / 9.0);
        var w = Math.Max(MinWidth, Math.Min(MaxWidth, (int)available) / Block * Block);
        var h = (int)Math.Ceiling(w * 9 / 16.0 / Block) * Block;
        return (w, h);
    }

    public static StillPlan For(int width, int height, BackgroundEdits? edits = null)
    {
        if (width < MinWidth || height < MinHeight)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat,
                string.Create(CultureInfo.InvariantCulture, $"La imagen es muy pequeña ({width}x{height}). Usa una de al menos {MinWidth}x{MinHeight}."));
        }

        var (outWidth, outHeight) = OutputSize(width, height);
        var (x, y, w, h) = (edits ?? BackgroundEdits.None).Frame(width, height, outWidth, outHeight);
        return new StillPlan(x, y, w, h, outWidth, outHeight);
    }

    /// <summary>A picture already drawn at the output size (by <see cref="BackgroundRenderer"/>): RAD neither crops nor scales it.</summary>
    public static StillPlan Rendered(int width, int height) => new(0, 0, width, height, width, height);
}

public enum VideoQuality
{
    Light,
    Balanced,
    Maximum,
}

/// <summary>
/// A quality level for a video background: the size it may reach (<see cref="MaxBytes"/>), the data rate above which Bink 1
/// gets no visibly better (<see cref="MaxRate"/>) and the lowest rate still worth showing (<see cref="MinRate"/>). The longest
/// part of a video a level takes, <see cref="MaxSeconds"/>, is the one that still gets <see cref="MinRate"/>: the size is
/// rate × length, so a shorter part gets more quality for the same megabytes.
/// </summary>
public sealed record VideoQualityLevel(VideoQuality Quality, string Name, long MaxBytes, int MaxRate, int MinRate)
{
    /// <summary>No background is ever larger: L4D2 is a 32-bit game, and .bik files of about 350 MB are reported to crash it.</summary>
    public const long HardCapBytes = 250L * 1024 * 1024;

    /// <summary>Margin under <see cref="MaxBytes"/>: the data rate is an average, the file can come out a little larger.</summary>
    public const double Margin = 0.9;

    public double MaxSeconds => MaxBytes * Margin / MinRate;

    public static IReadOnlyList<VideoQualityLevel> All { get; } =
    [
        new(VideoQuality.Light, "Ligero", 40L * 1024 * 1024, MaxRate: LightMaxRate, MinRate: LightMinRate),
        new(VideoQuality.Balanced, "Equilibrado", 100L * 1024 * 1024, MaxRate: BalancedMaxRate, MinRate: BalancedMinRate),
        new(VideoQuality.Maximum, "Máxima", 200L * 1024 * 1024, MaxRate: MaximumMaxRate, MinRate: MaximumMinRate),
    ];

    public static VideoQualityLevel Of(VideoQuality quality) => All.First(l => l.Quality == quality);

    // Bytes per second at 1920x1088 and 30 fps, measured on L4D2 gameplay (the hard case: fast movement and noise), 4 s
    // decoded with ffmpeg against the same frames (SSIM / PSNR): 0,625 MB/s 0,868 / 31,2 dB; 1,25 MB/s 0,906 / 33,3;
    // 2,5 MB/s 0,941 / 36,3; 5 MB/s 0,969 / 40,5; 10 MB/s 0,989 / 46,5. An edited video with calmer pictures is above
    // 0,99 from 0,6 MB/s. The minimum (1,25 MB/s, SSIM 0,91) sets each level's longest part: 30 s, 75 s and 75 s.
    internal const int LightMaxRate = 2_500_000;
    internal const int LightMinRate = 1_250_000;
    internal const int BalancedMaxRate = 5_000_000;
    internal const int BalancedMinRate = 1_250_000;
    internal const int MaximumMaxRate = 10_000_000;
    internal const int MaximumMinRate = 2_500_000;
}

/// <summary>
/// How a video becomes a menu background: the same frame and 16:9 output as a picture (<see cref="StillPlan"/>), the part from
/// <see cref="Start"/> to <see cref="End"/> (the player's choice, at most <see cref="VideoQualityLevel.MaxSeconds"/> of the
/// level), always 30 fps and no sound (the menu has its own music). With <see cref="Crossfade"/>, the loop fades to black at the
/// end and back at the start, so the jump does not show.
/// </summary>
public sealed record VideoPlan(StillPlan Frame, double SourceSeconds, double Start, double End, bool Trimmed, int DataRate, VideoQualityLevel Level)
{
    /// <summary>RAD filters for the player's light and colour adjustments (see <see cref="BackgroundEdits.VideoFilters"/>).</summary>
    public IReadOnlyList<string> Filters { get; init; } = [];

    public bool Crossfade { get; init; }

    /// <summary>Length of each half of the fade in the loop.</summary>
    public const double FadeSeconds = 0.25;

    /// <summary>Shortest part of a video that makes a background.</summary>
    public const double MinSeconds = 1;

    public double Seconds => End - Start;

    /// <summary>What the file should weigh: the data rate times the length.</summary>
    public long EstimatedBytes => (long)(DataRate * Seconds);

    /// <summary>The whole video is used (RAD gets no /Include).</summary>
    public bool IsWhole => Start <= 0.01 && End >= SourceSeconds - 0.05;

    public static VideoPlan For(
        int width,
        int height,
        double seconds,
        BackgroundEdits? edits = null,
        double? start = null,
        double? end = null,
        VideoQuality quality = VideoQuality.Balanced,
        bool crossfade = true)
    {
        if (seconds <= 0)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "No se pudo leer la duración del video.");
        }

        var level = VideoQualityLevel.Of(quality);
        var from = Math.Clamp(start ?? 0, 0, Math.Max(0, seconds - MinSeconds));
        var to = Math.Clamp(end ?? seconds, from + Math.Min(MinSeconds, seconds), seconds);
        var trimmed = to - from > level.MaxSeconds;
        if (trimmed)
        {
            to = from + level.MaxSeconds;
        }

        var rate = (int)Math.Min(level.MaxRate, level.MaxBytes * VideoQualityLevel.Margin / (to - from));
        return new VideoPlan(StillPlan.For(width, height, edits), seconds, from, to, trimmed, rate, level)
        {
            Filters = (edits ?? BackgroundEdits.None).VideoFilters(),
            Crossfade = crossfade,
        };
    }
}

/// <summary>Turns pictures into Bink 1 videos with RAD Video Tools («radvideo64.exe Bink …»), run hidden.</summary>
public sealed class BinkEncoder(string radVideoPath, IOperationLog log)
{
    /// <summary>A still background loops this many seconds; the frames are identical, so they cost almost nothing.</summary>
    public const int StillSeconds = 4;

    /// <summary>The frame rate of the game's own backgrounds.</summary>
    public const int FrameRate = 24;

    /// <summary>Target for a still background; above it the picture is compressed again at a lower data rate.</summary>
    public const long MaxStillBytes = 10L * 1024 * 1024;

    public static readonly TimeSpan Timeout = TimeSpan.FromMinutes(10);

    /// <summary>Converts <paramref name="imagePath"/> (PNG, JPEG, BMP, TGA or TIF) into <paramref name="outputPath"/>.</summary>
    public async Task<long> EncodeStillAsync(string imagePath, StillPlan plan, string outputPath, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var work = Directory.CreateTempSubdirectory("eitox-bink-");
        try
        {
            // The picture is copied under a plain name: the list file then holds no spaces or unusual characters.
            var frame = Path.Combine(work.FullName, "frame" + Path.GetExtension(imagePath).ToLowerInvariant());
            File.Copy(imagePath, frame);
            var list = Path.Combine(work.FullName, "frames.lst");
            await File.WriteAllLinesAsync(list, Enumerable.Repeat(frame, StillSeconds * FrameRate), cancel).ConfigureAwait(false);

            await RunAsync(StillArguments(list, outputPath, plan, dataRate: null), cancel).ConfigureAwait(false);
            var size = new FileInfo(outputPath).Length;
            if (size > MaxStillBytes)
            {
                var rate = (int)(MaxStillBytes * 0.8 / StillSeconds);
                log.Warn("menu-background", $"El fondo pesa {size} bytes; se vuelve a comprimir a {rate} bytes/s.");
                await RunAsync(StillArguments(list, outputPath, plan, rate), cancel).ConfigureAwait(false);
                size = new FileInfo(outputPath).Length;
            }

            MenuBackgroundService.ValidateBink(outputPath);
            return size;
        }
        finally
        {
            try
            {
                work.Delete(recursive: true);
            }
            catch (IOException)
            {
                // A temporary folder that cannot be removed now is left for Windows to clean.
            }
        }
    }

    /// <summary>
    /// Converts a video (MP4, MOV, M4V, WMV or AVI: RAD reads them through Windows) into <paramref name="outputPath"/>.
    /// Returns the size and whether it had to be compressed again to stay under the level's size.
    /// </summary>
    public async Task<(long Size, bool Recompressed)> EncodeVideoAsync(string videoPath, VideoPlan plan, string outputPath, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        await RunAsync(VideoArguments(videoPath, outputPath, plan, plan.DataRate), cancel, VideoTimeout).ConfigureAwait(false);
        var size = new FileInfo(outputPath).Length;
        var recompressed = false;
        if (size > plan.Level.MaxBytes)
        {
            // The data rate is a target, not a ceiling: scale it by how far the first pass overshot, with a margin.
            var rate = (int)(plan.DataRate * (plan.Level.MaxBytes * 0.85 / size));
            log.Warn("menu-background", $"El video pesa {size} bytes; se vuelve a comprimir a {rate} bytes/s.");
            await RunAsync(VideoArguments(videoPath, outputPath, plan, rate), cancel, VideoTimeout).ConfigureAwait(false);
            size = new FileInfo(outputPath).Length;
            recompressed = true;
        }

        MenuBackgroundService.ValidateBink(outputPath);
        if (size > VideoQualityLevel.HardCapBytes)
        {
            throw new ModLoaderException(ErrorCode.InsufficientSpace,
                "El video sigue pesando más de 250 MB después de comprimirlo de nuevo. Elige un tramo más corto o un nivel más ligero.");
        }

        return (size, recompressed);
    }

    /// <summary>A long 4K video can take several minutes to compress.</summary>
    public static readonly TimeSpan VideoTimeout = TimeSpan.FromMinutes(30);

    /// <summary>Like <see cref="StillArguments"/>, plus the first <see cref="VideoPlan.MaxSeconds"/> only and at most 30 fps.</summary>
    internal static IReadOnlyList<string> VideoArguments(string videoPath, string outputPath, VideoPlan plan, int dataRate)
    {
        var frame = plan.Frame;
        var args = new List<string>
        {
            "Bink",
            videoPath,
            outputPath,
            "/Bink1Old",
        };
        if (!plan.IsWhole)
        {
            args.Add(string.Create(CultureInfo.InvariantCulture, $"/Include(t{plan.Start:0.###}-t{plan.End:0.###})"));
        }

        args.AddRange(
        [
            "/AdjustFrameRate30",
            string.Create(CultureInfo.InvariantCulture, $"/Crop{frame.CropX},{frame.CropY},{frame.CropWidth},{frame.CropHeight}"),
            string.Create(CultureInfo.InvariantCulture, $"/Scale{frame.OutputWidth},{frame.OutputHeight}"),
            .. plan.Filters,
            .. FadeArguments(plan),
            string.Create(CultureInfo.InvariantCulture, $"/DataRate{dataRate}"),
            "/NoSound",
            "/O",
            "/#",
        ]);
        return args;
    }

    /// <summary>
    /// «Fundido en el bucle»: RAD cannot mix the end with the start without another program, so the loop dips to black instead,
    /// a quarter of a second each way (frame ranges are times of the input, before /Include).
    /// </summary>
    internal static IReadOnlyList<string> FadeArguments(VideoPlan plan)
    {
        if (!plan.Crossfade || plan.Seconds < 4 * VideoPlan.FadeSeconds)
        {
            return [];
        }

        return
        [
            string.Create(CultureInfo.InvariantCulture, $"/Brightness0,1(t{plan.Start:0.###}-t{plan.Start + VideoPlan.FadeSeconds:0.###})"),
            string.Create(CultureInfo.InvariantCulture, $"/Brightness1,0(t{plan.End - VideoPlan.FadeSeconds:0.###}-t{plan.End:0.###})"),
        ];
    }

    /// <summary>
    /// Bink 1 in the old file format (/Bink1Old): the «BIKi» files L4D2's player (binkw32 1.99r) reads. Plain /Bink1 writes
    /// «BIKk» and the default is Bink 2, which the game cannot play. No sound: the menu has its own music.
    /// </summary>
    internal static IReadOnlyList<string> StillArguments(string listFile, string outputPath, StillPlan plan, int? dataRate)
    {
        var args = new List<string>
        {
            "Bink",
            listFile,
            outputPath,
            "/Bink1Old",
            string.Create(CultureInfo.InvariantCulture, $"/ForceFrameRate{FrameRate}"),
            string.Create(CultureInfo.InvariantCulture, $"/Crop{plan.CropX},{plan.CropY},{plan.CropWidth},{plan.CropHeight}"),
            string.Create(CultureInfo.InvariantCulture, $"/Scale{plan.OutputWidth},{plan.OutputHeight}"),
            "/NoSound",
        };
        if (dataRate is { } rate)
        {
            args.Add(string.Create(CultureInfo.InvariantCulture, $"/DataRate{rate}"));
        }

        args.Add("/O");
        args.Add("/#");
        return args;
    }

    private async Task RunAsync(IReadOnlyList<string> arguments, CancellationToken cancel, TimeSpan? limit = null)
    {
        var info = new ProcessStartInfo(radVideoPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        foreach (var a in arguments)
        {
            info.ArgumentList.Add(a);
        }

        var output = arguments[2];
        if (File.Exists(output))
        {
            File.Delete(output);
        }

        using var process = Process.Start(info) ?? throw new ModLoaderException(ErrorCode.NotFound, "No se pudo iniciar RAD Video Tools.");
        try
        {
            // A long video keeps every core busy for minutes: below normal, the PC stays usable meanwhile.
            process.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // It already finished, or Windows did not allow it: the conversion runs at normal priority.
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(limit ?? Timeout);
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // It finished on its own in the meantime.
            }

            throw cancel.IsCancellationRequested
                ? new ModLoaderException(ErrorCode.Cancelled, "Conversión cancelada.")
                : new ModLoaderException(ErrorCode.Unknown, "RAD Video Tools tardó demasiado en convertir el archivo.");
        }

        if (process.ExitCode != 0 || !File.Exists(output) || new FileInfo(output).Length == 0)
        {
            log.Warn("menu-background", $"RAD Video Tools terminó con código {process.ExitCode}: {string.Join(' ', arguments)}");
            throw new ModLoaderException(ErrorCode.InvalidFormat, "RAD Video Tools no pudo convertir el archivo. Prueba con otro (una imagen PNG o JPG, o un video MP4).");
        }
    }
}
