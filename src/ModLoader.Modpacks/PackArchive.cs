using System.IO.Compression;
using System.Text.Json;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Vpk;

namespace ModLoader.Modpacks;

/// <summary>modloader.json inside a .mlpack (ZIP). Version 1.</summary>
public sealed class PackManifest
{
    public const string FileName = "modloader.json";
    public const string FormatId = "modloader-pack";
    public const int CurrentVersion = 1;

    public string Format { get; init; } = FormatId;
    public int Version { get; init; } = CurrentVersion;
    public required string Name { get; init; }
    public string? Author { get; init; }
    public string? Description { get; init; }
    public LoadMode Mode { get; init; } = LoadMode.Addons;
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.Now;
    public List<PackMod> Mods { get; init; } = [];
}

/// <summary>A mod entry. When Included, the VPK is stored at mods/&lt;FileName&gt; and must match Sha256 and Size.</summary>
public sealed record PackMod(string FileName, ulong? WorkshopId, string? Title, bool Included, string? Sha256, long? Size);

public sealed record PackValidation(bool IsValid, IReadOnlyList<string> Errors, PackManifest? Manifest);

public sealed record PackImport(Profile Profile, IReadOnlyList<string> ExtractedVpks, PackManifest Manifest);

/// <summary>Export/import of .mlpack files with strict validation before anything is extracted.</summary>
public static class PackArchive
{
    public const string Extension = ".mlpack";
    private const long MaxManifestBytes = 1024 * 1024;
    private const long MaxTotalBytes = 16L * 1024 * 1024 * 1024;
    private const int MaxEntries = 2000;
    private const long MaxCoverBytes = 16L * 1024 * 1024;

    /// <param name="coverPath">The package's cover, stored as preview.png/jpg so an import keeps it.</param>
    public static void Export(Profile profile, IEnumerable<ModRecord> library, string outputPath, bool includeVpks, string? coverPath = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var resolved = ProfileStore.Resolve(profile, library);
        if (includeVpks && resolved.Missing.Count > 0)
        {
            throw new ModLoaderException(ErrorCode.NotFound, $"Faltan {resolved.Missing.Count} mod(s) en disco; no se pueden incluir.");
        }

        var mods = new List<PackMod>();
        foreach (var r in profile.Mods)
        {
            var present = resolved.Present.FirstOrDefault(r.Matches);
            var include = includeVpks && present is not null;
            mods.Add(new PackMod(present?.FileName ?? r.FileName, r.WorkshopId, r.Title,
                include, include ? AtomicFile.Sha256(present!.FullPath) : r.Sha256, present?.SizeBytes ?? r.Size));
        }

        var manifest = new PackManifest
        {
            Name = profile.Name,
            Author = profile.Author,
            Description = profile.Description,
            Mode = profile.Mode,
            Mods = mods,
        };

        AtomicFile.Write(outputPath, stream =>
        {
            using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
            var entry = zip.CreateEntry(PackManifest.FileName, CompressionLevel.Optimal);
            using (var w = entry.Open())
            {
                JsonSerializer.Serialize(w, manifest, ProfileStore.Json);
            }

            foreach (var m in mods.Where(m => m.Included))
            {
                var src = resolved.Present.First(p => string.Equals(p.FileName, m.FileName, StringComparison.OrdinalIgnoreCase));
                zip.CreateEntryFromFile(src.FullPath, $"mods/{m.FileName}", CompressionLevel.Fastest);
            }

            if (coverPath is not null && File.Exists(coverPath))
            {
                var ext = string.Equals(Path.GetExtension(coverPath), ".png", StringComparison.OrdinalIgnoreCase) ? "png" : "jpg";
                zip.CreateEntryFromFile(coverPath, $"preview.{ext}", CompressionLevel.Fastest);
            }
        });
    }

