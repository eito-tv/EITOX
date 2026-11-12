using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using ModLoader.Core;
using ModLoader.Sprays;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// Separates the subject (a character, hair included) from its background with a neural network that runs on this PC:
/// SkyTNT's «anime-segmentation» (ISNet, Apache-2.0), made for anime and illustrated characters. Pictures never leave the
/// computer; only the model is downloaded once, from a pinned revision, and checked by its SHA-256.
/// </summary>
public sealed class SubjectSegmenter : IDisposable
{
    public const string FileName = "isnetis.onnx";
    public const long FileSize = 176_069_933;
    public const string Sha256 = "f15622d853e8260172812b657053460e20806f04b9e05147d49af7bed31a6e99";

    /// <summary>The model at a fixed commit of its repository (a later change there never reaches EITOX unchecked).</summary>
    public static readonly Uri Source = new("https://huggingface.co/skytnt/anime-seg/resolve/493cb60893f47441b26ec4fb9a306bce9e342982/isnetis.onnx");

    /// <summary>The network looks at the picture at 1024 × 1024 (the longer side, the rest padded).</summary>
    private const int InputSide = 1024;

    private readonly InferenceSession _session;
    private readonly string _input;
    private readonly object _gate = new();

    private SubjectSegmenter(InferenceSession session)
    {
        _session = session;
        _input = session.InputMetadata.Keys.First();
    }

    public static string ModelPath(AppDataPaths paths) => Path.Combine(paths.Storage, "models", FileName);

    /// <summary>The model is on disk, complete (it was checked by its hash when it was downloaded).</summary>
    public static bool IsInstalled(AppDataPaths paths) => new FileInfo(ModelPath(paths)) is { Exists: true, Length: FileSize };

    public static SubjectSegmenter Open(string path)
    {
        var options = new SessionOptions { GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL };
        return new SubjectSegmenter(new InferenceSession(path, options));
    }

    /// <summary>
    /// Downloads the model to a temporary file, checks its size and SHA-256, and only then puts it in place. A broken or
    /// different download is deleted and reported.
    /// </summary>
    public static async Task DownloadAsync(AppDataPaths paths, IProgress<double>? progress, CancellationToken cancel = default)
    {
        var target = ModelPath(paths);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var part = target + ".part";
        using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("EITOX");
        try
        {
            using (var response = await http.GetAsync(Source, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                await using var input = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
                await using var output = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true);
                using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[1 << 16];
                long done = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
                    sha.AppendData(buffer, 0, read);
                    done += read;
                    progress?.Report(Math.Min(1, (double)done / FileSize));
                }

                var hash = Convert.ToHexStringLower(sha.GetHashAndReset());
                if (done != FileSize || hash != Sha256)
                {
                    throw new ModLoaderException(ErrorCode.InvalidFormat, "El modelo descargado no coincide con el original (tamaño o huella distintos).");
                }
            }

            File.Move(part, target, overwrite: true);
        }
        finally
        {
            if (File.Exists(part))
            {
                File.Delete(part);
            }
        }
    }

    /// <summary>
    /// How much each pixel of <paramref name="image"/> belongs to the subject (0–1, soft along hair and edges), at the
    /// picture's own size. Not thread-safe across calls: one picture at a time.
    /// </summary>
    public float[] Mask(RgbaImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var w = image.Width;
        var h = image.Height;
        var scale = (double)InputSide / Math.Max(w, h);
        var sw = Math.Max(1, (int)Math.Round(w * scale));
        var sh = Math.Max(1, (int)Math.Round(h * scale));
        var resized = ImageOps.Fit(image, sw, sh, FitMode.Stretch);
        var padX = (InputSide - sw) / 2;
        var padY = (InputSide - sh) / 2;

        // RGB in 0–1, channels first, centred on a black square (as the model was trained).
        var tensor = new DenseTensor<float>([1, 3, InputSide, InputSide]);
        var px = resized.Pixels;
        for (var y = 0; y < sh; y++)
        {
            for (var x = 0; x < sw; x++)
            {
                var p = ((y * sw) + x) * 4;
                var a = px[p + 3] / 255f;
                tensor[0, 0, y + padY, x + padX] = px[p] / 255f * a;
                tensor[0, 1, y + padY, x + padX] = px[p + 1] / 255f * a;
                tensor[0, 2, y + padY, x + padX] = px[p + 2] / 255f * a;
            }
        }

        float[] output;
        lock (_gate)
        {
            using var results = _session.Run([NamedOnnxValue.CreateFromTensor(_input, tensor)]);
            output = results[0].AsTensor<float>().ToArray();
        }

        // Back to the picture's size (bilinear, inside the unpadded area).
        var mask = new float[w * h];
        for (var y = 0; y < h; y++)
        {
            var fy = Math.Clamp(((y + 0.5) * sh / h) - 0.5, 0, sh - 1) + padY;
            var y0 = (int)fy;
            var y1 = Math.Min(y0 + 1, padY + sh - 1);
            var ty = (float)(fy - y0);
            for (var x = 0; x < w; x++)
            {
                var fx = Math.Clamp(((x + 0.5) * sw / w) - 0.5, 0, sw - 1) + padX;
                var x0 = (int)fx;
                var x1 = Math.Min(x0 + 1, padX + sw - 1);
                var tx = (float)(fx - x0);
                var top = (output[(y0 * InputSide) + x0] * (1 - tx)) + (output[(y0 * InputSide) + x1] * tx);
                var bottom = (output[(y1 * InputSide) + x0] * (1 - tx)) + (output[(y1 * InputSide) + x1] * tx);
                mask[(y * w) + x] = Math.Clamp((top * (1 - ty)) + (bottom * ty), 0f, 1f);
            }
        }

        return mask;
    }

    public void Dispose() => _session.Dispose();
}
