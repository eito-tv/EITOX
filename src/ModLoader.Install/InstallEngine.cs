using System.Text.Json;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Vpk;

namespace ModLoader.Install;

public sealed record InstallPlan(
    string SourcePath,
    string TargetPath,
    VpkValidationResult Validation,
    IReadOnlyList<FileConflict> Conflicts,
    bool TargetExists,
    bool IdenticalToExisting,
    long RequiredBytes,
    long FreeBytes)
{
    public bool HasSpace => FreeBytes > RequiredBytes;

    /// <summary>Conflicts are warnings the user may accept; everything else blocks.</summary>
    public bool CanApply => Validation.IsValid && !TargetExists && HasSpace;

    public IEnumerable<string> BlockingReasons()
    {
        if (!Validation.IsValid)
        {
            yield return "El VPK no es válido: " + string.Join("; ", Validation.Errors);
        }

        if (TargetExists)
        {
            yield return IdenticalToExisting ? "Ya está instalado (archivo idéntico)." : $"Ya existe un archivo distinto llamado '{Path.GetFileName(TargetPath)}'; no se sobrescribe.";
        }

        if (!HasSpace)
        {
            yield return "No hay espacio libre suficiente en el disco del juego.";
        }
    }
}

public sealed record MountState(bool LinePresent, bool FolderPresent, bool FolderOwned, IReadOnlyList<string> ModIds, IReadOnlyList<SearchPathLine> ForeignLines)
{
    public bool IsMounted => LinePresent && FolderPresent && FolderOwned;
    public bool IsInconsistent => LinePresent != FolderPresent;
}

public sealed record MountResult(VpkMergeResult Merge, string PakPath);

/// <summary>Outcome of <see cref="InstallEngine.ApplyVersusSet"/>, for the summary shown to the user.</summary>
public sealed record VersusActivation(
    IReadOnlyList<ModRecord> Mounted,
    IReadOnlyList<ModRecord> CampaignOnly,
    IReadOnlyList<ModRecord> Skipped,
    VpkMergeResult? Merge,
    string? PakPath);

