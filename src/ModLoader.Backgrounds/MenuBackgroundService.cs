using System.Globalization;
using System.Text.Json;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Backgrounds;

public enum MenuBackgroundState
{
    /// <summary>The game's own backgrounds (five different videos); EITOX has not applied one.</summary>
    Original,

    /// <summary>The background EITOX applied is in place.</summary>
    Applied,

    /// <summary>EITOX applied one, but the files changed since (Steam's «Verificar integridad» or an update put the originals back).</summary>
    Replaced,

    /// <summary>The five files are one and the same video that EITOX did not apply (another mod, or copied by hand).</summary>
    Foreign,

    /// <summary>An apply was cut off midway (a crash or power loss): leftover copies are put back before the next change.</summary>
    Interrupted,

    /// <summary>The game has no left4dead2\media folder.</summary>
    MissingMediaFolder,
}

public sealed record MenuBackgroundStatus(
    MenuBackgroundState State,
    string? SourceName,
    DateTimeOffset? AppliedAt,
    long? AppliedBytes,
    bool HasOriginalBackup,
    bool CanReapply);

public enum MenuBackgroundRestore
{
    Restored,

    /// <summary>EITOX never saw the original files (no backup): Steam's «Verificar integridad de los archivos» brings them back.</summary>
    NoBackup,
}

/// <summary>One background the player chose: the converted .bik, the name of the file it came from and, when there is one, a small picture of it.</summary>
/// <param name="Place">Which of the five squares of the page it is in (0–4).</param>
public sealed record MenuBackgroundSource(string BikPath, string SourceName, string? Still = null, int? Place = null);

/// <summary>A background EITOX applied: its hash, size, origin and the name of its stored copy.</summary>
public sealed record AppliedMenuBackgroundFile(string Sha256, long Size, string SourceName, string StoredName, int? Place = null);

/// <summary>What EITOX applied, so it can tell later whether the files are still its own.</summary>
public sealed class AppliedMenuBackground
{
    /// <summary>Hash of the first background (the only one before several backgrounds existed).</summary>
    public required string Sha256 { get; init; }

    /// <summary>Size of the largest background.</summary>
    public required long Size { get; init; }

    /// <summary>The names of the chosen files, for the page.</summary>
    public required string SourceName { get; init; }
    public required DateTimeOffset AppliedAt { get; init; }

    /// <summary>The chosen backgrounds (empty in a record from before several backgrounds: then it is one, <see cref="Sha256"/>).</summary>
    public List<AppliedMenuBackgroundFile> Sources { get; init; } = [];

    /// <summary>For each of the five files, the index in <see cref="Sources"/> of the background it holds.</summary>
    public List<int> Assignment { get; init; } = [];

    /// <summary>The background each of the five files should hold.</summary>
    internal AppliedMenuBackgroundFile Expected(int target) =>
        Sources.Count == 0
            ? new AppliedMenuBackgroundFile(Sha256, Size, SourceName, MenuBackgroundService.LegacyStoredName)
            : Sources[Assignment.Count > target ? Assignment[target] : target % Sources.Count];

    /// <summary>The chosen backgrounds, also for a record from before several backgrounds.</summary>
    internal IReadOnlyList<AppliedMenuBackgroundFile> AllSources =>
        Sources.Count == 0 ? [Expected(0)] : Sources;

    /// <summary>Size and write time of each file right after applying: a quick check before hashing.</summary>
    public List<MenuBackgroundStamp> Stamps { get; init; } = [];

    /// <summary>The files' stamps when the user said «Ahora no» to re-applying, so EITOX does not ask again for the same files.</summary>
    public string? DismissedFor { get; set; }
}

public sealed record MenuBackgroundStamp(string Path, long Size, long LastWriteUtcTicks);

/// <summary>
/// The background of L4D2's menus: the Bink videos left4dead2\media\l4d2_background01.bik to 05.bik. The game picks one of the
/// five when it starts, so the player's backgrounds (one to five) are shared out over the five names: with fewer than five,
/// they repeat, and the game only ever shows the player's own. Only these five files are ever written. The game's own files are
/// backed up once (the first time EITOX replaces them, and only when they look like the game's: five different videos), every
/// write goes through a copy next to the file and a swap that can be undone, and «Volver al fondo original» puts the backup
/// back and checks every hash.
/// </summary>
public sealed class MenuBackgroundService
{
    public const int FileCount = 5;

