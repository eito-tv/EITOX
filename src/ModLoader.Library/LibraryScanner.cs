using System.Text.Json;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Steam;
using ModLoader.Vpk;

namespace ModLoader.Library;

/// <summary>How far a scan is, in mods.</summary>
public readonly record struct ScanProgress(int Done, int Total);

/// <summary>
/// Builds the mod library from addons/*.vpk and addons/workshop/*.vpk. VPK metadata is cached by
/// (path, size, mtime) so rescans only open new or changed files.
/// </summary>
public sealed class LibraryScanner(AppDataPaths paths, IOperationLog log)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    private sealed record CacheEntry(long Size, DateTime ModifiedUtc, AddonInfo? Info, bool IsValid, List<string> Errors, VersusAssessment? Versus = null,
        LocalResourceAssessment? Local = null);

    /// <summary>A scan tells how far it is about this many times, whatever the number of mods.</summary>
    private const int ProgressSteps = 50;

    private string CacheFile => Path.Combine(paths.Library, "scan-cache.json");

    public IReadOnlyList<ModRecord> Scan(GameInstallation game, IReadOnlyCollection<ulong>? subscribedIds = null, IProgress<ScanProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);
        var cache = LoadCache();
        var addonList = AddonListFile.Load(game.AddonListPath);
        var subscribed = subscribedIds is null ? [] : new HashSet<ulong>(subscribedIds);
        // The stock paks are only opened when some mod needs a comparison (weapon scripts, maps). Lazy<T> is thread-safe.
        var stock = new Lazy<StockGameIndex?>(() => StockGameIndex.TryOpen(game));
        bool InGame(string path) => File.Exists(Path.Combine(game.GameDir, path)) || File.Exists(Path.Combine(game.Root, "update", path)) || stock.Value?.Contains(path) == true;

        // Every VPK is read on its own (open the tree, validate, classify, pull the preview), so the files are processed in
        // parallel; nothing shared is written meanwhile (the cache is only read here and updated afterwards, in file order).
        var files = EnumerateVpks(game).ToList();
        var scanned = new (ModRecord Record, CacheEntry Entry)[files.Count];
        var (done, told) = (0, new Lock());
        progress?.Report(new ScanProgress(0, files.Count));
        var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount), CancellationToken = cancellationToken };
        try
        {
            Parallel.For(0, files.Count, options, i =>
            {
                var (file, source) = files[i];
                var fi = new FileInfo(file);
                ulong? workshopId = WorkshopIdFromName(file, source);
                if (!cache.TryGetValue(file, out var cached) || cached.Size != fi.Length || cached.ModifiedUtc != fi.LastWriteTimeUtc)
                {
                    cached = ReadMetadata(file, fi, stock, InGame);
                }
                else if (cached.IsValid && (cached.Versus is null || cached.Versus.Rules != VersusAssessment.RulesVersion))
                {
                    cached = cached with { Versus = Assess(file, stock), Local = AssessLocal(file, InGame) };
                }
                else if (cached.IsValid && (cached.Local is null || cached.Local.Rules != LocalResourceAssessment.RulesVersion))
                {
                    cached = cached with { Local = AssessLocal(file, InGame) };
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
                    LocalResources = cached.Local,
                    PreviewPath = FindPreview(file) ?? ExtractPreview(file, cached.Info),
                };
                scanned[i] = (record with { EnabledInAddonList = addonList.Get(record.AddonListKey) }, cached);
                if (progress is not null)
                {
                    lock (told)
                    {
                        // One at a time, so the count never goes back.
                        if (++done % Math.Max(1, files.Count / ProgressSteps) == 0 || done == files.Count)
                        {
                            progress.Report(new ScanProgress(done, files.Count));
                        }
                    }
                }
            });
        }
        catch (AggregateException ex) when (ex.InnerExceptions.Count > 0)
        {
            // Callers expect the same exceptions as before (cancellation, I/O), not the parallel loop's wrapper.
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerExceptions[0]).Throw();
        }

        var records = new List<ModRecord>(files.Count);
        for (var i = 0; i < files.Count; i++)
        {
            cache[files[i].File] = scanned[i].Entry;
            records.Add(scanned[i].Record);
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
            // EITOX's own addons (the menu icons) are not mods of the library: a package must never switch them off.
            foreach (var f in Directory.EnumerateFiles(game.AddonsDir, "*.vpk").Where(f => !EitoxAddons.IsOwn(f)).Order(StringComparer.OrdinalIgnoreCase))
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

    /// <summary>
    /// Workshop items are named by their id. A local file with the same kind of name (a Workshop item installed by hand)
    /// keeps the id, so its official title and image can be shown and a second copy of it can be recognised.
    /// </summary>
    public static ulong? WorkshopIdFromName(string file, ModSource source)
    {
        ArgumentNullException.ThrowIfNull(file);
        var name = Path.GetFileNameWithoutExtension(file);
        return ulong.TryParse(name, out var id) && (source == ModSource.Workshop || (name.Length >= 6 && id >= 100000)) ? id : null;
    }

    /// <summary>
    /// What sits in addons/ but is not a mod EITOX can read: folders and renamed or disabled VPKs (for example ".vpk.disabled"
    /// or another tool's hidden copies). Reported so nothing installed by hand goes unnoticed; never touched.
    /// </summary>
    public static IReadOnlyList<(string Path, string Reason)> FindUnsupported(GameInstallation game)
    {
        ArgumentNullException.ThrowIfNull(game);
        var found = new List<(string, string)>();
        if (!Directory.Exists(game.AddonsDir))
        {
            return found;
        }

        foreach (var dir in Directory.EnumerateDirectories(game.AddonsDir).Where(d => !Path.GetFileName(d).Equals("workshop", StringComparison.OrdinalIgnoreCase)))
        {
            found.Add((dir, "Es una carpeta, no un archivo VPK: EITOX no puede analizarla ni añadirla al paquete."));
        }

        foreach (var folder in new[] { game.AddonsDir, game.WorkshopDir }.Where(Directory.Exists))
        {
            foreach (var f in Directory.EnumerateFiles(folder).Where(f => Path.GetFileName(f).Contains(".vpk", StringComparison.OrdinalIgnoreCase)
                         && !f.EndsWith(".vpk", StringComparison.OrdinalIgnoreCase)))
            {
                found.Add((f, "VPK renombrado o desactivado (no termina en .vpk): el juego no lo carga."));
            }
        }

        return found;
    }

    /// <summary>The image packed inside the VPK (addonimage.jpg/png), copied once to EITOX's cache for mods without one beside them.</summary>
    private string? ExtractPreview(string vpk, AddonInfo? info)
    {
        if (info?.PreviewEntry is not { } entryName)
        {
            return null;
        }

        var key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(vpk.ToLowerInvariant())))[..24];
        var target = Path.Combine(paths.Cache, "previews", key + Path.GetExtension(entryName));
        if (File.Exists(target) && File.GetLastWriteTimeUtc(target) >= File.GetLastWriteTimeUtc(vpk))
        {
            return target;
        }

        try
        {
            var archive = VpkArchive.Open(vpk);
            if (archive.Find(entryName) is not { } entry)
            {
                return null;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            AtomicFile.WriteAllBytes(target, archive.ReadEntry(entry, VpkArchive.MaxImageBytes));
            return target;
        }
        catch (Exception ex) when (ex is ModLoaderException or IOException or UnauthorizedAccessException)
        {
            log.Warn("library", $"No se pudo extraer la imagen de {Path.GetFileName(vpk)}: {ex.Message}");
            return null;
        }
    }

    /// <summary>Workshop items get &lt;id&gt;.jpg next to the VPK; local mods may ship &lt;name&gt;.jpg.</summary>
    private static string? FindPreview(string vpk)
    {
        var jpg = Path.ChangeExtension(vpk, ".jpg");
        return File.Exists(jpg) ? jpg : null;
    }

    private CacheEntry ReadMetadata(string file, FileInfo fi, Lazy<StockGameIndex?> stock, Func<string, bool> inGame)
    {
        try
        {
            var archive = VpkArchive.Open(file);
            var validation = VpkValidator.Validate(file);
            var versus = validation.IsValid ? Classify(archive, stock) : null;
            var local = validation.IsValid ? LocalResourceClassifier.Classify(archive.Entries.Select(e => e.Path), inGame) : null;
            return new CacheEntry(fi.Length, fi.LastWriteTimeUtc, AddonInfo.Read(archive), validation.IsValid, [.. validation.Errors], versus, local);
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

    private LocalResourceAssessment? AssessLocal(string file, Func<string, bool> inGame)
    {
        try
        {
            return LocalResourceClassifier.Classify(VpkArchive.Open(file).Entries.Select(e => e.Path), inGame);
        }
        catch (Exception ex) when (ex is ModLoaderException or IOException or UnauthorizedAccessException)
        {
            log.Warn("library", $"No se pudo comprobar si {Path.GetFileName(file)} se puede instalar como local: {ex.Message}");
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
