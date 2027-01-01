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

public sealed record MountState(bool LinePresent, bool FolderPresent, IReadOnlyList<string> ModIds, IReadOnlyList<SearchPathLine> ForeignLines)
{
    /// <summary>The package is ModLoader's, but its marker file or the "// ModLoader" comment was removed from outside.</summary>
    public bool MarksLost { get; init; }

    /// <summary>The game uses the package, but the files of every mod in it were deleted from the PC: the library cannot show them (#38).</summary>
    public bool ModsGone { get; init; }

    public bool IsMounted => LinePresent && FolderPresent;
    public bool IsInconsistent => LinePresent != FolderPresent;
}

public sealed record MountResult(VpkMergeResult Merge, string PakPath);

/// <summary>Where a mount is: <see cref="Done"/> of <see cref="Total"/> bytes in the current <see cref="Phase"/> («combinando», «verificando»).</summary>
public sealed record MountProgress(string Phase, long Done, long Total)
{
    public double Fraction => Total <= 0 ? 0 : Math.Clamp((double)Done / Total, 0, 1);
}

/// <summary>
/// What gameinfo.txt's SearchPaths contain, split by owner. Only <see cref="Obsolete"/> lines and the legacy folder belong
/// to ModLoader and are cleaned automatically; foreign lines are the user's or other tools' and are only reported.
/// </summary>
public sealed record GameInfoAudit(
    IReadOnlyList<SearchPathLine> Valve,
    SearchPathLine? Current,
    IReadOnlyList<SearchPathLine> Obsolete,
    IReadOnlyList<(SearchPathLine Line, bool FolderExists)> Foreign,
    IReadOnlyList<string> DuplicatedValues,
    bool LegacyFolderPresent)
{
    /// <summary>An unmarked "Game mods" (left by the reference loader) that points at the folder ModLoader manages.</summary>
    public bool HasAdoptableLine => Foreign.Any(f => f.Line.Value.Equals(InstallEngine.MountFolderName, StringComparison.OrdinalIgnoreCase));

    public bool HasModLoaderLeftovers => Obsolete.Count > 0 || LegacyFolderPresent;
}

