using System.Diagnostics;
using System.Globalization;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Backgrounds;

/// <summary>
/// How a picture becomes a menu background: the largest 16:9 area in its centre, at most 1920x1080 (a smaller picture keeps
/// its size: the game stretches the video to the screen anyway, and enlarging it here only makes the file heavier).
/// </summary>
public sealed record StillPlan(int CropX, int CropY, int CropWidth, int CropHeight, int OutputWidth, int OutputHeight)
{
    /// <summary>Largest output. The game's own backgrounds are 1280x720; 1080p keeps a photo sharp on a 1080p screen.</summary>
    public const int MaxWidth = 1920;
    public const int MaxHeight = 1080;

    /// <summary>Smallest picture accepted (anything smaller would look like a blur in the menu).</summary>
    public const int MinWidth = 320;
    public const int MinHeight = 180;

    public static StillPlan For(int width, int height)
    {
        if (width < MinWidth || height < MinHeight)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat,
                string.Create(CultureInfo.InvariantCulture, $"La imagen es muy pequeña ({width}x{height}). Usa una de al menos {MinWidth}x{MinHeight}."));
        }

        int cropWidth, cropHeight;
        if ((long)width * 9 > (long)height * 16)
        {
            cropHeight = Even(height);
            cropWidth = Even((int)Math.Round(cropHeight * 16 / 9.0));
        }
        else
        {
            cropWidth = Even(width);
            cropHeight = Even((int)Math.Round(cropWidth * 9 / 16.0));
        }

        cropWidth = Math.Min(cropWidth, Even(width));
        cropHeight = Math.Min(cropHeight, Even(height));
        var (outWidth, outHeight) = cropWidth > MaxWidth ? (MaxWidth, MaxHeight) : (cropWidth, Even((int)Math.Round(cropWidth * 9 / 16.0)));
        return new StillPlan((width - cropWidth) / 2, (height - cropHeight) / 2, cropWidth, cropHeight, outWidth, outHeight);
    }

    private static int Even(int value) => value - (value % 2);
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

    private async Task RunAsync(IReadOnlyList<string> arguments, CancellationToken cancel)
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
        timeout.CancelAfter(Timeout);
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
            throw new ModLoaderException(ErrorCode.InvalidFormat, "RAD Video Tools no pudo convertir el archivo. Prueba con otra imagen (PNG o JPG).");
        }
    }
}