/// <summary>
/// The only component that writes into the game folder. Every mutation runs inside a journaled transaction
/// with a prior backup, refuses to run while the game is open, and only removes what it owns (to the trash).
/// </summary>
public sealed class InstallEngine(
    GameInstallation game,
    TransactionJournal journal,
    BackupStore backups,
    TrashBin trash,
    OwnershipRegistry ownership,
    IGameProcessMonitor monitor,
    IOperationLog log)
{
    /// <summary>
    /// Same layout as the reference loader (docs/hallazgos.md H9): &lt;L4D2 root&gt;\mods\pak01_dir.vpk, mounted by one
    /// "Game mods" line at the top of SearchPaths. The engine mounts the pak01_dir.vpk of every Game path as base content,
    /// which is why it also loads in Versus, where the official addons system is not applied.
    /// </summary>
    public const string MountFolderName = "mods";
    public const string MountMarkerName = ".modloader_mount.json";
    public const string PakName = "pak01_dir.vpk";

    /// <summary>Files the reference loader leaves in the same folder; moved to the trash when ModLoader takes it over.</summary>
    private static readonly string[] ForeignMountFiles = [PakName, ".l4d2_mod_loader_managed", "active_mods.json"];

    public string MountDir => Path.Combine(game.Root, MountFolderName);

    // ---------- Install / uninstall of single VPKs (official addons system) ----------

    public InstallPlan PlanInstall(string sourceVpk, string? targetFileName, IEnumerable<ModRecord> enabledMods)
    {
        ArgumentNullException.ThrowIfNull(enabledMods);
        var name = PathGuard.ToSafeFileName(targetFileName ?? Path.GetFileName(sourceVpk));
        if (!name.EndsWith(".vpk", StringComparison.OrdinalIgnoreCase))
        {
            name += ".vpk";
        }

        var target = PathGuard.EnsureWithin(game.AddonsDir, name);
        var validation = VpkValidator.Validate(sourceVpk, verifyCrc: true);
        var exists = File.Exists(target) || File.Exists(Path.Combine(game.WorkshopDir, name));
        var identical = File.Exists(target) && AtomicFile.Sha256(target) == AtomicFile.Sha256(sourceVpk);
        var size = new FileInfo(sourceVpk).Length;

        IReadOnlyList<FileConflict> conflicts = [];
        if (validation.IsValid)
        {
            var candidate = new ModRecord
            {
                Id = "candidate",
                FileName = name,
                FullPath = sourceVpk,
                Source = ModSource.Local,
                SizeBytes = size,
                ModifiedUtc = DateTime.UtcNow,
            };
            conflicts = [.. ConflictDetector.FindConflicts([candidate, .. enabledMods]).Where(c => c.ModIds.Contains("candidate"))];
        }

        return new InstallPlan(sourceVpk, target, validation, conflicts, exists, identical, size, FreeBytes());
    }

    public void Install(InstallPlan plan, bool enable = true)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!plan.CanApply)
        {
            throw new ModLoaderException(ErrorCode.Conflict, string.Join(" ", plan.BlockingReasons()));
        }

        EnsureGameClosed();
        var sourceHash = AtomicFile.Sha256(plan.SourcePath);
        using var tx = journal.Begin($"Instalar {Path.GetFileName(plan.TargetPath)}", [game.AddonListPath], baseline: true);
        tx.TrackCreated(plan.TargetPath);
        tx.Step("copiar VPK", () =>
        {
            Directory.CreateDirectory(game.AddonsDir);
            var temp = plan.TargetPath + ".modloader.part";
            File.Copy(plan.SourcePath, temp, overwrite: true);
            if (AtomicFile.Sha256(temp) != sourceHash)
            {
                File.Delete(temp);
                throw new ModLoaderException(ErrorCode.IntegrityMismatch, "La copia del VPK no coincide con el origen.");
            }

            File.Move(temp, plan.TargetPath, overwrite: false);
        });
        tx.Step("actualizar addonlist.txt", () => UpdateAddonList(list => list.Set(Path.GetFileName(plan.TargetPath), enable)));
        ownership.Register(plan.TargetPath, "addon");
        tx.Commit();
        log.Info("install", $"Instalado {Path.GetFileName(plan.TargetPath)}.");
    }

    public void SetEnabled(IEnumerable<ModRecord> mods, bool enabled)
    {
        var list = mods.ToList();
        ApplyEnabledSet(enabled ? list : [], enabled ? [] : list, enabled ? "Activar mods" : "Desactivar mods");
    }

    /// <summary>Enables and disables mods in one transaction, so a failure can never leave a half-applied set.</summary>
    public void ApplyEnabledSet(IReadOnlyCollection<ModRecord> enable, IReadOnlyCollection<ModRecord> disable, string label)
    {
        ArgumentNullException.ThrowIfNull(enable);
        ArgumentNullException.ThrowIfNull(disable);
        if (enable.Count == 0 && disable.Count == 0)
        {
            return;
        }

        EnsureGameClosed();
        using var tx = journal.Begin(label, [game.AddonListPath], baseline: true);
        tx.Step("actualizar addonlist.txt", () => UpdateAddonList(a =>
        {
            foreach (var m in disable)
            {
                a.Set(m.AddonListKey, false);
            }

            foreach (var m in enable)
            {
                a.Set(m.AddonListKey, true);
            }
        }));
        tx.Commit();
    }

    /// <summary>
    /// Leaves exactly <paramref name="wanted"/> enabled among <paramref name="library"/>, deciding from the file as it is
    /// inside the transaction (not from a possibly stale scan). Mods absent from addonlist.txt and not wanted are not added.
    /// </summary>
    public void ApplyExactSet(IReadOnlyCollection<ModRecord> wanted, IReadOnlyCollection<ModRecord> library, string label)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        ArgumentNullException.ThrowIfNull(library);
        EnsureGameClosed();
        var wantedKeys = wanted.Select(m => m.AddonListKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        using var tx = journal.Begin(label, [game.AddonListPath], baseline: true);
        tx.Step("actualizar addonlist.txt", () => UpdateAddonList(a =>
        {
            foreach (var m in library.Where(m => !wantedKeys.Contains(m.AddonListKey) && a.Get(m.AddonListKey) == true))
            {
                a.Set(m.AddonListKey, false);
            }

            foreach (var m in wanted)
            {
                a.Set(m.AddonListKey, true);
            }
        }));
        tx.Commit();
    }

    /// <summary>Returns every file of a backup set to its recorded state, inside a reversible transaction.</summary>
    public void RestoreBackup(BackupSet set, bool userConfirmed)
    {
        ArgumentNullException.ThrowIfNull(set);
        if (!userConfirmed)
        {
            throw new ModLoaderException(ErrorCode.Cancelled, "Restaurar un respaldo requiere confirmación del usuario.");
        }

        foreach (var entry in set.Entries)
        {
            PathGuard.EnsureWithin(game.Root, entry.OriginalPath);
        }

        EnsureGameClosed();
        using var tx = journal.Begin($"Restaurar respaldo «{set.Label}»", set.Entries.Select(e => e.OriginalPath));
        tx.Step("restaurar archivos", () => backups.Restore(set));
        tx.Commit();
        log.Info("restore", $"Respaldo restaurado: {set.Label} ({set.CreatedAt:g}).");
    }

    /// <summary>
    /// Removes a local addon to ModLoader's trash. Workshop items belong to Steam and must be unsubscribed there.
    /// </summary>
    public void Uninstall(ModRecord mod, bool userConfirmed)
    {
        ArgumentNullException.ThrowIfNull(mod);
        if (mod.Source == ModSource.Workshop)
        {
            throw new ModLoaderException(ErrorCode.NotOwned, "Los mods del Workshop los gestiona Steam: cancela la suscripción desde Steam para eliminarlo.");
        }

        if (!userConfirmed)
        {
            throw new ModLoaderException(ErrorCode.Cancelled, "La desinstalación requiere confirmación del usuario.");
        }

        PathGuard.EnsureWithin(game.AddonsDir, mod.FullPath);
        EnsureGameClosed();
        using var tx = journal.Begin($"Desinstalar {mod.FileName}", [game.AddonListPath]);
        tx.Step("actualizar addonlist.txt", () => UpdateAddonList(a => a.Remove(mod.AddonListKey)));
        tx.Step("mover a la papelera", () => trash.Move(mod.FullPath, $"desinstalación de {mod.DisplayTitle}"));
        ownership.Unregister(mod.FullPath);
        tx.Commit();
    }

    // ---------- Optional SearchPath mode (merged VPK + one marked gameinfo line) ----------

    public MountState GetMountState()
    {
        var editor = GameInfoEditor.Load(game.GameInfoPath);
        var line = editor.HasModLoaderPath(MountFolderName);
        // The folder may exist without being ours (left by another tool, empty): only ModLoader's marker counts.
        var folder = File.Exists(Path.Combine(MountDir, MountMarkerName));
        var foreign = editor.Entries.Where(e => e.Owner == SearchPathOwner.Foreign).ToList();
        return new MountState(line, folder, folder && ownership.IsOwned(MountDir), ReadMarker()?.ModIds ?? [], foreign);
    }

    /// <summary>
    /// Contents of the mount marker. <see cref="DisabledKeys"/> are the addonlist entries ModLoader switched off
    /// while mounting (so they do not load twice) and switches back on when unmounting.
    /// </summary>
    public sealed class MountMarker
    {
        public List<string> ModIds { get; init; } = [];
        public List<string> DisabledKeys { get; init; } = [];
    }

    private MountMarker? ReadMarker()
    {
        var path = Path.Combine(MountDir, MountMarkerName);
        if (!File.Exists(path))
        {
            return null;
        }

        var text = File.ReadAllText(path);
        try
        {
            return text.TrimStart().StartsWith('[')
                ? new MountMarker { ModIds = JsonSerializer.Deserialize<List<string>>(text) ?? [] } // marker format of v0.1.0
                : JsonSerializer.Deserialize<MountMarker>(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public VpkMergeResult PlanMount(IReadOnlyList<ModRecord> modsByPriority)
    {
        ArgumentNullException.ThrowIfNull(modsByPriority);
        return VpkMerger.Plan([.. modsByPriority.Select(m => m.FullPath)]);
    }

    /// <param name="addonListOn">Mods switched on in addonlist.txt in the same transaction (campaign-only mods).</param>
    /// <param name="addonListOff">Mods switched off in addonlist.txt in the same transaction (mods being deactivated).</param>
    public MountResult Mount(IReadOnlyList<ModRecord> modsByPriority, IReadOnlyCollection<ModRecord>? addonListOn = null, IReadOnlyCollection<ModRecord>? addonListOff = null)
    {
        ArgumentNullException.ThrowIfNull(modsByPriority);
        if (modsByPriority.Count == 0)
        {
            throw new ModLoaderException(ErrorCode.NotFound, "No hay mods seleccionados para montar.");
        }

        if (modsByPriority.FirstOrDefault(m => !m.IsValid) is { } bad)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, $"'{bad.DisplayTitle}' no es un VPK válido.");
        }

        EnsureGameClosed();
        var plan = PlanMount(modsByPriority);
        if (FreeBytes() <= plan.TotalBytes)
        {
            throw new ModLoaderException(ErrorCode.InsufficientSpace, "No hay espacio suficiente para el paquete combinado.");
        }

        var pak = Path.Combine(MountDir, PakName);
        // The merged pak is generated, reproducible content: it is written atomically but deliberately NOT copied
        // into the backup store (a multi-GB copy per remount would fill the disk). Only gameinfo.txt is backed up.
        using var tx = journal.Begin("Montar ruta de carga", [game.GameInfoPath, game.AddonListPath], baseline: true);
        var previous = ReadMarker();
        tx.TrackCreated(MountDir);
        if (previous is null && Directory.Exists(MountDir))
        {
            // A mods folder left by another tool: its own files go to the (recoverable) trash, anything else is kept.
            tx.Step("apartar paquete ajeno", () =>
            {
                foreach (var name in ForeignMountFiles.Where(n => File.Exists(Path.Combine(MountDir, n))))
                {
                    trash.Move(Path.Combine(MountDir, name), "carpeta mods de otra herramienta");
                }
            });
        }

        VpkMergeResult merged = plan;
        var disabledKeys = new List<string>();
        tx.Step("combinar VPK", () =>
        {
            Directory.CreateDirectory(MountDir);
            merged = VpkMerger.Merge([.. modsByPriority.Select(m => m.FullPath)], pak);
        });
        tx.Step("evitar carga doble en addonlist.txt", () => UpdateAddonList(a =>
        {
            // Give back what a previous mount switched off, then switch off the mods now served by the merged pak.
            foreach (var key in previous?.DisabledKeys ?? [])
            {
                a.Set(key, true);
            }

            foreach (var m in modsByPriority.Where(m => a.Get(m.AddonListKey) == true))
            {
                a.Set(m.AddonListKey, false);
                disabledKeys.Add(m.AddonListKey);
            }

            foreach (var m in addonListOff ?? [])
            {
                a.Set(m.AddonListKey, false);
            }

            foreach (var m in addonListOn ?? [])
            {
                a.Set(m.AddonListKey, true);
            }
        }));
        tx.Step("escribir marcador", () => AtomicFile.WriteAllText(Path.Combine(MountDir, MountMarkerName),
            JsonSerializer.Serialize(new MountMarker { ModIds = [.. modsByPriority.Select(m => m.Id)], DisabledKeys = disabledKeys })));
        tx.Step("validar paquete", () =>
        {
            var v = VpkValidator.Validate(pak, verifyCrc: true);
            if (!v.IsValid)
            {
                throw new ModLoaderException(ErrorCode.IntegrityMismatch, "El paquete combinado no superó la validación.");
            }
        });
        tx.Step("editar gameinfo.txt", () =>
        {
            // Exactly one "Game mods" line, first in SearchPaths (highest priority): drop older ModLoader lines and an
            // unmarked "Game mods" left by another tool before adding the marked one.
            var editor = GameInfoEditor.Load(game.GameInfoPath);
            editor.RemoveModLoaderPaths();
            while (editor.RemoveForeignPath(MountFolderName))
            {
            }

            editor.AddModLoaderPath(MountFolderName);
            AtomicFile.WriteAllText(game.GameInfoPath, editor.Serialize());
        });
        ownership.Register(MountDir, "mount-folder");
        tx.Commit();
        log.Info("mount", $"Ruta de carga montada con {modsByPriority.Count} mod(s), {merged.Collisions.Count} colisión(es).");
        return new MountResult(merged, pak);
    }

    public void Unmount() => Unmount(null, null);

    /// <param name="addonListOn">Mods switched on in addonlist.txt in the same transaction (campaign-only mods).</param>
    /// <param name="addonListOff">Mods kept off in addonlist.txt even if mounting had switched them off.</param>
    public void Unmount(IReadOnlyCollection<ModRecord>? addonListOn, IReadOnlyCollection<ModRecord>? addonListOff)
    {
        EnsureGameClosed();
        var state = GetMountState();
        if (!state.LinePresent && !state.FolderPresent)
        {
            if ((addonListOn?.Count ?? 0) + (addonListOff?.Count ?? 0) > 0)
            {
                ApplyEnabledSet(addonListOn ?? [], addonListOff ?? [], "Activar mods de campaña");
            }

            return;
        }

        var marker = ReadMarker();
        using var tx = journal.Begin("Desmontar ruta de carga", [game.GameInfoPath, game.AddonListPath]);
        tx.Step("editar gameinfo.txt", () =>
        {
            var editor = GameInfoEditor.Load(game.GameInfoPath);
            if (editor.RemoveModLoaderPaths() > 0)
            {
                AtomicFile.WriteAllText(game.GameInfoPath, editor.Serialize());
            }
        });
        if (marker?.DisabledKeys.Count > 0 || addonListOn?.Count > 0 || addonListOff?.Count > 0)
        {
            var keepOff = (addonListOff ?? []).Select(m => m.AddonListKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
            tx.Step("reactivar en addonlist.txt", () => UpdateAddonList(a =>
            {
                foreach (var key in (marker?.DisabledKeys ?? []).Where(k => !keepOff.Contains(k)))
                {
                    a.Set(key, true);
                }

                foreach (var key in keepOff)
                {
                    a.Set(key, false);
                }

                foreach (var m in addonListOn ?? [])
                {
                    a.Set(m.AddonListKey, true);
                }
            }));
        }

        if (state.FolderPresent)
        {
            // Generated by ModLoader and rebuildable from the mods themselves: removed, not sent to the trash. Only
            // ModLoader's own files are deleted; the folder goes only if nothing else was put in it.
            tx.Step("eliminar paquete generado", () =>
            {
                File.Delete(Path.Combine(MountDir, PakName));
                File.Delete(Path.Combine(MountDir, MountMarkerName));
                if (!Directory.EnumerateFileSystemEntries(MountDir).Any())
                {
                    Directory.Delete(MountDir);
                }
            });
            ownership.Unregister(MountDir);
        }

        tx.Commit();
    }

    /// <summary>
    /// Activation used by the library, equivalent to the reference loader's "mods in Versus": the Versus-compatible mods
    /// already mounted plus <paramref name="enable"/>, minus <paramref name="disable"/>, are merged into mods/pak01_dir.vpk
    /// and mounted with "Game mods". Mods with VScripts cannot work in Versus, so they are only enabled in addonlist.txt
    /// (local campaign). An empty result removes the load path. Mounted mods keep their order and win collisions.
    /// </summary>
    public VersusActivation ApplyVersusSet(IReadOnlyCollection<ModRecord> enable, IReadOnlyCollection<ModRecord> disable, IReadOnlyList<ModRecord> library)
    {
        ArgumentNullException.ThrowIfNull(enable);
        ArgumentNullException.ThrowIfNull(disable);
        ArgumentNullException.ThrowIfNull(library);
        EnsureGameClosed();
        var state = GetMountState();
        var byId = library.GroupBy(m => m.Id).ToDictionary(g => g.Key, g => g.First());
        var dropIds = disable.Select(m => m.Id).ToHashSet();
        var wanted = new List<ModRecord>();
        var skipped = new List<ModRecord>();
        foreach (var id in state.IsMounted ? state.ModIds : [])
        {
            // Mods whose VPK disappeared since the last mount simply drop out of the merged pak.
            if (!dropIds.Contains(id) && byId.TryGetValue(id, out var m) && m.VersusCompatible && wanted.All(w => w.Id != id))
            {
                wanted.Add(m);
            }
        }

        foreach (var m in enable.Where(m => !dropIds.Contains(m.Id)))
        {
            if (m.VersusCompatible)
            {
                if (wanted.All(w => w.Id != m.Id))
                {
                    wanted.Add(m);
                }
            }
            else if (!m.IsValid)
            {
                skipped.Add(m);
            }
        }

        var campaignOnly = enable.Where(m => m.IsValid && m.UsesVScript && !dropIds.Contains(m.Id)).ToList();
        if (wanted.Count == 0)
        {
            Unmount(campaignOnly, disable);
            log.Info("versus", $"Ruta de carga Versus vacía; {campaignOnly.Count} mod(s) solo de campaña activados.");
            return new VersusActivation([], campaignOnly, skipped, null, null);
        }

        var pak = Path.Combine(MountDir, PakName);
        if (state.IsMounted && File.Exists(pak) && state.ModIds.SequenceEqual(wanted.Select(m => m.Id))
            && wanted.All(m => m.ModifiedUtc <= File.GetLastWriteTimeUtc(pak)))
        {
            // Same set, same order, no VPK updated since: the merged pak is already right; only addonlist.txt may change.
            ApplyEnabledSet(campaignOnly, disable, "Activar mods de campaña");
            return new VersusActivation(wanted, campaignOnly, skipped, null, pak);
        }

        var result = Mount(wanted, campaignOnly, disable);
        log.Info("versus", $"Mods en Versus: {wanted.Count} en {pak}; solo campaña: {campaignOnly.Count}; omitidos: {skipped.Count}.");
        return new VersusActivation(wanted, campaignOnly, skipped, result.Merge, result.PakPath);
    }

    /// <summary>Puts gameinfo.txt and addonlist.txt back to the very first state ModLoader saw (user-confirmed).</summary>
    public void RestoreOriginals(bool userConfirmed)
    {
        if (!userConfirmed)
        {
            throw new ModLoaderException(ErrorCode.Cancelled, "Restaurar los originales requiere confirmación del usuario.");
        }

        EnsureGameClosed();
        Unmount();
        var targets = new HashSet<string>([Path.GetFullPath(game.GameInfoPath), Path.GetFullPath(game.AddonListPath)], StringComparer.OrdinalIgnoreCase);
        using var tx = journal.Begin("Restaurar originales", targets);
        tx.Step("restaurar línea base", () =>
        {
            foreach (var set in backups.List().Where(s => s.IsBaseline).OrderBy(s => s.CreatedAt))
            {
                backups.Restore(set, p => targets.Contains(p));
            }
        });
        tx.Commit();
        log.Info("restore", "Archivos originales del juego restaurados desde la línea base.");
    }

    // ---------- helpers ----------

    public void EnsureGameClosed()
    {
        if (monitor.IsGameRunning())
        {
            throw new ModLoaderException(ErrorCode.GameRunning, "Left 4 Dead 2 está abierto. Ciérralo antes de hacer cambios.");
        }
    }

    private void UpdateAddonList(Action<AddonListFile> change)
    {
        var list = AddonListFile.Load(game.AddonListPath);
        change(list);
        list.Save(game.AddonListPath);
    }

    private long FreeBytes()
    {
        try
        {
            return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(game.Root))!).AvailableFreeSpace;
        }
        catch (ArgumentException)
        {
            return long.MaxValue;
        }
    }
}
