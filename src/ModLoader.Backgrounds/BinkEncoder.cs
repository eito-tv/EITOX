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

/// <summary>
/// How a video becomes a menu background: the same 16:9 centre crop and 1920x1080 limit as a picture (<see cref="StillPlan"/>),
/// at most <see cref="MaxSeconds"/> (longer ones are cut, with a warning), 30 frames per second at most and no sound (the menu has
/// its own music). The data rate is chosen so the file stays under <see cref="MaxBytes"/>.
/// </summary>
public sealed record VideoPlan(StillPlan Frame, double Seconds, bool Trimmed, int DataRate)
{
    /// <summary>RAD filters for the player's light and colour adjustments (see <see cref="BackgroundEdits.VideoFilters"/>).</summary>
    public IReadOnlyList<string> Filters { get; init; } = [];

    public const int MaxSeconds = 60;
    public const long MaxBytes = 100L * 1024 * 1024;

    /// <summary>
    /// Bytes per second for a 1080p background: about twice the game's own 720p ones (9,7 MB for 15 s), which keeps a video
    /// sharp and a 60 s one near 75 MB.
    /// </summary>
    public const int DefaultDataRate = 1_250_000;

    public static VideoPlan For(int width, int height, double seconds, BackgroundEdits? edits = null)
    {
        if (seconds <= 0)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "No se pudo leer la duración del video.");
        }

        var used = Math.Min(seconds, MaxSeconds);
        var budget = (int)(MaxBytes * 0.9 / used);
        return new VideoPlan(StillPlan.For(width, height, edits), used, seconds > MaxSeconds, Math.Min(DefaultDataRate, budget))
        {
            Filters = (edits ?? BackgroundEdits.None).VideoFilters(),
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
    /// Returns the size and whether it had to be compressed again to stay under <see cref="VideoPlan.MaxBytes"/>.
    /// </summary>
    public async Task<(long Size, bool Recompressed)> EncodeVideoAsync(string videoPath, VideoPlan plan, string outputPath, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        await RunAsync(VideoArguments(videoPath, outputPath, plan, plan.DataRate), cancel, VideoTimeout).ConfigureAwait(false);
        var size = new FileInfo(outputPath).Length;
        var recompressed = false;
        if (size > VideoPlan.MaxBytes)
        {
            // The data rate is a target, not a ceiling: scale it by how far the first pass overshot, with a margin.
            var rate = (int)(plan.DataRate * (VideoPlan.MaxBytes * 0.85 / size));
            log.Warn("menu-background", $"El video pesa {size} bytes; se vuelve a comprimir a {rate} bytes/s.");
            await RunAsync(VideoArguments(videoPath, outputPath, plan, rate), cancel, VideoTimeout).ConfigureAwait(false);
            size = new FileInfo(outputPath).Length;
            recompressed = true;
        }

        MenuBackgroundService.ValidateBink(outputPath);
        if (size > VideoPlan.MaxBytes)
        {
            throw new ModLoaderException(ErrorCode.InsufficientSpace,
                "El video sigue pesando más de 100 MB después de comprimirlo de nuevo. Prueba con un video más corto.");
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
        if (plan.Trimmed)
        {
            args.Add(string.Create(CultureInfo.InvariantCulture, $"/Include(s-t{VideoPlan.MaxSeconds})"));
        }

        args.AddRange(
        [
            "/AdjustFrameRate30",
            string.Create(CultureInfo.InvariantCulture, $"/Crop{frame.CropX},{frame.CropY},{frame.CropWidth},{frame.CropHeight}"),
            string.Create(CultureInfo.InvariantCulture, $"/Scale{frame.OutputWidth},{frame.OutputHeight}"),
            .. plan.Filters,
            string.Create(CultureInfo.InvariantCulture, $"/DataRate{dataRate}"),
            "/NoSound",
            "/O",
            "/#",
        ]);
        return args;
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
