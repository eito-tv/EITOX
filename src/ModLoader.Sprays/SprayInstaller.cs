using System.Text.Json;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Sprays;

public sealed record InstalledSpray(string Name, string VtfSha256, string VmtSha256, DateTimeOffset InstalledAt);

/// <summary>
/// Copies sprays into left4dead2/materials/vgui/logos/ through journaled transactions and keeps a registry
/// (SHA-256 of each file) so that only sprays ModLoader installed, and that nobody changed since, can be
/// replaced or uninstalled. Files of any other origin are never overwritten or removed.
/// </summary>
public sealed class SprayInstaller(GameInstallation game, AppDataPaths paths, TransactionJournal journal, TrashBin trash, IOperationLog log)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public string LogosDir => Path.Combine(game.GameDir, "materials", "vgui", "logos");

    private string RegistryFile => Path.Combine(paths.Config, "sprays.json");

    public static string SelectionLine(string name) => $"cl_logofile \"materials/vgui/logos/{name}.vtf\"";

    /// <summary>Sprays installed by ModLoader whose files are still present.</summary>
    public IReadOnlyList<InstalledSpray> ListInstalled() =>
        [.. LoadRegistry().Values.Where(s => File.Exists(VtfPath(s.Name))).OrderBy(s => s.Name, StringComparer.Ordinal)];

    /// <summary>True when both files exist and are byte-identical to what ModLoader wrote.</summary>
    public bool IsOwned(string name) =>
        LoadRegistry().TryGetValue(name, out var s)
        && File.Exists(VtfPath(name)) && File.Exists(VmtPath(name))
        && AtomicFile.Sha256(VtfPath(name)) == s.VtfSha256
        && AtomicFile.Sha256(VmtPath(name)) == s.VmtSha256;

    public bool Exists(string name) => File.Exists(VtfPath(name)) || File.Exists(VmtPath(name));

    public IReadOnlyList<string> Install(SprayResult spray, bool replaceOwn = false)
    {
        ArgumentNullException.ThrowIfNull(spray);
        var vtfPath = VtfPath(spray.Name);
        var vmtPath = VmtPath(spray.Name);
        if (Exists(spray.Name))
        {
            if (!replaceOwn)
            {
                throw new ModLoaderException(ErrorCode.Conflict, $"Ya existe un spray llamado '{spray.Name}'. Elige otro nombre o reemplázalo.");
            }

            if (!IsOwned(spray.Name))
            {
                throw new ModLoaderException(ErrorCode.NotOwned, $"El spray '{spray.Name}' no lo instaló ModLoader (o se modificó después); no se sobrescribe.");
            }
        }

        using var tx = journal.Begin($"Instalar spray {spray.Name}", [vtfPath, vmtPath]);
        tx.Step("copiar VTF y VMT", () =>
        {
            AtomicFile.WriteAllBytes(vtfPath, spray.Vtf);
            AtomicFile.WriteAllText(vmtPath, spray.Vmt);
        });
        tx.Step("registrar spray", () => UpdateRegistry(r =>
            r[spray.Name] = new InstalledSpray(spray.Name, AtomicFile.Sha256(vtfPath), AtomicFile.Sha256(vmtPath), DateTimeOffset.Now)));
        tx.Commit();
        log.Info("spray", $"Spray instalado: {spray.Name}");
        return [SelectionLine(spray.Name)];
    }

    /// <summary>Moves a ModLoader-installed spray to the trash (recoverable). Requires user confirmation.</summary>
    public void Uninstall(string name, bool userConfirmed)
    {
        if (!userConfirmed)
        {
            throw new ModLoaderException(ErrorCode.Cancelled, "Quitar un spray requiere confirmación del usuario.");
        }

        if (!IsOwned(name))
        {
            throw new ModLoaderException(ErrorCode.NotOwned, $"El spray '{name}' no lo instaló ModLoader o se modificó después; no se elimina.");
        }

        using var tx = journal.Begin($"Quitar spray {name}", []);
        tx.Step("mover a la papelera", () =>
        {
            trash.Move(VtfPath(name), $"spray {name}");
            trash.Move(VmtPath(name), $"spray {name}");
        });
        tx.Step("actualizar registro", () => UpdateRegistry(r => r.Remove(name)));
        tx.Commit();
        log.Info("spray", $"Spray quitado: {name}");
    }

    private string VtfPath(string name) => PathGuard.EnsureWithin(LogosDir, name + ".vtf");

    private string VmtPath(string name) => PathGuard.EnsureWithin(LogosDir, name + ".vmt");

    private Dictionary<string, InstalledSpray> LoadRegistry()
    {
        try
        {
            if (File.Exists(RegistryFile) && JsonSerializer.Deserialize<List<InstalledSpray>>(File.ReadAllText(RegistryFile), Json) is { } list)
            {
                return list.ToDictionary(s => s.Name, StringComparer.Ordinal);
            }
        }
        catch (JsonException ex)
        {
            log.Warn("spray", $"Registro de sprays ilegible: {ex.Message}");
        }

        return new Dictionary<string, InstalledSpray>(StringComparer.Ordinal);
    }

    private void UpdateRegistry(Action<Dictionary<string, InstalledSpray>> change)
    {
        var registry = LoadRegistry();
        change(registry);
        AtomicFile.WriteAllText(RegistryFile, JsonSerializer.Serialize(registry.Values.ToList(), Json));
    }
}
