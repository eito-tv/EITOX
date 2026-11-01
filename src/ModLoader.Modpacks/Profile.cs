using System.Text.Json;
using System.Text.Json.Serialization;
using ModLoader.Core;
using ModLoader.Library;

namespace ModLoader.Modpacks;

public enum LoadMode
{
    /// <summary>Official addons system: addonlist.txt decides what loads.</summary>
    Addons,

    /// <summary>Optional: merged VPK mounted through a marked gameinfo.txt search path.</summary>
    SearchPath,
}

/// <summary>Reference to a mod that survives rescans and machines: Workshop id when available, else file name + hash.</summary>
public sealed record ModRef(string FileName, ulong? WorkshopId, string? Title, string? Sha256, long? Size)
{
    public static ModRef From(ModRecord mod, bool withHash = false)
    {
        ArgumentNullException.ThrowIfNull(mod);
        return new ModRef(mod.FileName, mod.WorkshopId, mod.DisplayTitle, withHash ? AtomicFile.Sha256(mod.FullPath) : null, mod.SizeBytes);
    }

    public bool Matches(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        return WorkshopId is { } id
            ? mod.WorkshopId == id || string.Equals(mod.FileName, $"{id}.vpk", StringComparison.OrdinalIgnoreCase)
            : string.Equals(mod.FileName, FileName, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class Profile
{
    public required string Name { get; set; }
    public string? Description { get; set; }
    public string? Author { get; set; }
    public LoadMode Mode { get; set; } = LoadMode.Addons;

    /// <summary>Order matters in SearchPath mode: earlier mods win file collisions.</summary>
    public List<ModRef> Mods { get; init; } = [];

    /// <summary>Optional name of a managed config preset applied together with the profile.</summary>
    public string? LinkedConfig { get; set; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.Now;
}

public sealed record ResolvedProfile(Profile Profile, IReadOnlyList<ModRecord> Present, IReadOnlyList<ModRef> Missing, IReadOnlyList<ModRecord> Invalid)
{
    public bool IsComplete => Missing.Count == 0 && Invalid.Count == 0;
}

/// <summary>Persists profiles as one JSON file each under %LOCALAPPDATA%\ModLoader\profiles.</summary>
public sealed class ProfileStore(AppDataPaths paths)
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public IReadOnlyList<Profile> List() =>
        [.. Directory.EnumerateFiles(paths.Profiles, "*.json")
            .Select(f => JsonSerializer.Deserialize<Profile>(File.ReadAllText(f), Json))
            .OfType<Profile>()
            .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];

    public Profile? Find(string name) => File.Exists(FileFor(name)) ? JsonSerializer.Deserialize<Profile>(File.ReadAllText(FileFor(name)), Json) : null;

    public void Save(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (string.IsNullOrWhiteSpace(profile.Name))
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "El perfil necesita un nombre.");
        }

        AtomicFile.WriteAllText(FileFor(profile.Name), JsonSerializer.Serialize(profile, Json));
    }

    public bool Exists(string name) => File.Exists(FileFor(name));

    /// <summary>Returns a free name ("Pack", "Pack (2)", ...) so imports never overwrite an existing profile.</summary>
    public string UniqueName(string desired)
    {
        var name = string.IsNullOrWhiteSpace(desired) ? "Perfil" : desired.Trim();
        var candidate = name;
        for (var i = 2; Exists(candidate); i++)
        {
            candidate = $"{name} ({i})";
        }

        return candidate;
    }

    public void Delete(string name, bool userConfirmed)
    {
        if (!userConfirmed)
        {
            throw new ModLoaderException(ErrorCode.Cancelled, "Eliminar un perfil requiere confirmación.");
        }

        File.Delete(FileFor(name));
    }

    public static ResolvedProfile Resolve(Profile profile, IEnumerable<ModRecord> library)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var mods = library.ToList();
        var present = new List<ModRecord>();
        var missing = new List<ModRef>();
        foreach (var r in profile.Mods)
        {
            var match = mods.FirstOrDefault(r.Matches);
            if (match is null)
            {
                missing.Add(r);
            }
            else
            {
                present.Add(match);
            }
        }

        return new ResolvedProfile(profile, present, missing, [.. present.Where(m => !m.IsValid)]);
    }

    private string FileFor(string name) => Path.Combine(paths.Profiles, PathGuard.ToSafeFileName(name, "perfil") + ".json");
}
