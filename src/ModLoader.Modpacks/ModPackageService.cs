using System.Globalization;
using System.Text.Json;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Logging;

namespace ModLoader.Modpacks;

public enum PackageState
{
    /// <summary>Its mods are the ones installed in the game right now.</summary>
    Active,

    /// <summary>Saved and ready to activate.</summary>
    Inactive,

    /// <summary>Some of its mods are no longer in the library.</summary>
    Incomplete,

    /// <summary>None of its mods can go into the Versus package any more.</summary>
    Empty,
}

/// <summary>A saved package as seen against the current library and the installed Versus package.</summary>
public sealed record PackageStatus(PackageState State, ResolvedProfile Resolved, IReadOnlyList<ModRecord> Blocked, long SizeBytes)
{
    public IReadOnlyList<ModRecord> Usable => [.. Resolved.Present.Where(m => m.VersusCompatible)];
}

/// <summary>
/// «Paquetes de mods»: named combinations of mods (with cover, description and order) that switch the Versus package in one
/// step. It never builds packages itself: activating one plans and applies it with the same <see cref="InstallEngine"/>
/// methods as the library (<see cref="InstallEngine.PlanVersus"/> and <see cref="InstallEngine.ApplyVersusPlan"/>), so the
/// same backups, transactions, verification and exclusions apply. Addons-mode profiles from older versions keep using
/// <see cref="ProfileActivator"/>.
/// </summary>
public sealed class ModPackageService(ProfileStore store, InstallEngine engine, AppDataPaths paths, IOperationLog log)
{
    private sealed record ActiveRecord(string Name, List<string> ModIds);

    private string ActiveFile => Path.Combine(paths.Config, "active-package.json");

    public static bool IsVersusPackage(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return profile.Mode == LoadMode.SearchPath;
    }

    /// <summary>Mods installed in the game right now through the Versus package, in priority order.</summary>
    public IReadOnlyList<string> MountedIds() => engine.GetMountState() is { IsMounted: true } st ? st.ModIds : [];

