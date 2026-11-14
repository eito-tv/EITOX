using System.Globalization;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Vpk;

namespace ModLoader.Install;

public sealed record DownloadProgress(long Received, long? Total);

/// <summary>
/// Downloads a Workshop item from the official file_url (HTTPS only) into ModLoader's storage and proves it:
/// exact declared size, VPK structure and every entry CRC. Only then is it handed to the install engine.
/// </summary>
public sealed class WorkshopDownloader(HttpClient http, AppDataPaths paths, IOperationLog log)
{
    public async Task<string> DownloadAsync(WorkshopDetails details, IProgress<DownloadProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(details);
        if (details.FileUrl is null || !details.FileUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            throw new ModLoaderException(ErrorCode.Unsupported, $"El elemento {details.Id} no ofrece descarga directa oficial. Suscríbete desde Steam.");
        }

        if (details.FileSize is not > 0)
        {
            throw new ModLoaderException(ErrorCode.IntegrityMismatch, "La Web API no declara el tamaño del archivo; no se puede verificar la descarga.");
        }

        var dir = Path.Combine(paths.Storage, "downloads");
        Directory.CreateDirectory(dir);
        var final = Path.Combine(dir, $"{details.Id.ToString(CultureInfo.InvariantCulture)}.vpk");
        var part = final + ".part";

        using (var response = await http.GetAsync(new Uri(details.FileUrl), HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
        {
            response.EnsureSuccessStatusCode();
            await using var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using var output = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true);
            var buffer = new byte[1 << 16];
            long received = 0;
            int read;
            while ((read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                received += read;
                if (received > details.FileSize)
                {
                    break;
                }

                await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                progress?.Report(new DownloadProgress(received, details.FileSize));
            }
        }

        var actual = new FileInfo(part).Length;
        if (actual != details.FileSize)
        {
            File.Delete(part);
            throw new ModLoaderException(ErrorCode.IntegrityMismatch, $"Tamaño descargado {actual} distinto del declarado {details.FileSize}.");
        }

        var validation = VpkValidator.Validate(part, verifyCrc: true, cancellationToken: cancellationToken);
        if (!validation.IsValid)
        {
            File.Delete(part);
            throw new ModLoaderException(ErrorCode.IntegrityMismatch, "La descarga no es un VPK válido: " + string.Join("; ", validation.Errors));
        }

        File.Move(part, final, overwrite: true);
        log.Info("download", $"Descargado y verificado {details.Id} ({actual} bytes).");
        return final;
    }
}
