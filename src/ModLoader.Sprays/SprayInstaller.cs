using System.Text;
using System.Text.Json;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Sprays;

/// <param name="Files">Files written, relative to the game folder (<c>left4dead2</c>) → SHA-256. Null on records made before
/// the game-format layout, which only wrote <c>materials/vgui/logos/&lt;name&gt;.vtf/.vmt</c> (hashes in the other two fields).</param>
public sealed record InstalledSpray(string Name, string VtfSha256, string VmtSha256, DateTimeOffset InstalledAt, Dictionary<string, string>? Files = null);

/// <summary>One <c>.vtf</c> of the <c>left4dead2\sprays</c> folder («Mis Sprays»).</summary>
public sealed record SprayFile(string Name, string Path, long Bytes, bool InstalledByEitox);

/// <summary>
/// Installs sprays the way the game's own «Importar spray» leaves them, so they show up in Opciones → Multijugador:
/// <c>materials/vgui/logos/custom/&lt;name&gt;.vtf/.vmt</c> and <c>materials/vgui/logos/UI/&lt;name&gt;.vmt</c>, plus a copy of the
/// texture in <c>left4dead2/sprays</c>, the user's spray collection. Every write goes through a journaled transaction, and a
/// registry (SHA-256 of each file) makes sure only sprays EITOX wrote, unchanged since, are ever replaced. Removing a spray
/// from the collection (with confirmation) moves it and its game files to the trash, whoever made them.
/// </summary>
public sealed class SprayInstaller(GameInstallation game, AppDataPaths paths, TransactionJournal journal, TrashBin trash, IOperationLog log)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public string LogosDir => Path.Combine(game.GameDir, "materials", "vgui", "logos");

    public string CustomDir => Path.Combine(LogosDir, "custom");

    public string MenuDir => Path.Combine(LogosDir, "UI");

    /// <summary><c>left4dead2\sprays</c>: the collection listed in «Mis Sprays».</summary>
    public string SpraysDir => Path.Combine(game.GameDir, "sprays");

    private string RegistryFile => Path.Combine(paths.Config, "sprays.json");

    public static string SelectionLine(string name) => $"cl_logofile \"materials/vgui/logos/custom/{name}.vtf\"";

    /// <summary>The four files of a spray, relative to the game folder: texture and decal material, menu material, collection copy.</summary>
    public static IReadOnlyList<string> GameFiles(string name) =>
    [
        Path.Combine("materials", "vgui", "logos", "custom", name + ".vtf"),
        Path.Combine("materials", "vgui", "logos", "custom", name + ".vmt"),
        Path.Combine("materials", "vgui", "logos", "UI", name + ".vmt"),
        Path.Combine("sprays", name + ".vtf"),
    ];

    /// <summary>Sprays installed by EITOX with at least one of their files still present.</summary>
    public IReadOnlyList<InstalledSpray> ListInstalled() =>
        [.. LoadRegistry().Values.Where(s => Owned(s).Keys.Any(f => File.Exists(Full(f)))).OrderBy(s => s.Name, StringComparer.Ordinal)];

    /// <summary>Every <c>.vtf</c> of <see cref="SpraysDir"/>, by name. The folder is created when missing.</summary>
    public IReadOnlyList<SprayFile> ListLibrary()
    {
        if (!Directory.Exists(SpraysDir))
        {
            Directory.CreateDirectory(SpraysDir);
            log.Info("spray", $"Carpeta de sprays creada: {SpraysDir}");
        }

        var registry = LoadRegistry();
        return [.. Directory.EnumerateFiles(SpraysDir, "*.vtf")
            .Select(f => new FileInfo(f))
            .Select(f =>
            {
                var name = Path.GetFileNameWithoutExtension(f.Name);
                var mine = registry.TryGetValue(name, out var s)
                    && Owned(s).TryGetValue(Path.Combine("sprays", f.Name), out var sha)
                    && AtomicFile.Sha256(f.FullName) == sha;
                return new SprayFile(name, f.FullName, f.Length, mine);
            })
            .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// True when every file EITOX wrote for this spray exists and is byte-identical to what it wrote. The decal material
    /// (<c>logos/custom/&lt;n&gt;.vmt</c>) only has to exist: the game's own spray import rewrites it, and the texture still proves the spray is ours.
    /// </summary>
    public bool IsOwned(string name) =>
        LoadRegistry().TryGetValue(name, out var s)
        && Owned(s).All(f => File.Exists(Full(f.Key)) && (IsDecalMaterial(f.Key, name) || AtomicFile.Sha256(Full(f.Key)) == f.Value));

    private static bool IsDecalMaterial(string relative, string name) =>
        string.Equals(relative, Path.Combine("materials", "vgui", "logos", "custom", name + ".vmt"), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// EITOX 0.6.0 left the decal material of some sprays read-only; such a file is made writable again before EITOX
    /// replaces or removes it. EITOX no longer sets that attribute.
    /// </summary>
    private static void Unlock(string path)
    {
        if (File.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly))
        {
            File.SetAttributes(path, File.GetAttributes(path) & ~FileAttributes.ReadOnly);
        }
    }

    /// <summary>Any of the spray's files (in the game format) is already there.</summary>
    public bool Exists(string name) => GameFiles(name).Any(f => File.Exists(Full(f)));

    /// <summary>
    /// First name nobody uses yet: <c>mi_spray</c>, <c>mi_spray_2</c>… For «Guardar y equipar» without a typed name; a name
    /// with any of its files already there, or one in the registry (older layout), is skipped whoever made it.
    /// </summary>
    public string FreeName()
    {
        const string BaseName = "mi_spray";
        var registry = LoadRegistry();
        var name = BaseName;
        for (var n = 2; registry.ContainsKey(name) || Exists(name); n++)
        {
            name = $"{BaseName}_{n}";
        }

        return name;
    }

    public IReadOnlyList<string> Install(SprayResult spray, bool replaceOwn = false)
    {
        ArgumentNullException.ThrowIfNull(spray);
        if (Exists(spray.Name))
        {
            if (!replaceOwn)
            {
                throw new ModLoaderException(ErrorCode.Conflict, $"Ya existe un spray llamado '{spray.Name}'. Elige otro nombre o reemplázalo.");
            }

            if (!IsOwned(spray.Name))
            {
                throw new ModLoaderException(ErrorCode.NotOwned, $"El spray '{spray.Name}' no lo instaló EITOX (o se modificó después); no se sobrescribe.");
            }
        }

        var files = GameFiles(spray.Name);
        byte[][] contents = [spray.Vtf, Encoding.UTF8.GetBytes(spray.Vmt), Encoding.UTF8.GetBytes(spray.UiVmt), spray.Vtf];
        var targets = files.Select(Full).ToList();
        targets.ForEach(Unlock);
        using var tx = journal.Begin($"Instalar spray {spray.Name}", targets);
        tx.Step("copiar VTF y VMT", () =>
        {
            for (var i = 0; i < targets.Count; i++)
            {
                if (!File.Exists(targets[i]))
                {
                    tx.TrackCreated(targets[i]);
                }

                AtomicFile.WriteAllBytes(targets[i], contents[i]);
            }
        });
        tx.Step("registrar spray", () => UpdateRegistry(r =>
            r[spray.Name] = new InstalledSpray(spray.Name, AtomicFile.Sha256(targets[0]), AtomicFile.Sha256(targets[1]), DateTimeOffset.Now,
                files.Zip(targets).ToDictionary(p => p.First, p => AtomicFile.Sha256(p.Second), StringComparer.OrdinalIgnoreCase))));
        tx.Commit();
        log.Info("spray", $"Spray instalado: {spray.Name}");
        return [SelectionLine(spray.Name)];
    }

    /// <summary>
    /// Moves a spray of the collection to the trash (recoverable from «Juego»), together with its files in the game format
    /// and any older EITOX files of the same name. Works for sprays of any origin; requires the user's confirmation.
    /// </summary>
    /// <returns>The files moved.</returns>
    public IReadOnlyList<string> Remove(string name, bool userConfirmed)
    {
        if (!userConfirmed)
        {
            throw new ModLoaderException(ErrorCode.Cancelled, "Quitar un spray requiere confirmación del usuario.");
        }

        var registry = LoadRegistry();
        var candidates = GameFiles(name).AsEnumerable();
        if (registry.TryGetValue(name, out var record))
        {
            candidates = candidates.Concat(Owned(record).Keys);
        }

        var found = candidates.Select(Full).Distinct(StringComparer.OrdinalIgnoreCase).Where(File.Exists).ToList();
        if (found.Count == 0)
        {
            throw new ModLoaderException(ErrorCode.NotFound, $"No hay ningún spray llamado '{name}'.");
        }

        using var tx = journal.Begin($"Quitar spray {name}", []);
        tx.Step("mover a la papelera", () =>
        {
            foreach (var f in found)
            {
                Unlock(f);
                trash.Move(f, $"spray {name}");
            }
        });
        if (record is not null)
        {
            tx.Step("actualizar registro", () => UpdateRegistry(r => r.Remove(name)));
        }

        tx.Commit();
        log.Info("spray", $"Spray quitado: {name} ({found.Count} archivos a la papelera)");
        return found;
    }

    /// <summary>Files of a registry record, relative to the game folder → SHA-256 (older records: the two files in <c>logos/</c>).</summary>
    private static Dictionary<string, string> Owned(InstalledSpray s) => s.Files ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [Path.Combine("materials", "vgui", "logos", s.Name + ".vtf")] = s.VtfSha256,
        [Path.Combine("materials", "vgui", "logos", s.Name + ".vmt")] = s.VmtSha256,
    };

    private string Full(string relative) => PathGuard.EnsureWithin(game.GameDir, relative);

    private Dictionary<string, InstalledSpray> LoadRegistry()
    {
        try
        {
            if (File.Exists(RegistryFile) && JsonSerializer.Deserialize<List<InstalledSpray>>(File.ReadAllText(RegistryFile), Json) is { } list)
            {
                return list.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);
            }
        }
        catch (JsonException ex)
        {
            log.Warn("spray", $"Registro de sprays ilegible: {ex.Message}");
        }

        return new Dictionary<string, InstalledSpray>(StringComparer.OrdinalIgnoreCase);
    }

    private void UpdateRegistry(Action<Dictionary<string, InstalledSpray>> change)
    {
        var registry = LoadRegistry();
        change(registry);
        AtomicFile.WriteAllText(RegistryFile, JsonSerializer.Serialize(registry.Values.ToList(), Json));
    }
}