    public PackageStatus StatusOf(Profile profile, IReadOnlyList<ModRecord> library, IReadOnlyList<string> mountedIds)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(mountedIds);
        var resolved = ProfileStore.Resolve(profile, library);
        var blocked = resolved.Present.Where(m => !m.VersusCompatible).ToList();
        var usable = resolved.Present.Where(m => m.VersusCompatible).Select(m => m.Id).ToList();
        var size = resolved.Present.Sum(m => m.SizeBytes);
        var state = IsActive(profile, usable, mountedIds) ? PackageState.Active
            : resolved.Missing.Count > 0 ? PackageState.Incomplete
            : usable.Count == 0 ? PackageState.Empty
            : PackageState.Inactive;
        return new PackageStatus(state, resolved, blocked, size);
    }

    /// <summary>Active when it was the last package applied and the game still has exactly those mods, or when the mods match.</summary>
    private bool IsActive(Profile profile, List<string> usableIds, IReadOnlyList<string> mountedIds)
    {
        // The player's own flashlight goes along with every package: it does not make it another one.
        List<string> OfThePackage(IEnumerable<string> ids) => [.. ids.Where(id => !EitoxAddons.IsCompanion(id) || usableIds.Contains(id))];
        mountedIds = OfThePackage(mountedIds);
        if (mountedIds.Count == 0)
        {
            return false;
        }

        if (ReadActive() is { } active && string.Equals(active.Name, profile.Name, StringComparison.Ordinal))
        {
            return OfThePackage(active.ModIds).SequenceEqual(mountedIds);
        }

        return usableIds.Count > 0 && usableIds.ToHashSet(StringComparer.Ordinal).SetEquals(mountedIds);
    }

    /// <summary>
    /// What activating <paramref name="profile"/> would do, without writing anything: its mods in its order replace the ones
    /// installed now (those go back to how they loaded before). Blocked and missing mods are reported, never forced in. What the
    /// player made in EITOX and has in the game (<see cref="EitoxAddons.IsCompanion"/>) goes along, over the rest; and also when it
    /// went out with the package before this one.
    /// </summary>
    public VersusPlan PlanActivation(Profile profile, IReadOnlyList<ModRecord> library)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(library);
        var mounted = MountedIds();
        var chosen = ProfileStore.Resolve(profile, library).Present;
        IReadOnlyList<ModRecord> present = [.. library.Where(m => EitoxAddons.IsCompanion(m.Id) && (mounted.Count == 0 || mounted.Contains(m.Id)) && !chosen.Contains(m)), .. chosen];
        var wanted = present.Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
        var release = library.Where(m => mounted.Contains(m.Id) && !wanted.Contains(m.Id)).ToList();
        return engine.PlanVersus(present, [], library, [.. present.Select(m => m.Id)], null, release);
    }

    public VersusActivation Activate(Profile profile, VersusPlan plan, IProgress<MountProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Included.Count == 0)
        {
            throw new ModLoaderException(ErrorCode.NotFound, $"«{profile.Name}» no tiene mods que se puedan instalar en el paquete Versus.");
        }

        var result = engine.ApplyVersusPlan(plan, progress);
        WriteActive(profile.Name, [.. result.Mounted.Select(m => m.Id)]);
        log.Info("package", $"Paquete de mods activado: {profile.Name} ({result.Mounted.Count} mod(s)).");
        return result;
    }

    /// <summary>Plan to take the installed package out of the game (every mod goes back to how it loaded before).</summary>
    public VersusPlan PlanDeactivation(IReadOnlyList<ModRecord> library)
    {
        ArgumentNullException.ThrowIfNull(library);
        var mounted = MountedIds();
        return engine.PlanVersus([], [], library, null, null, [.. library.Where(m => mounted.Contains(m.Id))]);
    }

    public VersusActivation Deactivate(VersusPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var result = engine.ApplyVersusPlan(plan);
        ClearActive();
        log.Info("package", "Paquete de mods desactivado: el juego vuelve a cargar los mods como antes.");
        return result;
    }

    /// <summary>
    /// Saves a package the library just generated. If a saved package already has exactly those mods in that order, that one
    /// is reused (nothing is duplicated); otherwise a new one is created with a free name, so no package is overwritten.
    /// </summary>
    /// <returns>The package and whether it was created now.</returns>
    public (Profile Package, bool Created) RecordGenerated(IReadOnlyList<ModRecord> mounted, IReadOnlyList<ModRecord> library, DateTimeOffset? now = null)
    {
        ArgumentNullException.ThrowIfNull(mounted);
        ArgumentNullException.ThrowIfNull(library);
        mounted = [.. mounted.Where(m => !EitoxAddons.IsCompanion(m.Id))];
        var ids = mounted.Select(m => m.Id).ToList();
        var existing = store.List().FirstOrDefault(p => IsVersusPackage(p) && ProfileStore.Resolve(p, library).Present.Select(m => m.Id).SequenceEqual(ids));
        if (existing is not null)
        {
            WriteActive(existing.Name, ids);
            return (existing, false);
        }

        var when = now ?? DateTimeOffset.Now;
        var es = CultureInfo.GetCultureInfo("es-ES");
        var package = new Profile
        {
            Name = store.UniqueName($"Paquete Versus {when.ToString("d MMM yyyy HH.mm", es)}"),
            Description = $"Generado desde el ModLoader con {mounted.Count} mod(s).",
            Mode = LoadMode.SearchPath,
            CreatedAt = when,
            Mods = [.. mounted.Select(m => ModRef.From(m))],
        };
        store.Create(package);
        WriteActive(package.Name, ids);
        log.Info("package", $"Paquete guardado en «Paquetes de mods»: {package.Name}.");
        return (package, true);
    }

    /// <summary>Forgets the active package after the Versus package was removed or changed outside a package.</summary>
    public void ClearActive()
    {
        if (File.Exists(ActiveFile))
        {
            File.Delete(ActiveFile);
        }
    }

    /// <summary>Keeps the active-package record pointing at a renamed package.</summary>
    public void Renamed(string oldName, string newName)
    {
        if (ReadActive() is { } active && string.Equals(active.Name, oldName, StringComparison.Ordinal))
        {
            WriteActive(newName, active.ModIds);
        }
    }

    private void WriteActive(string name, List<string> ids) => AtomicFile.WriteAllText(ActiveFile, JsonSerializer.Serialize(new ActiveRecord(name, ids)));

    private bool _damagedReported;

    /// <summary>A damaged record means "no package is active"; it is kept aside and reported once (never silently overwritten, #26).</summary>
    private ActiveRecord? ReadActive()
    {
        try
        {
            return File.Exists(ActiveFile) ? JsonSerializer.Deserialize<ActiveRecord>(File.ReadAllText(ActiveFile)) : null;
        }
        catch (JsonException ex)
        {
            if (!_damagedReported)
            {
                _damagedReported = true;
                var copy = AtomicFile.KeepDamagedCopy(ActiveFile);
                log.Warn("package", $"active-package.json está dañado: ningún paquete guardado se muestra como activo. Copia en {copy}. {ex.Message}");
            }

            return null;
        }
    }
}