/// <summary>Outcome of <see cref="InstallEngine.ApplyVersusPlan"/>, for the summary shown to the user.</summary>
public sealed record VersusActivation(
    IReadOnlyList<ModRecord> Mounted,
    IReadOnlyList<ExcludedMod> Excluded,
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

    /// <summary>Plain-text list of the packaged mods in load order, so the folder explains itself when opened.</summary>
    public const string ContentsFileName = "ModLoader - mods incluidos.txt";

    /// <summary>Folder used by ModLoader 0.1.0 before it adopted the reference layout; cleaned up when found.</summary>
    public const string LegacyMountFolderName = "modloader_mount";

    private const string BuildingSuffix = ".modloader-building";

    public string MountDir => Path.Combine(game.Root, MountFolderName);

    private string LegacyMountDir => Path.Combine(game.Root, LegacyMountFolderName);

    /// <summary>
    /// Deletes only the files ModLoader writes into a package folder. With <paramref name="keepFolder"/> the folder always stays
    /// (the game's mods folder); otherwise it goes only if it ends up empty (the old modloader_mount folder).
    /// </summary>
    private void DeleteOwnPackage(string dir, bool keepFolder = false)
    {
        foreach (var name in new[] { PakName, MountMarkerName, ContentsFileName, PakName + BuildingSuffix })
        {
            var file = Path.Combine(dir, name);
            if (File.Exists(file))
            {
                AtomicFile.ClearReadOnly(file);
                File.Delete(file);
            }
        }

        if (!keepFolder && Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
        {
            Directory.Delete(dir);
        }

        ownership.Unregister(dir);
    }

    /// <summary>
    /// Deletes the temporaries an interrupted write of ModLoader left in the package folder (runs at the start of every mount
    /// and unmount, under the operation lock). Only the exact names ModLoader creates are matched, so a folder of another
    /// tool keeps its own .tmp/.bak files.
    /// </summary>
    private void CleanOrphans()
    {
        if (!Directory.Exists(MountDir))
        {
            return;
        }

        // AtomicFile writes each of these through ".{name}.{guid:N}.tmp".
        string[] written = [PakName + BuildingSuffix, MountMarkerName, ContentsFileName];
        bool IsOwnTemporary(string name) =>
            name.Equals(PakName + BuildingSuffix, StringComparison.OrdinalIgnoreCase)
            || written.Any(n => name.Length == n.Length + 38
                && name.StartsWith($".{n}.", StringComparison.OrdinalIgnoreCase)
                && name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)
                && Guid.TryParseExact(name.Substring(n.Length + 2, 32), "N", out _));

        foreach (var file in Directory.EnumerateFiles(MountDir).Where(f => IsOwnTemporary(Path.GetFileName(f))).ToList())
        {
            AtomicFile.ClearReadOnly(file);
            File.Delete(file);
            log.Info("mount", $"Temporal huérfano retirado de la carpeta mods: {Path.GetFileName(file)}.");
        }
    }

    private static string DescribePackage(IReadOnlyList<ModRecord> mods, VpkMergeResult merged)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Paquete Versus generado por EITOX. No edites ni muevas estos archivos: usa EITOX para cambiarlos.");
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"Generado: {DateTimeOffset.Now:yyyy-MM-dd HH:mm} · {mods.Count} mod(s) · {merged.FileCount} archivo(s) · {merged.Collisions.Count} archivo(s) repetidos resueltos por prioridad");
        sb.AppendLine();
        sb.AppendLine("Orden de carga (el primero gana cuando dos mods traen el mismo archivo):");
        for (var i = 0; i < mods.Count; i++)
        {
            sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"{i + 1,3}. {mods[i].DisplayTitle}  [{mods[i].AddonListKey}]");
        }

        return sb.ToString();
    }

    // ---------- Install / uninstall of single VPKs (official addons system) ----------

    public InstallPlan PlanInstall(string sourceVpk, string? targetFileName, IEnumerable<ModRecord> enabledMods)
    {
        ArgumentNullException.ThrowIfNull(enabledMods);
        var name = AddonFileName(targetFileName ?? Path.GetFileName(sourceVpk));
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

    /// <summary>
    /// File name of a VPK copied to addons/. Keeps the rules from before H-12 (no device-name suffix, no trim after the cut at 80):
    /// a VPK installed earlier must map to the same file when installed again, or it would be copied a second time (#27).
    /// </summary>
    private static string AddonFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(name.Trim().Select(c => Array.IndexOf(invalid, c) >= 0 ? '_' : c).ToArray()).Trim('.', ' ');
        return safe.Length == 0 ? "sin_nombre" : safe.Length > 80 ? safe[..80] : safe;
    }

    public void Install(InstallPlan plan, bool enable = true)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ownership.EnsureWritable(); // a damaged record blocks every operation that would write it (#26)
        if (!plan.CanApply)
        {
            throw new ModLoaderException(ErrorCode.Conflict, string.Join(" ", plan.BlockingReasons()));
        }

        EnsureGameClosed();
        var sourceHash = AtomicFile.Sha256(plan.SourcePath);
        using var tx = Begin($"Instalar {Path.GetFileName(plan.TargetPath)}", [game.AddonListPath], baseline: true);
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
        using var tx = Begin(label, [game.AddonListPath], baseline: true);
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
        using var tx = Begin(label, [game.AddonListPath], baseline: true);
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

    /// <summary>
    /// Returns every file of a backup set to its recorded state, inside a reversible transaction, and the package with them: the
    /// copies do not keep it (it can weigh gigabytes), so the one of that moment is made again from <paramref name="library"/>.
    /// </summary>
    /// <returns>False when some of the mods of that moment could not come back; the game is left whole without them.</returns>
    public bool RestoreBackup(BackupSet set, bool userConfirmed, IReadOnlyList<ModRecord>? library = null, IProgress<MountProgress>? progress = null)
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
        var remake = false;
        var touchesPackage = set.Entries.Any(e => e.OriginalPath.Equals(game.GameInfoPath, StringComparison.OrdinalIgnoreCase));
        using (var tx = Begin($"Volver a la copia «{set.Change}»", set.Entries.Select(e => e.OriginalPath)))
        {
            // The notes of the package belong to the pak that is there now: they only change when it does.
            tx.Step("restaurar archivos", () => backups.Restore(set, path => !path.StartsWith(MountDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)));

            // Asked with the files already back: the gameinfo.txt that was there may be the damaged one the player runs from.
            remake = touchesPackage && set.Package is { } then && GetMountState() is var now
                && (now.IsInconsistent || !now.ModIds.SequenceEqual(then.ModIds, StringComparer.Ordinal));
            if (remake)
            {
                tx.Step("soltar el paquete", () =>
                {
                    var editor = GameInfoEditor.Load(game.GameInfoPath);
                    if (editor.RemoveModLoaderPaths() > 0)
                    {
                        AtomicFile.WriteAllText(game.GameInfoPath, editor.Serialize());
                    }

                    if (set.Package!.SwitchedOff.Count > 0)
                    {
                        UpdateAddonList(a =>
                        {
                            foreach (var key in set.Package.SwitchedOff)
                            {
                                a.Set(key, true);
                            }
                        });
                    }
                });
            }

            tx.Commit();
        }

        log.Info("restore", $"Respaldo restaurado: {set.Label} ({set.CreatedAt:g}).");
        if (remake)
        {
            var wanted = set.Package!.ModIds;
            var mods = wanted.Select(id => library?.FirstOrDefault(m => m.Id == id && m.VersusCompatible)).OfType<ModRecord>().ToList();
            ApplyVersusPlan(PlanVersus(mods, [], library ?? [], wanted, cleanInstall: true), progress);
            return GetMountState().ModIds.Count == wanted.Count;
        }

        if (touchesPackage && GetMountState().IsInconsistent)
        {
            // A copy that does not say which mods there were: better a game without mods than one that looks for them in vain.
            var expected = GetMountState().LinePresent;
            Unmount();
            return !expected;
        }

        return true;
    }

    /// <summary>
    /// Removes a local addon to ModLoader's trash. Workshop items belong to Steam and must be unsubscribed there.
    /// </summary>
    public void Uninstall(ModRecord mod, bool userConfirmed)
    {
        ArgumentNullException.ThrowIfNull(mod);
        ownership.EnsureWritable(); // a damaged record blocks every operation that would write it (#26)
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
        using var tx = Begin($"Borrar {mod.DisplayTitle}", [game.AddonListPath]);
        tx.Step("actualizar addonlist.txt", () => UpdateAddonList(a => a.Remove(mod.AddonListKey)));
        tx.Step("mover a la papelera", () => trash.Move(mod.FullPath, $"desinstalación de {mod.DisplayTitle}"));
        ownership.Unregister(mod.FullPath);
        tx.Commit();
    }

    // ---------- Menu/loading mods installed as local addons ----------

    /// <summary>
    /// Installs a menu/loading mod (<see cref="ModRecord.CanInstallLocally"/>) as a local addon. A local mod is simply switched
    /// on in addonlist.txt. A Workshop mod is copied (hash-verified) to addons/ and switched on there, and its Workshop entry is
    /// switched off so it never loads twice; the subscription is not touched. Refuses duplicates and mods in the package.
    /// </summary>
    /// <returns>The local file that the game now loads.</returns>
    public string InstallAsLocal(ModRecord mod, IReadOnlyList<ModRecord> library)
    {
        ArgumentNullException.ThrowIfNull(mod);
        ArgumentNullException.ThrowIfNull(library);
        ownership.EnsureWritable(); // a damaged record blocks every operation that would write it (#26)
        if (!mod.CanInstallLocally)
        {
            throw new ModLoaderException(ErrorCode.Unsupported, mod.LocalResources?.Blocker is { } file
                ? $"«{mod.DisplayTitle}» no se puede instalar como local: incluye {file}, que no es un recurso del menú ni de la pantalla de carga."
                : $"«{mod.DisplayTitle}» no se puede instalar como local: solo se admiten pantallas de carga, fondos, música y sonidos del menú.");
        }

        if (mod.Mounted)
        {
            throw new ModLoaderException(ErrorCode.Conflict, $"«{mod.DisplayTitle}» está en tu paquete. Sácalo primero para ponerlo suelto.");
        }

        if (mod.InstalledAsLocal)
        {
            throw new ModLoaderException(ErrorCode.Conflict, $"«{mod.DisplayTitle}» ya está instalado como local.");
        }

        EnsureGameClosed();
        if (mod.Source == ModSource.Local)
        {
            PathGuard.EnsureWithin(game.AddonsDir, mod.FullPath);
            ApplyEnabledSet([mod], [], $"Poner suelto {mod.DisplayTitle}");
            log.Info("local", $"{mod.DisplayTitle} se carga como addon local.");
            return mod.FullPath;
        }

        var target = PathGuard.EnsureWithin(game.AddonsDir, mod.FileName);
        var sourceHash = AtomicFile.Sha256(mod.FullPath);
        if (File.Exists(target))
        {
            throw new ModLoaderException(ErrorCode.Conflict, AtomicFile.Sha256(target) == sourceHash
                ? $"Ya hay una copia local idéntica ({mod.FileName}) en addons. No se instala dos veces."
                : $"Ya existe otro archivo llamado {mod.FileName} en addons. No se sobrescribe.");
        }

        if (library.FirstOrDefault(m => m.Source == ModSource.Local && m.SizeBytes == mod.SizeBytes && AtomicFile.Sha256(m.FullPath) == sourceHash) is { } twin)
        {
            throw new ModLoaderException(ErrorCode.Conflict, $"«{twin.FileName}» ya es una copia local idéntica de este mod. No se instala dos veces.");
        }

        var preview = Path.ChangeExtension(mod.FullPath, ".jpg");
        var previewTarget = Path.ChangeExtension(target, ".jpg");
        var copyPreview = File.Exists(preview) && !File.Exists(previewTarget);
        bool? sourceWasEnabled = null;
        using var tx = Begin($"Poner suelto {mod.DisplayTitle}", [game.AddonListPath], baseline: true);
        tx.TrackCreated(target);
        tx.Step("copiar VPK", () =>
        {
            var temp = target + ".modloader.part";
            File.Copy(mod.FullPath, temp, overwrite: true);
            if (AtomicFile.Sha256(temp) != sourceHash)
            {
                File.Delete(temp);
                throw new ModLoaderException(ErrorCode.IntegrityMismatch, "La copia del VPK no coincide con el original.");
            }

            File.Move(temp, target, overwrite: false);
        });
        if (copyPreview)
        {
            tx.TrackCreated(previewTarget);
            tx.Step("copiar imagen", () => File.Copy(preview, previewTarget, overwrite: false));
        }

        tx.Step("actualizar addonlist.txt", () => UpdateAddonList(a =>
        {
            sourceWasEnabled = a.Get(mod.AddonListKey);
            a.Set(mod.AddonListKey, false);
            a.Set(mod.FileName, true);
        }));
        ownership.Register(target, "local-copy");
        if (copyPreview)
        {
            ownership.Register(previewTarget, "local-copy");
        }

        ownership.AddLocalCopy(new LocalCopyRecord(mod.Id, mod.AddonListKey, target, mod.FileName, sourceHash, sourceWasEnabled, DateTimeOffset.Now));
        tx.Commit();
        log.Info("local", $"{mod.DisplayTitle} instalado como local en {target}; la entrada del Workshop queda desactivada (suscripción intacta).");
        return target;
    }

    /// <summary>
    /// Undoes <see cref="InstallAsLocal"/>: an EITOX local copy goes to the recoverable trash and the Workshop entry gets back
    /// its previous addonlist.txt state; a mod that was already local is only switched off. Accepts either side of a copy.
    /// </summary>
    public void RemoveLocalInstall(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        ownership.EnsureWritable(); // a damaged record blocks every operation that would write it (#26)
        var record = ownership.LocalCopies.FirstOrDefault(r => r.SourceId == mod.Id
            || string.Equals(r.LocalPath, Path.GetFullPath(mod.FullPath), StringComparison.OrdinalIgnoreCase));
        EnsureGameClosed();
        if (record is null)
        {
            if (mod.Source != ModSource.Local || !mod.InstalledAsLocal)
            {
                throw new ModLoaderException(ErrorCode.NotFound, $"«{mod.DisplayTitle}» no está instalado como local.");
            }

            ApplyEnabledSet([], [mod], $"Quitar instalación local {mod.FileName}");
            return;
        }

        var local = PathGuard.EnsureWithin(game.AddonsDir, record.LocalPath);
        var preview = Path.ChangeExtension(local, ".jpg");
        using var tx = Begin($"Quitar suelto {Path.GetFileName(local)}", [game.AddonListPath]);
        tx.Step("actualizar addonlist.txt", () => UpdateAddonList(a =>
        {
            a.Remove(record.LocalKey);
            if (record.SourceWasEnabled is { } was)
            {
                a.Set(record.SourceKey, was);
            }
            else
            {
                a.Remove(record.SourceKey);
            }
        }));
        if (File.Exists(local))
        {
            tx.Step("mover copia a la papelera", () => trash.Move(local, "copia local quitada"));
        }

        if (File.Exists(preview) && ownership.IsOwned(preview))
        {
            tx.Step("mover imagen a la papelera", () => trash.Move(preview, "copia local quitada"));
        }

        ownership.Unregister(local);
        ownership.Unregister(preview);
        ownership.RemoveLocalCopy(record.SourceId);
        tx.Commit();
        log.Info("local", $"Copia local {Path.GetFileName(local)} quitada; la entrada del Workshop vuelve a como estaba.");
    }

    /// <summary>Links each Workshop mod with the local copy EITOX installed for it (copies deleted from outside are ignored).</summary>
    public static IReadOnlyList<ModRecord> LinkLocalCopies(IReadOnlyList<ModRecord> mods, IEnumerable<LocalCopyRecord> records)
    {
        ArgumentNullException.ThrowIfNull(mods);
        ArgumentNullException.ThrowIfNull(records);
        var copies = records.Where(r => File.Exists(r.LocalPath)).ToList();
        if (copies.Count == 0)
        {
            return mods;
        }

        var bySource = copies.GroupBy(r => r.SourceId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
        var byLocal = copies.GroupBy(r => Path.GetFullPath(r.LocalPath), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);
        return [.. mods.Select(m =>
            bySource.TryGetValue(m.Id, out var src) ? m with { LocalCopyPath = src.LocalPath }
            : byLocal.TryGetValue(Path.GetFullPath(m.FullPath), out var loc) ? m with { LocalCopyOf = loc.SourceId }
            : m)];
    }

    // ---------- Optional SearchPath mode (merged VPK + one marked gameinfo line) ----------

    /// <summary>EITOX's own record files found damaged (path → copy kept aside); while any, nothing touches the game (#26).</summary>
    public IReadOnlyDictionary<string, string> DamagedRecords => ownership.Damaged;

    /// <summary>
    /// Diagnostics repair (#26): starts the damaged records again and registers the only thing it can prove is EITOX's, the
    /// package folder that carries EITOX's marker. Other files EITOX installed stay where they are, just no longer known as its own.
    /// </summary>
    public void RebuildOwnership()
    {
        ownership.ResetDamaged();
        if (File.Exists(Path.Combine(MountDir, MountMarkerName)))
        {
            ownership.Register(MountDir, "mount-folder");
        }
    }

    public MountState GetMountState()
    {
        var editor = GameInfoEditor.Load(game.GameInfoPath);
        // The folder may exist without being ours (left by another tool, empty): only ModLoader's marker, or its own
        // record of the package it wrote, makes it ours. The marker is enough by itself: the record names the folder by its
        // path, and it is lost when the player moves the game to another disk or installs EITOX again without its data.
        var marker = ReadMarker();
        var folder = marker is not null;
        var foreign = editor.Entries.Where(e => e.Owner == SearchPathOwner.Foreign).ToList();
        var line = editor.HasModLoaderPath(MountFolderName);
        var unmarkedLine = folder && !line && foreign.Any(IsMountLine);
        if (unmarkedLine)
        {
            // Our package, loaded by a "Game mods" whose ModLoader comment was stripped: still our line.
            foreign = [.. foreign.Where(f => !IsMountLine(f))];
        }

        var marksLost = folder && (unmarkedLine || !File.Exists(Path.Combine(MountDir, MountMarkerName)));
        var state = new MountState(line || unmarkedLine, folder, marker?.ModIds ?? [], foreign) { MarksLost = marksLost };
        return state with { ModsGone = state.IsMounted && state.ModIds.Count > 0 && !state.ModIds.Any(HasFile) };
    }

    /// <summary>Whether the file of a mod is still on the disk, from its id («workshop/123.vpk», «local/x.vpk»). An id of another kind counts as there.</summary>
    private bool HasFile(string id) => id.Split('/') switch
    {
        ["workshop", var file] => File.Exists(Path.Combine(game.WorkshopDir, file)),
        ["local", var file] => File.Exists(Path.Combine(game.AddonsDir, file)),
        _ => true,
    };

    private static bool IsMountLine(SearchPathLine l) => l.Value.Equals(MountFolderName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Writes back the marker file, the "// ModLoader" comment or the whole line when something outside ModLoader removed them:
    /// Steam leaves gameinfo.txt as it came each time it updates or verifies the game.
    /// </summary>
    public void RepairMountMarks()
    {
        var state = GetMountState();
        if (!(state.MarksLost || (state.FolderPresent && !state.LinePresent)) || ReadMarker() is not { } marker)
        {
            return;
        }

        if (!File.Exists(Path.Combine(MountDir, PakName)))
        {
            Unmount(); // the notes of a package that is no longer there
            return;
        }

        EnsureGameClosed();
        using var tx = Begin("Arreglar el paquete", [game.GameInfoPath]);
        tx.Step("escribir marcador", () => AtomicFile.WriteAllText(Path.Combine(MountDir, MountMarkerName), JsonSerializer.Serialize(marker)));
        tx.Step("marcar línea de gameinfo.txt", () => WriteMountLine());
        tx.Commit();
        log.Info("mount", "Marcas del paquete Versus restauradas.");
    }

    /// <summary>Leaves exactly one marked "Game mods", first in SearchPaths; drops older ModLoader lines and an unmarked "Game mods".</summary>
    private void WriteMountLine()
    {
        var editor = GameInfoEditor.Load(game.GameInfoPath);
        editor.RemoveModLoaderPaths();
        while (editor.RemoveForeignPath(MountFolderName))
        {
        }

        editor.AddModLoaderPath(MountFolderName);
        var text = editor.Serialize();
        if (text != File.ReadAllText(game.GameInfoPath))
        {
            AtomicFile.WriteAllText(game.GameInfoPath, text);
        }
    }

    public GameInfoAudit AuditGameInfo()
    {
        var entries = GameInfoEditor.Load(game.GameInfoPath).Entries;
        var ours = entries.Where(e => e.Owner == SearchPathOwner.ModLoader).ToList();
        var current = ours.FirstOrDefault(e => e.Value.Equals(MountFolderName, StringComparison.OrdinalIgnoreCase));
        var duplicated = entries.Where(e => e.Owner != SearchPathOwner.ModLoader)
            .GroupBy(e => $"{e.Key} {e.Value}", StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        return new GameInfoAudit(
            [.. entries.Where(e => e.Owner == SearchPathOwner.Valve)],
            current,
            [.. ours.Where(e => e != current)],
            [.. entries.Where(e => e.Owner == SearchPathOwner.Foreign).Select(e => (e, Directory.Exists(Path.Combine(game.Root, e.Value))))],
            duplicated,
            File.Exists(Path.Combine(LegacyMountDir, MountMarkerName)));
    }

    /// <summary>Removes only what earlier ModLoader versions left behind (extra marked lines, the legacy folder). Idempotent.</summary>
    public void CleanModLoaderLeftovers()
    {
        ownership.EnsureWritable(); // a damaged record blocks every operation that would write it (#26)
        var audit = AuditGameInfo();
        if (!audit.HasModLoaderLeftovers)
        {
            return;
        }

        EnsureGameClosed();
        using var tx = Begin("Limpiar restos de una versión anterior", [game.GameInfoPath], baseline: true);
        if (audit.Obsolete.Count > 0)
        {
            tx.Step("editar gameinfo.txt", () =>
            {
                var editor = GameInfoEditor.Load(game.GameInfoPath);
                editor.RemoveModLoaderPaths();
                if (audit.Current is not null)
                {
                    editor.AddModLoaderPath(MountFolderName);
                }

                AtomicFile.WriteAllText(game.GameInfoPath, editor.Serialize());
            });
        }

        if (audit.LegacyFolderPresent)
        {
            tx.Step("eliminar paquete antiguo", () => DeleteOwnPackage(LegacyMountDir));
        }

        tx.Commit();
        log.Info("gameinfo", $"Restos de ModLoader eliminados: {audit.Obsolete.Count} línea(s){(audit.LegacyFolderPresent ? " y la carpeta modloader_mount" : string.Empty)}.");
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
            // Marker deleted from the game folder: the package is still ours if it is exactly the one ModLoader recorded.
            return ownership.Package is { } record && record.Matches(Path.Combine(MountDir, PakName))
                ? new MountMarker { ModIds = record.ModIds, DisabledKeys = record.DisabledKeys }
                : null;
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

    /// <param name="leftovers">Mod id → files of that mod kept out of the package (<see cref="VersusPlan.Leftovers"/>).</param>
    public VpkMergeResult PlanMount(IReadOnlyList<ModRecord> modsByPriority, IReadOnlyDictionary<string, IReadOnlySet<string>>? leftovers = null)
    {
        ArgumentNullException.ThrowIfNull(modsByPriority);
        return VpkMerger.Plan([.. modsByPriority.Select(m => m.FullPath)], LeftOutByPath(modsByPriority, leftovers), Blends);
    }

    /// <summary>The player's crosshair goes inside a file of the interface that other mods change too: theirs is kept, without their crosshair.</summary>
    private static readonly VpkBlend Crosshair = new(EitoxAddons.CrosshairFileName, HudCrosshair.IsLayout, HudCrosshair.Combine);

    /// <summary>With the flashlight go the weapons, of the game or of the mods, so that it is upright with all of them.</summary>
    private static readonly VpkBlend Weapons = new(EitoxAddons.FlashlightFileName, WeaponLight.IsHeld, (_, weapon) => WeaponLight.Free(weapon))
    {
        IsEverywhere = true, OnlyWith = WeaponLight.MarkPath, Largest = WeaponLight.LargestModel,
    };

    private static readonly VpkBlend[] Blends = [Crosshair, Weapons];

    private static Dictionary<string, IReadOnlySet<string>>? LeftOutByPath(IReadOnlyList<ModRecord> mods, IReadOnlyDictionary<string, IReadOnlySet<string>>? leftovers) =>
        leftovers is null ? null : mods.Where(m => leftovers.ContainsKey(m.Id)).ToDictionary(m => m.FullPath, m => leftovers[m.Id]);

    /// <param name="addonListOn">Mods switched on in addonlist.txt in the same transaction (campaign-only mods).</param>
    /// <param name="addonListOff">Mods switched off in addonlist.txt in the same transaction (mods being deactivated).</param>
    /// <param name="leftovers">Mod id → files of that mod kept out of the package (<see cref="VersusPlan.Leftovers"/>).</param>
    /// <param name="progress">Bytes merged and then verified, so the interface can show a real bar instead of a spinner.</param>
    public MountResult Mount(
        IReadOnlyList<ModRecord> modsByPriority,
        IReadOnlyCollection<ModRecord>? addonListOn = null,
        IReadOnlyCollection<ModRecord>? addonListOff = null,
        IReadOnlyDictionary<string, IReadOnlySet<string>>? leftovers = null,
        IProgress<MountProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(modsByPriority);
        ownership.EnsureWritable(); // a damaged record blocks every operation that would write it (#26)
        if (modsByPriority.Count == 0)
        {
            throw new ModLoaderException(ErrorCode.NotFound, "No hay mods seleccionados para montar.");
        }

        if (modsByPriority.FirstOrDefault(m => !m.IsValid) is { } bad)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, $"'{bad.DisplayTitle}' no es un VPK válido.");
        }

        EnsureGameClosed();
        var leftOut = LeftOutByPath(modsByPriority, leftovers);
        var plan = PlanMount(modsByPriority, leftovers);
        if (FreeBytes() <= plan.TotalBytes)
        {
            throw new ModLoaderException(ErrorCode.InsufficientSpace, "No hay espacio suficiente para el paquete combinado.");
        }

        if (plan.TotalBytes > VersusPlan.MaxPackageBytes)
        {
            throw new ModLoaderException(ErrorCode.Unsupported,
                $"El paquete ocuparía {plan.TotalBytes / 1024d / 1024 / 1024:0.0} GB y el formato VPK de un solo archivo admite como máximo 4 GB. Quita algunos mods.");
        }

        var pak = Path.Combine(MountDir, PakName);
        var building = pak + BuildingSuffix;
        var markerPath = Path.Combine(MountDir, MountMarkerName);
        var contentsPath = Path.Combine(MountDir, ContentsFileName);
        // The merged pak is generated, reproducible content: it is written atomically but deliberately NOT copied
        // into the backup store (a multi-GB copy per remount would fill the disk). Its marker and note are, so a rollback puts
        // them back; the pak itself replaces the live one as the very last step (H-1), so any failure before leaves the old
        // pak under its old marker, and a failing replace leaves nothing changed after the rollback.
        using var tx = Begin("Poner mods en el juego", [game.GameInfoPath, game.AddonListPath, markerPath, contentsPath], baseline: true);
        tx.Step("limpiar temporales huérfanos", CleanOrphans);
        var previous = ReadMarker();
        var foreignFolder = previous is null && Directory.Exists(MountDir);
        tx.TrackCreated(MountDir);
        VpkMergeResult merged = plan;
        var disabledKeys = new List<string>();
        try
        {
            tx.Step("combinar y verificar VPK", () =>
            {
                Directory.CreateDirectory(MountDir);
                // Built next to the live pak and swapped in only once everything else is written: a failure never leaves
                // a half package, or a new one, where the game would load it.
                // Inline adapters (P-6): this runs on a worker thread, where a Progress<long> would post each report to the
                // thread pool, out of order and possibly after Mount returned. The caller's progress keeps its own context.
                var total = plan.TotalBytes;
                merged = VpkMerger.Merge([.. modsByPriority.Select(m => m.FullPath)], building, leftOut,
                    progress is null ? null : new InlineProgress<long>(done => progress.Report(new MountProgress("combinando", done, total))), Blends);
                progress?.Report(new MountProgress("verificando", 0, total));
                var v = VpkValidator.Validate(building, verifyCrc: true,
                    progress: progress is null ? null : new InlineProgress<long>(done => progress.Report(new MountProgress("verificando", done, total))));
                progress?.Report(new MountProgress("verificando", total, total));
                var count = v.IsValid ? VpkArchive.Open(building).Entries.Count : -1;
                if (!v.IsValid || count != merged.FileCount)
                {
                    throw new ModLoaderException(ErrorCode.IntegrityMismatch,
                        $"El paquete combinado no superó la verificación ({(v.IsValid ? $"{count} de {merged.FileCount} archivos" : string.Join("; ", v.Errors))}). No se ha cambiado nada.");
                }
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
            tx.Step("editar gameinfo.txt", WriteMountLine);
            tx.Step("escribir marcador", () =>
            {
                AtomicFile.WriteAllText(markerPath,
                    JsonSerializer.Serialize(new MountMarker { ModIds = [.. modsByPriority.Select(m => m.Id)], DisabledKeys = disabledKeys }));
                AtomicFile.WriteAllText(contentsPath, DescribePackage(modsByPriority, merged));
            });

            if (foreignFolder)
            {
                // A mods folder left by another tool: its own files go to the (recoverable) trash, anything else is kept.
                // Only now, so a mount that fails earlier leaves that tool's package where it was.
                tx.Step("apartar paquete ajeno", () =>
                {
                    foreach (var name in ForeignMountFiles.Where(n => File.Exists(Path.Combine(MountDir, n))))
                    {
                        trash.Move(Path.Combine(MountDir, name), "carpeta mods de otra herramienta");
                    }
                });
            }

            if (Directory.Exists(LegacyMountDir) && File.Exists(Path.Combine(LegacyMountDir, MountMarkerName)))
            {
                tx.Step("limpiar instalación anterior de ModLoader", () => DeleteOwnPackage(LegacyMountDir));
            }

            tx.Step("poner el paquete nuevo", () => File.Move(building, pak, overwrite: true));
        }
        finally
        {
            if (File.Exists(building))
            {
                File.Delete(building);
            }
        }

        // Visible in Explorer: the reference loader hides this folder, which only makes it harder to find or check.
        var attributes = File.GetAttributes(MountDir);
        if (attributes.HasFlag(FileAttributes.Hidden))
        {
            File.SetAttributes(MountDir, attributes & ~FileAttributes.Hidden);
        }

        ownership.Register(MountDir, "mount-folder");
        var written = new FileInfo(pak);
        ownership.SetPackage(new PackageRecord(pak, written.Length, written.LastWriteTimeUtc, [.. modsByPriority.Select(m => m.Id)], disabledKeys));
        tx.Commit();
        log.Info("mount", $"Ruta de carga montada con {modsByPriority.Count} mod(s), {merged.Collisions.Count} colisión(es).");
        return new MountResult(merged, pak);
    }

    public void Unmount() => Unmount(null, null);

    /// <param name="addonListOn">Mods switched on in addonlist.txt in the same transaction (campaign-only mods).</param>
    /// <param name="addonListOff">Mods kept off in addonlist.txt even if mounting had switched them off.</param>
    public void Unmount(IReadOnlyCollection<ModRecord>? addonListOn, IReadOnlyCollection<ModRecord>? addonListOff)
    {
        ownership.EnsureWritable(); // a damaged record blocks every operation that would write it (#26)
        EnsureGameClosed();
        var state = GetMountState();
        if (!state.LinePresent && !state.FolderPresent)
        {
            CleanModLoaderLeftovers();
            if ((addonListOn?.Count ?? 0) + (addonListOff?.Count ?? 0) > 0)
            {
                ApplyEnabledSet(addonListOn ?? [], addonListOff ?? [], "Activar mods de campaña");
            }

            return;
        }

        var marker = ReadMarker();
        using var tx = Begin("Quitar los mods del juego", [game.GameInfoPath, game.AddonListPath]);
        tx.Step("limpiar temporales huérfanos", CleanOrphans);
        tx.Step("editar gameinfo.txt", () =>
        {
            var editor = GameInfoEditor.Load(game.GameInfoPath);
            var removed = editor.RemoveModLoaderPaths();
            // A "Game mods" that lost its comment still loads the package being removed: it goes too.
            while (state.FolderPresent && editor.RemoveForeignPath(MountFolderName))
            {
                removed++;
            }

            if (removed > 0)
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
            // ModLoader's own files are deleted (pak01_dir.vpk and its two notes); the mods folder itself always stays.
            tx.Step("eliminar paquete generado", () => DeleteOwnPackage(MountDir, keepFolder: true));
            ownership.SetPackage(null);
        }

        if (File.Exists(Path.Combine(LegacyMountDir, MountMarkerName)))
        {
            tx.Step("eliminar paquete antiguo", () => DeleteOwnPackage(LegacyMountDir));
        }

        tx.Commit();
    }

    /// <summary>
    /// Plans the library activation (the reference loader's "mods in Versus") without touching any file: the Versus-compatible
    /// mods already packaged plus <paramref name="enable"/>, minus <paramref name="disable"/>, in priority order (packaged
    /// mods first unless <paramref name="priority"/> says otherwise), with exclusions and file conflicts explained.
    /// </summary>
    public VersusPlan PlanVersus(
        IReadOnlyCollection<ModRecord> enable,
        IReadOnlyCollection<ModRecord> disable,
        IReadOnlyList<ModRecord> library,
        IReadOnlyList<string>? priority = null,
        IReadOnlySet<string>? removed = null,
        IReadOnlyCollection<ModRecord>? release = null,
        bool cleanInstall = false)
    {
        var state = GetMountState();
        return VersusPlanner.Plan(state.IsMounted ? state.ModIds : [], enable, disable, library, priority, removed, release, cleanInstall);
    }

    /// <summary>
    /// Applies a <see cref="VersusPlan"/>: merges <see cref="VersusPlan.Included"/> into mods/pak01_dir.vpk and mounts it with
    /// "Game mods", or removes the load path when nothing is left. Excluded mods are never packaged and their addonlist.txt
    /// state is left as the user had it; mods being deactivated are switched off there too.
    /// </summary>
    /// <param name="progress">Bytes merged and verified while the package is built (nothing is reported on the fast paths).</param>
    public VersusActivation ApplyVersusPlan(VersusPlan plan, IProgress<MountProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ownership.EnsureWritable(); // a damaged record blocks every operation that would write it (#26)
        EnsureGameClosed();
        var state = GetMountState();
        if (plan.Included.Count == 0)
        {
            Unmount(null, plan.Disable);
            log.Info("versus", "Paquete Versus vacío: ruta de carga quitada.");
            return new VersusActivation([], plan.Excluded, null, null);
        }

        var pak = Path.Combine(MountDir, PakName);
        if (state.IsMounted && File.Exists(pak) && state.ModIds.SequenceEqual(plan.Included.Select(m => m.Id))
            && plan.Included.All(m => m.ModifiedUtc <= File.GetLastWriteTimeUtc(pak)) && plan.Leftovers.Count == 0)
        {
            // Same set, same order, no VPK updated since: the package is already right; only addonlist.txt may change.
            // (A package with left-out files is always rebuilt: the marker does not record which ones it left out.)
            ApplyEnabledSet([], plan.Disable, "Desactivar mods");
            return new VersusActivation(plan.Included, plan.Excluded, null, pak);
        }

        var result = Mount(plan.Included, null, plan.Disable, plan.Leftovers, progress);
        log.Info("versus", $"Paquete Versus: {plan.Included.Count} mod(s) en {pak}; excluidos: {plan.Excluded.Count}; conflictos: {plan.Conflicts.Count}.");
        return new VersusActivation(plan.Included, plan.Excluded, result.Merge, result.PakPath);
    }

    /// <summary>Plan and apply in one call, with the default priority (CLI and scripted use).</summary>
    public VersusActivation ApplyVersusSet(IReadOnlyCollection<ModRecord> enable, IReadOnlyCollection<ModRecord> disable, IReadOnlyList<ModRecord> library)
    {
        EnsureGameClosed();
        return ApplyVersusPlan(PlanVersus(enable, disable, library));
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
        using var tx = Begin("Volver al juego original", targets);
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

    /// <summary>
    /// Opens a transaction and checks the game again once the operation lock is held (H-10): a game started between the
    /// first check and the lock is caught here, and the transaction is undone before anything was written.
    /// </summary>
    private Transaction Begin(string name, IEnumerable<string> filesToModify, bool baseline = false)
    {
        List<string> files = [.. filesToModify];
        var package = !files.Contains(game.GameInfoPath, StringComparer.OrdinalIgnoreCase) ? null
            : ReadMarker() is { } marker ? new PackageNote(marker.ModIds, marker.DisabledKeys) : new PackageNote([], []);
        var tx = journal.Begin(name, files, baseline, package);
        try
        {
            EnsureGameClosed();
            return tx;
        }
        catch
        {
            tx.Dispose();
            throw;
        }
    }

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

    /// <summary>Free space on the game's disk; unknown (a network path, a disconnected drive) never blocks an operation.</summary>
    private long FreeBytes() => DiskSpace.AvailableFreeBytes(game.Root) ?? long.MaxValue;
}