    /// <summary>Checks structure, paths, sizes, manifest and every included VPK (hash + CRC) without extracting to the game.</summary>
    public static PackValidation Validate(string packPath)
    {
        var errors = new List<string>();
        try
        {
            using var zip = ZipFile.OpenRead(packPath);
            if (zip.Entries.Count > MaxEntries)
            {
                return Fail("El paquete contiene demasiadas entradas.");
            }

            long total = 0;
            foreach (var e in zip.Entries)
            {
                total += e.Length;
                if (!PathGuard.IsSafeRelativeEntry(e.FullName))
                {
                    errors.Add($"Ruta insegura en el paquete: '{e.FullName}'.");
                }
                else if (!IsAllowedEntry(e.FullName))
                {
                    errors.Add($"Archivo no permitido en el paquete: '{e.FullName}'.");
                }
            }

            if (total > MaxTotalBytes)
            {
                errors.Add("El contenido descomprimido supera el límite permitido.");
            }

            var manifestEntry = zip.GetEntry(PackManifest.FileName);
            if (manifestEntry is null || manifestEntry.Length > MaxManifestBytes)
            {
                return Fail("Falta modloader.json o es demasiado grande.");
            }

            PackManifest? manifest;
            using (var s = manifestEntry.Open())
            {
                manifest = JsonSerializer.Deserialize<PackManifest>(s, ProfileStore.Json);
            }

            if (manifest is null || manifest.Format != PackManifest.FormatId)
            {
                return Fail("modloader.json no tiene el formato de un paquete de EITOX.");
            }

            if (manifest.Version > PackManifest.CurrentVersion)
            {
                return Fail($"El paquete usa la versión {manifest.Version}, más nueva que la soportada ({PackManifest.CurrentVersion}).");
            }

            if (string.IsNullOrWhiteSpace(manifest.Name) || manifest.Mods.Count == 0)
            {
                errors.Add("El manifiesto no tiene nombre o no lista mods.");
            }
            else if (!ProfileStore.IsValidName(manifest.Name))
            {
                errors.Add("El nombre del paquete no es válido (comillas, caracteres de control o \\ al final).");
            }

            foreach (var m in manifest.Mods)
            {
                if (!PathGuard.IsSafeRelativeEntry(m.FileName) || m.FileName.Contains('/', StringComparison.Ordinal) || m.FileName.Contains('\\', StringComparison.Ordinal)
                    || !m.FileName.EndsWith(".vpk", StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add($"Nombre de mod no válido: '{m.FileName}'.");
                    continue;
                }

                if (!m.Included)
                {
                    continue;
                }

                var vpkEntry = zip.GetEntry($"mods/{m.FileName}");
                if (vpkEntry is null)
                {
                    errors.Add($"Falta mods/{m.FileName} en el paquete.");
                }
                else if (m.Size is { } size && vpkEntry.Length != size)
                {
                    errors.Add($"Tamaño incorrecto de {m.FileName}.");
                }
                else if (m.Sha256 is null)
                {
                    errors.Add($"{m.FileName} no declara su SHA-256.");
                }
            }

            return new PackValidation(errors.Count == 0, errors, manifest);
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or IOException)
        {
            return Fail($"El archivo no es un paquete válido: {ex.Message}");
        }

        static PackValidation Fail(string error) => new(false, [error], null);
    }

    /// <summary>Validates, extracts included VPKs to ModLoader storage (never to the game) and verifies hash + CRC.</summary>
    public static PackImport Import(string packPath, ProfileStore profiles, AppDataPaths paths)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        ArgumentNullException.ThrowIfNull(paths);
        var validation = Validate(packPath);
        if (!validation.IsValid)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, string.Join(" ", validation.Errors));
        }

        var manifest = validation.Manifest!;
        var name = profiles.UniqueName(manifest.Name);
        var storage = Path.Combine(paths.Storage, "packs", PathGuard.ToSafeFileName(name));
        Directory.CreateDirectory(storage);
        var extracted = new List<string>();
        using (var zip = ZipFile.OpenRead(packPath))
        {
            foreach (var m in manifest.Mods.Where(m => m.Included))
            {
                var target = PathGuard.EnsureWithin(storage, m.FileName);
                zip.GetEntry($"mods/{m.FileName}")!.ExtractToFile(target, overwrite: false);
                if (AtomicFile.Sha256(target) != m.Sha256 || !VpkValidator.Validate(target, verifyCrc: true).IsValid)
                {
                    foreach (var f in extracted.Append(target))
                    {
                        File.Delete(f);
                    }

                    throw new ModLoaderException(ErrorCode.IntegrityMismatch, $"{m.FileName} no supera la verificación de integridad.");
                }

                extracted.Add(target);
            }
        }

        var profile = new Profile
        {
            Name = name,
            Author = manifest.Author,
            Description = manifest.Description,
            Mode = manifest.Mode,
            Mods = [.. manifest.Mods.Select(m => new ModRef(m.FileName, m.WorkshopId, m.Title, m.Sha256, m.Size))],
        };
        profiles.Create(profile);
        using (var zip = ZipFile.OpenRead(packPath))
        {
            if ((zip.GetEntry("preview.png") ?? zip.GetEntry("preview.jpg")) is { Length: <= MaxCoverBytes } cover)
            {
                using var s = cover.Open();
                profiles.SetCover(profile, s, "." + cover.Name.Split('.')[^1]);
            }
        }

        return new PackImport(profile, extracted, manifest);
    }

    private static bool IsAllowedEntry(string name) =>
        name == PackManifest.FileName
        || name is "preview.png" or "preview.jpg"
        || (name.StartsWith("mods/", StringComparison.Ordinal) && name.Count(c => c == '/') == 1 && name.EndsWith(".vpk", StringComparison.OrdinalIgnoreCase));
}