    /// <summary>The Bink revision of the game's own backgrounds; L4D2's player (binkw32 1.99r) does not read newer Bink 1 files.</summary>
    public const char NewestBinkRevision = 'i';

    private const string PreviousSuffix = ".eitox-prev";
    private const string StagedSuffix = ".eitox-new";
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private readonly GameInstallation _game;
    private readonly AppDataPaths _paths;
    private readonly BackupStore _backups;
    private readonly Func<bool> _isGameRunning;
    private readonly IOperationLog _log;

    public MenuBackgroundService(GameInstallation game, AppDataPaths paths, BackupStore backups, Func<bool> isGameRunning, IOperationLog log)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(backups);
        ArgumentNullException.ThrowIfNull(isGameRunning);
        _game = game;
        _paths = paths;
        _backups = backups;
        _isGameRunning = isGameRunning;
        _log = log;
    }

    public static IReadOnlyList<string> FileNames { get; } =
        [.. Enumerable.Range(1, FileCount).Select(i => string.Create(CultureInfo.InvariantCulture, $"l4d2_background{i:D2}.bik"))];

    public string MediaDir => Path.Combine(_game.GameDir, "media");

    public IReadOnlyList<string> Targets => [.. FileNames.Select(n => Path.Combine(MediaDir, n))];

    /// <summary>The name of the stored copy in a record from before several backgrounds.</summary>
    internal const string LegacyStoredName = "applied.bik";

    private string StoreDir => Path.Combine(_paths.Storage, "menu-background");

    /// <summary>Copy of the <paramref name="index"/>th applied background, to apply it again after Steam restores the originals.</summary>
    public string StoredCopy(int index) => Path.Combine(StoreDir, string.Create(CultureInfo.InvariantCulture, $"applied-{index + 1}.bik"));

    /// <summary>The copy of the first applied background.</summary>
    public string StoredCopyPath => StoredCopy(0);

    /// <summary>
    /// The backgrounds last put in the menu, from their copies, to show them and to keep them when another is added. One applied as
    /// a ready .bik, or by an earlier version, has no picture.
    /// </summary>
    public IReadOnlyList<MenuBackgroundSource> InMenu => [.. (LoadState()?.AllSources ?? []).Select((s, i) =>
    {
        var stored = Path.Combine(StoreDir, s.StoredName);
        return new MenuBackgroundSource(stored, s.SourceName, File.Exists(StillOf(stored)) ? StillOf(stored) : null, s.Place ?? i);
    })];

    private static string StillOf(string stored) => Path.ChangeExtension(stored, ".png");

    private string StatePath => Path.Combine(_paths.Config, "menu-background.json");

    public MenuBackgroundStatus GetStatus()
    {
        var state = LoadState();
        var hasBackup = FindOriginalBackup() is not null;
        var canReapply = state is not null && state.AllSources.All(s => File.Exists(Path.Combine(StoreDir, s.StoredName)));
        MenuBackgroundStatus Make(MenuBackgroundState s) =>
            new(s, state?.SourceName, state?.AppliedAt, state?.Size, hasBackup, canReapply);

        if (!Directory.Exists(MediaDir))
        {
            return Make(MenuBackgroundState.MissingMediaFolder);
        }

        if (Targets.Any(t => File.Exists(t + PreviousSuffix)))
        {
            return Make(MenuBackgroundState.Interrupted);
        }

        if (state is not null)
        {
            return Make(IsApplied(state) ? MenuBackgroundState.Applied : MenuBackgroundState.Replaced);
        }

        return Make(LooksLikeOneVideo() ? MenuBackgroundState.Foreign : MenuBackgroundState.Original);
    }

    /// <summary>True when EITOX applied a background, Steam put the originals back, and the user has not said «Ahora no» to these files.</summary>
    public bool ShouldOfferReapply()
    {
        var status = GetStatus();
        return status is { State: MenuBackgroundState.Replaced, CanReapply: true } && LoadState()?.DismissedFor != StampKey();
    }

    /// <summary>«Ahora no»: do not offer to re-apply again until the files change once more.</summary>
    public void DismissReapply()
    {
        if (LoadState() is { } state)
        {
            state.DismissedFor = StampKey();
            SaveState(state);
        }
    }

    /// <summary>Writes <paramref name="bikPath"/> as the five menu backgrounds. The game must be closed.</summary>
    public void Apply(string bikPath, string sourceName, IProgress<double>? progress = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bikPath);
        Apply([new MenuBackgroundSource(bikPath, sourceName)], progress);
    }

    /// <summary>
    /// Writes one to five backgrounds over the five menu files: file <c>i</c> gets background <c>i mod n</c>, so the game only
    /// shows the player's ones. The game must be closed.
    /// </summary>
    public void Apply(IReadOnlyList<MenuBackgroundSource> sources, IProgress<double>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(sources);
        if (sources.Count is 0 or > FileCount)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, $"Elige de 1 a {FileCount} fondos.");
        }

        EnsureGameClosed();
        foreach (var source in sources)
        {
            ValidateBink(source.BikPath);
        }

        if (!Directory.Exists(MediaDir))
        {
            throw new ModLoaderException(ErrorCode.NotFound, $"No se encontró la carpeta de fondos del juego ({MediaDir}).");
        }

        RecoverInterrupted();
        var state = LoadState();
        var targets = Targets;

        // Back up the game's own files once. A background EITOX applied, or one video under the five names (another mod), is
        // not «the original»: backing it up would make «Volver al fondo original» bring back a mod instead of the game's files.
        var ours = state is not null && targets.Select((t, i) => File.Exists(t) && AtomicFile.Sha256(t) == state.Expected(i).Sha256).All(x => x);
        if (!ours && !LooksLikeOneVideo())
        {
            _backups.EnsureBaseline(targets);
        }
        else if (!ours)
        {
            _log.Warn("menu-background", "Los fondos actuales no parecen los del juego (son el mismo video): no se guardan como originales.");
        }

        // Kept first, so the backgrounds can be applied again after Steam restores the originals.
        Directory.CreateDirectory(StoreDir);
        var applied = new List<AppliedMenuBackgroundFile>();
        var chosen = sources.Select(SetApart).ToList();
        for (var k = 0; k < chosen.Count; k++)
        {
            var source = chosen[k];
            var stored = StoredCopy(k);
            if (!string.Equals(Path.GetFullPath(source.BikPath), Path.GetFullPath(stored), StringComparison.OrdinalIgnoreCase))
            {
                AtomicFile.Write(stored, output =>
                {
                    using var input = File.OpenRead(source.BikPath);
                    input.CopyTo(output);
                });
            }

            KeepStill(source.Still, StillOf(stored));
            applied.Add(new AppliedMenuBackgroundFile(AtomicFile.Sha256(stored), new FileInfo(stored).Length, source.SourceName, Path.GetFileName(stored), source.Place));
        }

        foreach (var apart in Directory.EnumerateFiles(StoreDir, "*" + ApartSuffix))
        {
            File.Delete(apart);
        }

        foreach (var old in Directory.EnumerateFiles(StoreDir, "*.bik"))
        {
            if (!applied.Any(a => string.Equals(a.StoredName, Path.GetFileName(old), StringComparison.OrdinalIgnoreCase)))
            {
                File.Delete(old);
                File.Delete(StillOf(old));
            }
        }

        var assignment = Enumerable.Range(0, targets.Count).Select(i => i % sources.Count).ToList();
        var step = 0;
        var steps = targets.Count * 2 + 1;
        void Advance() => progress?.Report(++step / (double)steps);

        for (var i = 0; i < targets.Count; i++)
        {
            using (var input = File.OpenRead(StoredCopy(assignment[i])))
            using (var output = new FileStream(targets[i] + StagedSuffix, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            {
                input.CopyTo(output);
                output.Flush(flushToDisk: true);
            }

            Advance();
        }

        try
        {
            foreach (var target in targets)
            {
                if (File.Exists(target))
                {
                    AtomicFile.ClearReadOnly(target);
                    File.Move(target, target + PreviousSuffix, overwrite: true);
                }

                File.Move(target + StagedSuffix, target);
                Advance();
            }

            for (var i = 0; i < targets.Count; i++)
            {
                if (AtomicFile.Sha256(targets[i]) != applied[assignment[i]].Sha256)
                {
                    throw new ModLoaderException(ErrorCode.IntegrityMismatch, $"El fondo escrito en '{targets[i]}' no coincide con el archivo convertido.");
                }
            }
        }
        catch
        {
            RecoverInterrupted();
            throw;
        }

        SaveState(new AppliedMenuBackground
        {
            Sha256 = applied[0].Sha256,
            Size = applied.Max(a => a.Size),
            SourceName = string.Join(" · ", applied.Select(a => a.SourceName)),
            AppliedAt = DateTimeOffset.Now,
            Sources = applied,
            Assignment = assignment,
            Stamps = [.. targets.Select(Stamp)],
        });
        foreach (var target in targets)
        {
            File.Delete(target + PreviousSuffix);
        }

        Advance();
        _log.Info("menu-background", $"Fondos del menú aplicados: {applied.Count} ({string.Join(", ", applied.Select(a => a.SourceName))}).");
    }

    private const string ApartSuffix = ".aparte";

    /// <summary>One that is already kept and changes place: from a copy, because another one takes the name of its file.</summary>
    private MenuBackgroundSource SetApart(MenuBackgroundSource source, int index)
    {
        string? Copy(string? file, string stays)
        {
            if (file is null || !File.Exists(file) || string.Equals(Path.GetFullPath(file), stays, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(Path.GetDirectoryName(Path.GetFullPath(file)), Path.GetFullPath(StoreDir), StringComparison.OrdinalIgnoreCase))
            {
                return file;
            }

            File.Copy(file, file + ApartSuffix, overwrite: true);
            return file + ApartSuffix;
        }

        var kept = Path.GetFullPath(StoredCopy(index));
        return source with { BikPath = Copy(source.BikPath, kept)!, Still = Copy(source.Still, StillOf(kept)) };
    }

    /// <summary>The picture of this background, never the one of the background that was there before.</summary>
    private static void KeepStill(string? still, string kept)
    {
        if (still is null)
        {
            File.Delete(kept);
        }
        else if (!string.Equals(Path.GetFullPath(still), Path.GetFullPath(kept), StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(still, kept, overwrite: true);
        }
    }

    /// <summary>Applies the stored copies of the last backgrounds again (after Steam restored the originals).</summary>
    public void Reapply(IProgress<double>? progress = null)
    {
        var state = LoadState() ?? throw new ModLoaderException(ErrorCode.NotFound, "EITOX no ha aplicado ningún fondo todavía.");
        var sources = InMenu;
        if (state.AllSources.Zip(sources).Any(s => !File.Exists(s.Second.BikPath) || AtomicFile.Sha256(s.Second.BikPath) != s.First.Sha256))
        {
            throw new ModLoaderException(ErrorCode.NotFound, "No se encontró la copia de un fondo aplicado. Vuelve a elegirlo.");
        }

        // A record from before several backgrounds keeps its copy as applied.bik: it is applied from there and renamed by Apply.
        Apply(sources, progress);
    }

    /// <summary>Puts the game's own backgrounds back from the backup and checks every hash.</summary>
    public MenuBackgroundRestore Restore()
    {
        EnsureGameClosed();
        RecoverInterrupted();
        if (FindOriginalBackup() is not { } backup)
        {
            return MenuBackgroundRestore.NoBackup;
        }

        foreach (var group in backup.GroupBy(b => b.Set.Id))
        {
            var paths = group.Select(b => b.Entry.OriginalPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            _backups.Restore(group.First().Set, p => paths.Contains(p));
        }

        foreach (var (_, entry) in backup)
        {
            var matches = entry.Existed
                ? File.Exists(entry.OriginalPath) && AtomicFile.Sha256(entry.OriginalPath) == entry.Sha256
                : !File.Exists(entry.OriginalPath);
            if (!matches)
            {
                throw new ModLoaderException(ErrorCode.IntegrityMismatch, $"No se pudo comprobar el fondo original de '{entry.OriginalPath}'.");
            }
        }

        File.Delete(StatePath);
        if (Directory.Exists(StoreDir))
        {
            foreach (var stored in Directory.EnumerateFiles(StoreDir, "*.bik"))
            {
                File.Delete(stored);
                File.Delete(StillOf(stored));
            }
        }

        _log.Info("menu-background", "Fondo original del menú restaurado.");
        return MenuBackgroundRestore.Restored;
    }

    /// <summary>
    /// Checks the file is a Bink 1 video L4D2 can play: header «BIK» and a revision no newer than the game's own files. Bink 2
    /// («KB2») and newer Bink 1 files would show a black menu or crash the game.
    /// </summary>
    public static void ValidateBink(string path)
    {
        Span<byte> header = stackalloc byte[4];
        using (var fs = File.OpenRead(path))
        {
            if (fs.ReadAtLeast(header, 4, throwOnEndOfStream: false) < 4)
            {
                throw new ModLoaderException(ErrorCode.InvalidFormat, "El archivo convertido está vacío o incompleto.");
            }
        }

        if (header[0] == 'K' && header[1] == 'B' && header[2] == '2')
        {
            throw new ModLoaderException(ErrorCode.Unsupported, "El video es Bink 2: Left 4 Dead 2 solo reproduce Bink 1.");
        }

        if (header[0] != 'B' || header[1] != 'I' || header[2] != 'K')
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "El archivo no es un video Bink (.bik).");
        }

        if (header[3] > NewestBinkRevision)
        {
            throw new ModLoaderException(ErrorCode.Unsupported,
                $"El video es Bink 1 revisión «{(char)header[3]}», más nueva que la que reproduce Left 4 Dead 2 («{NewestBinkRevision}»).");
        }
    }

    /// <summary>A cut-off apply leaves «.eitox-prev» copies of what was there before: they go back, and staged copies go away.</summary>
    internal void RecoverInterrupted()
    {
        var recovered = false;
        foreach (var target in Targets)
        {
            var previous = target + PreviousSuffix;
            if (File.Exists(previous))
            {
                if (File.Exists(target))
                {
                    AtomicFile.ClearReadOnly(target);
                }

                File.Move(previous, target, overwrite: true);
                recovered = true;
            }

            if (File.Exists(target + StagedSuffix))
            {
                File.Delete(target + StagedSuffix);
            }
        }

        if (recovered)
        {
            _log.Warn("menu-background", "Se encontró un cambio de fondo interrumpido: se devolvieron los archivos anteriores.");
        }
    }

    private void EnsureGameClosed()
    {
        if (_isGameRunning())
        {
            throw new ModLoaderException(ErrorCode.GameRunning, "Cierra Left 4 Dead 2 para cambiar el fondo del menú.");
        }
    }

    private bool IsApplied(AppliedMenuBackground state)
    {
        var targets = Targets;
        if (targets.Any(t => !File.Exists(t)))
        {
            return false;
        }

        var stamps = targets.Select(Stamp).ToList();
        if (stamps.SequenceEqual(state.Stamps))
        {
            return true;
        }

        // A different size means other bytes; the same size with another date needs the hash to tell.
        return targets.Select((t, i) => (Path: t, Expected: state.Expected(i)))
            .All(x => new FileInfo(x.Path).Length == x.Expected.Size && AtomicFile.Sha256(x.Path) == x.Expected.Sha256);
    }

    /// <summary>All five files present and the same video (EITOX's or another mod's); the game's own are five different ones.</summary>
    private bool LooksLikeOneVideo()
    {
        var targets = Targets;
        if (targets.Any(t => !File.Exists(t)) || targets.Select(t => new FileInfo(t).Length).Distinct().Count() > 1)
        {
            return false;
        }

        return targets.Select(AtomicFile.Sha256).Distinct(StringComparer.Ordinal).Count() == 1;
    }

    /// <summary>The baseline entry of each of the five files, or null when any of them was never backed up.</summary>
    private List<(BackupSet Set, BackupEntry Entry)>? FindOriginalBackup()
    {
        var baselines = _backups.List().Where(s => s.IsBaseline).OrderBy(s => s.CreatedAt).ToList();
        var found = new List<(BackupSet, BackupEntry)>();
        foreach (var target in Targets.Select(Path.GetFullPath))
        {
            var match = baselines
                .SelectMany(s => s.Entries.Where(e => string.Equals(e.OriginalPath, target, StringComparison.OrdinalIgnoreCase)).Select(e => (s, e)))
                .FirstOrDefault();
            if (match.s is null)
            {
                return null;
            }

            found.Add(match);
        }

        return found;
    }

    private string StampKey() => string.Join('|', Targets.Select(t => File.Exists(t) ? Stamp(t).ToString() : "-"));

    private static MenuBackgroundStamp Stamp(string path)
    {
        var info = new FileInfo(path);
        return new MenuBackgroundStamp(Path.GetFullPath(path), info.Length, info.LastWriteTimeUtc.Ticks);
    }

    private AppliedMenuBackground? LoadState()
    {
        if (!File.Exists(StatePath))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<AppliedMenuBackground>(File.ReadAllText(StatePath), Json);
        }
        catch (JsonException ex)
        {
            AtomicFile.KeepDamagedCopy(StatePath);
            _log.Error("menu-background", "El registro del fondo aplicado está dañado; se guarda una copia y se ignora.", ex);
            return null;
        }
    }

    private void SaveState(AppliedMenuBackground state) => AtomicFile.WriteAllText(StatePath, JsonSerializer.Serialize(state, Json));
}
