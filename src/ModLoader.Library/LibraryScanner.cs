using System.Text.Json;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Steam;
using ModLoader.Vpk;

namespace ModLoader.Library;

/// <summary>
/// Builds the mod library from addons/*.vpk and addons/workshop/*.vpk. VPK metadata is cached by
/// (path, size, mtime) so rescans only open new or changed files.
/// </summary>
public sealed class LibraryScanner(AppDataPaths paths, IOperationLog log)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    private sealed record CacheEntry(long Size, DateTime ModifiedUtc, AddonInfo? Info, bool IsValid, List<string> Errors, VersusAssessment? Versus = null);

    private string CacheFile => Path.Combine(paths.Library, "scan-cache.json");

    public IReadOnlyList<ModRecord> Scan(GameInstallation game, IReadOnlyCollection<ulong>? subscribedIds = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);
        var cache = LoadCache();
        var addonList = AddonListFile.Load(game.AddonListPath);
        var subscribed = subscribedIds is null ? [] : new HashSet<ulong>(subscribedIds);
        var records = new List<ModRecord>();
        // The stock paks are only opened when some mod needs a comparison (weapon scripts, maps).
        var stock = new Lazy<StockGameIndex?>(() => StockGameIndex.TryOpen(game));

        foreach (var (file, source) in EnumerateVpks(game))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var fi = new FileInfo(file);
            ulong? workshopId = source == ModSource.Workshop && ulong.TryParse(Path.GetFileNameWithoutExtension(file), out var wid) ? wid : null;
            if (!cache.TryGetValue(file, out var cached) || cached.Size != fi.Length || cached.ModifiedUtc != fi.LastWriteTimeUtc)
            {
                cached = ReadMetadata(file, fi, stock);
                cache[file] = cached;
            }
            else if (cached.IsValid && (cached.Versus is null || cached.Versus.Rules != VersusAssessment.RulesVersion))
            {
                cached = cached with { Versus = Assess(file, stock) };
                cache[file] = cached;
            }

            var record = new ModRecord
            {
                Id = source == ModSource.Workshop ? $"workshop/{fi.Name.ToLowerInvariant()}" : $"local/{fi.Name.ToLowerInvariant()}",
                FileName = fi.Name,
                FullPath = fi.FullName,
                Source = source,
                WorkshopId = workshopId,
                SizeBytes = fi.Length,
                ModifiedUtc = fi.LastWriteTimeUtc,
                Subscribed = workshopId is { } id && subscribed.Contains(id),
                Info = cached.Info,
                IsValid = cached.IsValid,
                Errors = cached.Errors,
                Versus = cached.Versus,
                PreviewPath = FindPreview(file),
            };
            records.Add(record with { EnabledInAddonList = addonList.Get(record.AddonListKey) });
        }

        foreach (var stale in cache.Keys.Where(k => !File.Exists(k)).ToList())
        {
            cache.Remove(stale);
        }

        SaveCache(cache);
        log.Info("library", $"Biblioteca escaneada: {records.Count} mod(s).");
        return records;
    }

    public static IEnumerable<(string File, ModSource Source)> EnumerateVpks(GameInstallation game)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (Directory.Exists(game.AddonsDir))
        {
            foreach (var f in Directory.EnumerateFiles(game.AddonsDir, "*.vpk").Order(StringComparer.OrdinalIgnoreCase))
            {
                yield return (f, ModSource.Local);
            }
        }

        if (Directory.Exists(game.WorkshopDir))
        {
            foreach (var f in Directory.EnumerateFiles(game.WorkshopDir, "*.vpk").Order(StringComparer.OrdinalIgnoreCase))
            {
                yield return (f, ModSource.Workshop);
            }
        }
    }

    /// <summary>Workshop items get &lt;id&gt;.jpg next to the VPK; local mods may ship &lt;name&gt;.jpg.</summary>
    private static string? FindPreview(string vpk)
    {
        var jpg = Path.ChangeExtension(vpk, ".jpg");
        return File.Exists(jpg) ? jpg : null;
    }

    private CacheEntry ReadMetadata(string file, FileInfo fi, Lazy<StockGameIndex?> stock)
    {
        try
        {
            var archive = VpkArchive.Open(file);
            var validation = VpkValidator.Validate(file);
            var versus = validation.IsValid ? Classify(archive, stock) : null;
            return new CacheEntry(fi.Length, fi.LastWriteTimeUtc, AddonInfo.Read(archive), validation.IsValid, [.. validation.Errors], versus);
        }
        catch (Exception ex) when (ex is ModLoaderException or IOException or UnauthorizedAccessException)
        {
            log.Warn("library", $"No se pudo leer {fi.Name}: {ex.Message}");
            return new CacheEntry(fi.Length, fi.LastWriteTimeUtc, null, false, [ex.Message]);
        }
    }

    private VersusAssessment? Assess(string file, Lazy<StockGameIndex?> stock)
    {
        try
        {
            return Classify(VpkArchive.Open(file), stock);
        }
        catch (Exception ex) when (ex is ModLoaderException or IOException or UnauthorizedAccessException)
        {
            log.Warn("library", $"No se pudo clasificar {Path.GetFileName(file)}: {ex.Message}");
            return null;
        }
    }

    private static VersusAssessment Classify(VpkArchive archive, Lazy<StockGameIndex?> stock) =>
        VersusClassifier.Classify(archive, NeedsStock(archive) ? stock.Value : null);

    private static bool NeedsStock(VpkArchive archive) =>
        archive.Entries.Any(e => VersusClassifier.IsGameplayScript(e.Path) || e.Path.EndsWith(".bsp", StringComparison.Ordinal));

    private Dictionary<string, CacheEntry> LoadCache()
    {
        try
        {
            if (File.Exists(CacheFile) && JsonSerializer.Deserialize<Dictionary<string, CacheEntry>>(File.ReadAllText(CacheFile), Json) is { } c)
            {
                return new Dictionary<string, CacheEntry>(c, StringComparer.OrdinalIgnoreCase);
            }
        }
        catch (JsonException ex)
        {
            log.Warn("library", $"Caché de escaneo descartada: {ex.Message}");
        }

        return new Dictionary<string, CacheEntry>(StringComparer.OrdinalIgnoreCase);
    }

    private void SaveCache(Dictionary<string, CacheEntry> cache) =>
        AtomicFile.WriteAllText(CacheFile, JsonSerializer.Serialize(cache, Json));
}
