using System.Text.Json;
using System.Text.Json.Serialization;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Logging;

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

    /// <summary>The mod package's name as the user sees it (profiles are shown as «Paquetes de mods»).</summary>
    public override string ToString() => Name;
    public string? Description { get; set; }
    public string? Author { get; set; }
    public LoadMode Mode { get; set; } = LoadMode.Addons;

    /// <summary>Order matters in SearchPath mode: earlier mods win file collisions.</summary>
    public List<ModRef> Mods { get; init; } = [];

    /// <summary>Optional name of a managed config preset applied together with the profile.</summary>
    public string? LinkedConfig { get; set; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.Now;

    /// <summary>Last time its name, cover, description or mods changed (null: never since it was created).</summary>
    public DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>File name of its cover image inside the profiles' covers folder (null: the first mod's preview is shown).</summary>
    public string? Cover { get; set; }
}

public sealed record ResolvedProfile(Profile Profile, IReadOnlyList<ModRecord> Present, IReadOnlyList<ModRef> Missing, IReadOnlyList<ModRecord> Invalid)
{
    public bool IsComplete => Missing.Count == 0 && Invalid.Count == 0;
}

/// <summary>Persists profiles as one JSON file each under %LOCALAPPDATA%\ModLoader\profiles.</summary>
public sealed class ProfileStore(AppDataPaths paths, IOperationLog? log = null)
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Every readable package; a damaged file is logged and left out, never deleted (H-6).</summary>
    public IReadOnlyList<Profile> List() =>
        [.. Directory.EnumerateFiles(paths.Profiles, "*.json")
            .Select(Read)
            .OfType<Profile>()
            .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>Null when the package does not exist; a clear error (not a crash) when its file is damaged (H-6).</summary>
    public Profile? Find(string name) =>
        !File.Exists(FileFor(name)) ? null
        : Read(FileFor(name)) ?? throw new ModLoaderException(ErrorCode.InvalidFormat, $"El archivo del paquete «{name}» está dañado y no se puede abrir. Los detalles están en los registros de EITOX.");

    private Profile? Read(string file)
    {
        try
        {
            return JsonSerializer.Deserialize<Profile>(File.ReadAllText(file), Json);
        }
        catch (JsonException ex)
        {
            log?.Error("profiles", $"Paquete ilegible: {file}", ex);
            return null;
        }
    }

    /// <summary>No quotes, control chars or trailing backslash: names end up in command lines and file names (H-3).</summary>
    public static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && !name.Any(c => c == '"' || char.IsControl(c)) && !name.EndsWith('\\');

    /// <summary>
    /// Desktop shortcut arguments. They carry the package's file name (no quotes or backslashes possible), never the visible name,
    /// so no name can add arguments (H-3); <see cref="Find"/> maps that file name back to the same package.
    /// shortcut: a name over 80 chars whose 80th char is a dot or space is not found again (ToSafeFileName trims before cutting); upgrade if long names show up.
    /// </summary>
    public static string ShortcutArguments(string name) => $"--activate-package \"{Id(name)}\" --launch";

    public void Save(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (string.IsNullOrWhiteSpace(profile.Name))
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "El paquete necesita un nombre.");
        }

        if (!IsValidName(profile.Name))
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "El nombre del paquete no puede llevar comillas (\"), caracteres de control ni terminar en \\.");
        }

        AtomicFile.WriteAllText(FileFor(profile.Name), JsonSerializer.Serialize(profile, Json));
    }

    public bool Exists(string name) => File.Exists(FileFor(name));

    /// <summary>Saves a new package; refuses a name already in use, so another package is never overwritten.</summary>
    public void Create(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (Exists(profile.Name))
        {
            throw new ModLoaderException(ErrorCode.Conflict, $"Ya existe un paquete llamado «{profile.Name}». Elige otro nombre.");
        }

        Save(profile);
    }

    /// <summary>Renames a package. Refuses a name another package already uses (never overwrites it).</summary>
    public Profile Rename(string oldName, string newName)
    {
        var profile = Find(oldName) ?? throw new ModLoaderException(ErrorCode.NotFound, $"No existe el paquete «{oldName}».");
        var name = newName?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "El paquete necesita un nombre.");
        }

        var sameFile = string.Equals(FileFor(name), FileFor(oldName), StringComparison.OrdinalIgnoreCase);
        if (!sameFile && Exists(name))
        {
            throw new ModLoaderException(ErrorCode.Conflict, $"Ya existe un paquete llamado «{name}». Elige otro nombre.");
        }

        profile.Name = name;
        profile.UpdatedAt = DateTimeOffset.Now;
        Save(profile);
        if (!sameFile)
        {
            File.Delete(FileFor(oldName));
        }

        return profile;
    }

    public string CoversDir => Directory.CreateDirectory(Path.Combine(paths.Profiles, "covers")).FullName;

    /// <summary>Full path of the package's own cover, or null when it has none (or the file is gone).</summary>
    public string? CoverPath(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.Cover is not { Length: > 0 } cover || !PathGuard.IsSafeRelativeEntry(cover) || cover.Contains('/', StringComparison.Ordinal) || cover.Contains('\\', StringComparison.Ordinal))
        {
            return null;
        }

        var path = Path.Combine(CoversDir, cover);
        return File.Exists(path) ? path : null;
    }

    public static readonly string[] CoverExtensions = [".png", ".jpg", ".jpeg"];
    private const long MaxCoverBytes = 16L * 1024 * 1024;

    /// <summary>Copies an image into EITOX's covers folder and makes it the package's cover (the previous one is deleted).</summary>
    public void SetCover(Profile profile, string imagePath)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(imagePath);
        var ext = Path.GetExtension(imagePath).ToLowerInvariant();
        if (!CoverExtensions.Contains(ext))
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "La portada debe ser una imagen PNG o JPG.");
        }

        if (!File.Exists(imagePath) || new FileInfo(imagePath).Length > MaxCoverBytes)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "La imagen no existe o es demasiado grande (máximo 16 MB).");
        }

        using var source = File.OpenRead(imagePath);
        SetCover(profile, source, ext);
    }

    /// <summary>Stores <paramref name="image"/> as the package's cover (used by imports).</summary>
    public void SetCover(Profile profile, Stream image, string extension)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(image);
        var name = $"{Guid.NewGuid():N}{(extension == ".jpeg" ? ".jpg" : extension)}";
        AtomicFile.Write(Path.Combine(CoversDir, name), s => image.CopyTo(s));
        var previous = CoverPath(profile);
        profile.Cover = name;
        profile.UpdatedAt = DateTimeOffset.Now;
        Save(profile);
        if (previous is not null)
        {
            File.Delete(previous);
        }
    }

    /// <summary>Returns a free name ("Pack", "Pack (2)", ...) so imports never overwrite an existing profile.</summary>
    public string UniqueName(string desired)
    {
        var name = string.IsNullOrWhiteSpace(desired) ? "Paquete" : desired.Trim();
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
            throw new ModLoaderException(ErrorCode.Cancelled, "Eliminar un paquete requiere confirmación.");
        }

        if (Find(name) is { } profile && CoverPath(profile) is { } cover)
        {
            File.Delete(cover);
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

    private string FileFor(string name) => Path.Combine(paths.Profiles, Id(name) + ".json");

    private static string Id(string name) => PathGuard.ToSafeFileName(name, "perfil");
}
