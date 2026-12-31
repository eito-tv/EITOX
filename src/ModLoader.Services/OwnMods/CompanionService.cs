using System.Runtime.InteropServices;
using System.Text;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Vpk;

namespace ModLoader.Services.OwnMods;

/// <summary>
/// Something of the game the player makes in EITOX and always has with them (<see cref="EitoxAddons.IsCompanion"/>). Whichever
/// they choose goes into the package, the only thing that loads in every mode, as a small mod of its own over all the others: no
/// other mod is changed or taken out for it, and taking it away brings back what there was.
/// </summary>
/// <param name="fileName">Of its mod, in the addons folder.</param>
/// <param name="noun">What it is called, in lower case and feminine: «linterna».</param>
public abstract class CompanionService(
    string fileName, string noun, GameInstallation game, InstallEngine engine, TransactionJournal journal, Func<Task<IReadOnlyList<ModRecord>>> scan, IOperationLog log)
{
    private readonly string _key = AddonListFile.KeyFor(fileName);

    private string FilePath => Path.Combine(game.AddonsDir, fileName);

    protected GameInstallation Installation => game;
    protected IOperationLog Log => log;

    /// <param name="Name">For the library: «Linterna: Name».</param>
    /// <param name="Preview">Its picture for the library (PNG), if there is one.</param>
    protected sealed record Content(string Name, IReadOnlyList<VpkSourceFile> Files, byte[]? Preview);

    /// <summary>The game's own; null when it could not be read.</summary>
    protected abstract uint? GameCrc();

    /// <summary>The files it can be in that a mod or a package brings, with what each one has.</summary>
    protected abstract IReadOnlyDictionary<string, uint> PlacesIn(VpkArchive archive);

    /// <summary>The one where ours is: a mod that brings it covers ours, even with nothing in it.</summary>
    protected abstract string OwnPlace { get; }

    /// <summary>The mod brings nothing else.</summary>
    protected abstract bool IsAlone(VpkArchive archive);

    /// <summary>The game also takes it from a mod that is on without package; if not, those mods do not count here.</summary>
    protected virtual bool SeesLoose => true;

    /// <summary>It goes in the package even if a mod of it already shows the same one.</summary>
    protected virtual bool AlwaysOurs(uint? wanted) => false;

    /// <summary>What is seen with these: usually one of them has it. Null when there is none of the files.</summary>
    private static uint? Whole(IEnumerable<uint> places)
    {
        var all = places.ToList();
        var some = all.Where(c => c != PartState.None).ToList();
        return all.Count == 0 ? null : some.Count == 0 ? PartState.None : some.Count == 1 ? some[0] : Crc32.Compute(MemoryMarshal.AsBytes<uint>(some.ToArray()));
    }

    protected static uint? Whole(IReadOnlyDictionary<string, uint> places) => Whole(places.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Value));

    /// <summary>What is in the game now; null without package.</summary>
    protected VpkArchive? Package() => engine.GetMountState().IsMounted ? VpkArchive.Open(Path.Combine(engine.MountDir, InstallEngine.PakName)) : null;

    /// <summary>Reads the package and every mod: it takes a moment, outside the interface.</summary>
    public PartState Read(IReadOnlyList<ModRecord> mods)
    {
        ArgumentNullException.ThrowIfNull(mods);
        var found = mods.AsParallel().AsOrdered().Where(m => m.IsValid && !IsOurs(m) && (SeesLoose || m.Mounted)).Select(Look).OfType<ModPart>().ToList();
        var mount = engine.GetMountState();
        var order = mount.IsMounted ? mount.ModIds.ToList() : [];
        var places = Package() is { } package ? PlacesIn(package) : NoPlaces;
        IReadOnlyList<ModPart> parts = [.. found.OrderBy(f => order.IndexOf(f.Mod.Id) is var at and >= 0 ? at : f.Mod.IsActive ? int.MaxValue - 1 : int.MaxValue)];

        // The player can put another mod over ours in «Mis mods»: then it is not ours that is seen.
        var inPackage = Whole(places);
        var isOurs = inPackage is not null && order.Exists(IsOurs) && mods.FirstOrDefault(IsOurs) is { } own && Look(own)?.Crc == inPackage;
        var seen = isOurs ? [] : places.Where(p => p.Value != PartState.None).Select(p => WhoseIs(p.Key, p.Value)).OfType<ModPart>().Distinct().OrderBy(m => order.IndexOf(m.Mod.Id)).ToList();
        // One that only has the place for the picture of another is not named next to that other.
        return new PartState(GameCrc(), inPackage, isOurs, parts, seen.Exists(m => m.Crc != PartState.None) ? [.. seen.Where(m => m.Crc != PartState.None)] : seen);

        // It can look different in the package: with the picture of another mod.
        ModPart? WhoseIs(string path, uint crc) => parts.FirstOrDefault(m => m.Mod.Mounted && m.Places.GetValueOrDefault(path) == crc)
            ?? parts.FirstOrDefault(m => m.Mod.Mounted && m.Places.ContainsKey(path));
    }

    private static readonly IReadOnlyDictionary<string, uint> NoPlaces = new Dictionary<string, uint>();

    /// <summary>What would be seen with only these mods, the first over the rest.</summary>
    private uint? SeenWith(IReadOnlyList<ModPart> mods, uint? game)
    {
        var places = new Dictionary<string, uint>(StringComparer.Ordinal);
        foreach (var (path, crc) in mods.SelectMany(m => m.Places))
        {
            places.TryAdd(path, crc);
        }

        return places.Count > 0 ? Whole(places) : game;
    }

    /// <param name="wanted">The one that is going to be put, by its contents.</param>
    public PartPlan Plan(IReadOnlyList<ModRecord> mods, uint? wanted)
    {
        var state = Read(mods);
        var mounted = engine.GetMountState() is { IsMounted: true } mount ? mount.ModIds : [];
        var staying = engine.PlanVersus([], [], mods).Included.Count;
        return new PartPlan([.. state.Seen.Where(m => m.Crc != wanted).Select(m => m.Mod)], mounted.Count - staying);
    }

    /// <param name="content">What to put: only asked for when it is needed.</param>
    protected Task<PartResult> PutAsync(uint? wanted, Func<Content> content, IProgress<MountProgress>? progress) => Task.Run(async () =>
    {
        ArgumentNullException.ThrowIfNull(content);
        engine.EnsureGameClosed();
        var mods = await scan().ConfigureAwait(false);
        var state = Read(mods);
        // They are over the package in campaign.
        var loose = state.Mods.Where(m => m.IsLoose && (m.Crc != PartState.None || m.Places.ContainsKey(OwnPlace))).ToList();
        var off = loose.Where(m => m.IsAlone).Select(m => m.Mod).ToList();
        // With more things in it, it goes into the package, under the rest: nothing of it is lost.
        var into = loose.Where(m => !m.IsAlone && m.Mod.VersusCompatible).ToList();
        var others = loose.Where(m => !m.IsAlone && !m.Mod.VersusCompatible).Select(m => m.Mod).ToList();
        var below = state.Mods.Where(m => m.Mod.Mounted).Concat(into).ToList();
        var mount = engine.GetMountState();

        // Without ours, would it be seen anyway? Then there is no need for it.
        var needed = wanted is null || AlwaysOurs(wanted) || SeenWith(below, state.Game) != wanted;
        var before = File.Exists(FilePath) ? await File.ReadAllBytesAsync(FilePath).ConfigureAwait(false) : null;
        var isWritten = false;
        if (needed)
        {
            var addon = Addon(content());
            if (before is null || !before.AsSpan().SequenceEqual(addon) || mods.FirstOrDefault(IsOurs)?.EnabledInAddonList != false)
            {
                WriteAddon($"Guardar tu {noun}", addon);
                isWritten = true;
                mods = await scan().ConfigureAwait(false);
            }
        }

        // It is already like that: the package, which can be several GB, is not made again.
        if (!isWritten && off.Count == 0 && into.Count == 0 && (needed ? state.IsOurs : before is null))
        {
            return new PartResult(false, mount.IsMounted ? mount.ModIds.Count : 0, others);
        }

        try
        {
            var ours = mods.Where(IsOurs).ToList();
            List<ModRecord> enable = [.. needed ? ours : [], .. into.Select(m => mods.First(x => x.Id == m.Mod.Id))];
            var plan = engine.PlanVersus(enable, [.. off, .. needed ? [] : ours], mods, needed ? [.. ours.Select(m => m.Id)] : null);
            if (mount.IsMounted || plan.Included.Count > 0)
            {
                engine.ApplyVersusPlan(plan, progress);
            }
            else if (off.Count > 0)
            {
                engine.SetEnabled(off, enabled: false);
            }

            if (!needed && File.Exists(FilePath))
            {
                WriteAddon($"Quitar tu {noun}", null);
            }

            log.Info(noun, needed ? $"Puesta en el paquete ({plan.Included.Count} mod(s))." : "Queda la que ya había sin la de EITOX.");
            return new PartResult(!mount.IsMounted && plan.Included.Count > 0, plan.Included.Count, others);
        }
        catch
        {
            // The package is as it was: so must be the file the library and the next package would take.
            Undo(before);
            throw;
        }
    });

    private void Undo(byte[]? before)
    {
        try
        {
            if (before is null ? File.Exists(FilePath) : !File.ReadAllBytes(FilePath).AsSpan().SequenceEqual(before))
            {
                WriteAddon($"Volver a tu {noun} anterior", before);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            log.Warn(noun, $"No se pudo volver a dejar {fileName} como estaba: {ex.Message}");
        }
    }

    /// <param name="fileOrId">A file name, a path or the id of a mod.</param>
    private bool IsOurs(string fileOrId) => Path.GetFileName(fileOrId).Equals(fileName, StringComparison.OrdinalIgnoreCase);

    protected bool IsOurs(ModRecord mod) => mod.Source is ModSource.Local && IsOurs(mod.FileName);

    private ModPart? Look(ModRecord mod)
    {
        try
        {
            var archive = VpkArchive.Open(mod.FullPath);
            var places = PlacesIn(archive);
            return Whole(places) is { } crc ? new ModPart(mod, crc, IsAlone(archive), places) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            log.Warn(noun, $"No se pudo mirar si {mod.FileName} trae {noun}: {ex.Message}");
            return null;
        }
    }

    /// <summary>The picture of a mod, when the library can take it as it is.</summary>
    protected static byte[]? PreviewOf(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        return mod.PreviewPath is { } path && File.Exists(path) && Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase) ? File.ReadAllBytes(path) : null;
    }

    private byte[] Addon(Content content)
    {
        var name = string.Join(' ', new string([.. content.Name.Select(c => c is '"' ? '\'' : c is '{' or '}' or '\\' || char.IsControl(c) ? ' ' : c)]).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var info = $$"""
            "AddonInfo"
            {
                addonSteamAppID     550
                addontitle          "{{char.ToUpperInvariant(noun[0])}}{{noun[1..]}}: {{name}}"
                addonversion        1
                addonauthor         "EITOX"
                addonDescription    "Tu {{noun}}, puesta con EITOX."
                addonContent_Campaign 0
            }
            """;
        List<VpkSourceFile> files = [VpkSourceFile.FromBytes("addoninfo.txt", Encoding.UTF8.GetBytes(info)), .. content.Files];
        if (content.Preview is { } preview)
        {
            files.Add(VpkSourceFile.FromBytes("addonimage.png", preview));
        }

        using var output = new MemoryStream();
        VpkWriter.Write(output, files);
        return output.ToArray();
    }

    /// <summary>Writes it switched off (the package brings it; on, it would load twice), or takes it away.</summary>
    private void WriteAddon(string label, byte[]? addon)
    {
        using var tx = journal.Begin(label, [FilePath, game.AddonListPath]);
        if (addon is not null && !File.Exists(FilePath))
        {
            tx.TrackCreated(FilePath);
        }

        tx.Step(fileName, () =>
        {
            if (addon is null)
            {
                File.Delete(FilePath);
            }
            else
            {
                Directory.CreateDirectory(game.AddonsDir);
                AtomicFile.WriteAllBytes(FilePath, addon);
            }
        });
        tx.Step("addonlist.txt", () =>
        {
            var list = AddonListFile.Load(game.AddonListPath);
            if (addon is null)
            {
                list.Remove(_key);
            }
            else
            {
                list.Set(_key, false);
            }

            list.Save(game.AddonListPath);
        });
        tx.Commit();
    }
}
