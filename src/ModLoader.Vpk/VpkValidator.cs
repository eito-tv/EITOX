using ModLoader.Core;

namespace ModLoader.Vpk;

public sealed record VpkValidationResult(bool IsValid, int EntryCount, IReadOnlyList<string> Errors)
{
    public static VpkValidationResult Failed(string error) => new(false, 0, [error]);
}

/// <summary>Detects truncated downloads, broken trees and corrupted data before a VPK is installed.</summary>
public static class VpkValidator
{
    /// <param name="verifyCrc">Reads every byte and compares CRC-32; slower but detects silent corruption.</param>
    /// <param name="progress">With <paramref name="verifyCrc"/>: bytes checked so far.</param>
    public static VpkValidationResult Validate(string path, bool verifyCrc = false, IProgress<long>? progress = null, CancellationToken cancellationToken = default)
    {
        long checkedBytes = 0;
        VpkArchive archive;
        try
        {
            archive = VpkArchive.Open(path);
        }
        catch (ModLoaderException ex)
        {
            return VpkValidationResult.Failed(ex.Message);
        }
        catch (IOException ex)
        {
            return VpkValidationResult.Failed($"No se pudo leer '{Path.GetFileName(path)}': {ex.Message}");
        }

        var errors = new List<string>();
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entry.IsInDirFile && archive.DataStart + entry.EntryOffset + entry.EntryLength > archive.FileLength)
            {
                errors.Add($"'{entry.Path}' apunta más allá del final del archivo (descarga incompleta).");
                continue;
            }

            if (!entry.IsInDirFile && !File.Exists(archive.GetArchivePath(entry.ArchiveIndex)))
            {
                errors.Add($"Falta el archivo de datos '{Path.GetFileName(archive.GetArchivePath(entry.ArchiveIndex))}'.");
                continue;
            }

            if (verifyCrc)
            {
                var crc = new Crc32();
                try
                {
                    archive.CopyEntryTo(entry, Stream.Null, crc);
                }
                catch (Exception ex) when (ex is IOException or ModLoaderException)
                {
                    errors.Add($"'{entry.Path}': {ex.Message}");
                    continue;
                }

                if (crc.Value != entry.Crc)
                {
                    errors.Add($"CRC incorrecto en '{entry.Path}'.");
                }

                checkedBytes += entry.TotalLength;
                progress?.Report(checkedBytes);
            }

            if (errors.Count >= 50)
            {
                errors.Add("Demasiados errores; se detiene la validación.");
                break;
            }
        }

        return new VpkValidationResult(errors.Count == 0, archive.Entries.Count, errors);
    }
}
