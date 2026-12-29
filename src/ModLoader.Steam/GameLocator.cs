using ModLoader.Core;

namespace ModLoader.Steam;

/// <summary>
/// Locates Left 4 Dead 2: custom path → L4D2_DIR → Steam libraries (appmanifest_550.acf). L4D2_DIR is for tests on a copy: when
/// it is set and is not a game there is no game, or a badly written path would end up changing the real one.
/// </summary>
public sealed class GameLocator(SteamLocator steam, Func<string, string?>? environment = null)
{
    private readonly Func<string, string?> _env = environment ?? Environment.GetEnvironmentVariable;

    public GameInstallation? Locate(string? customRoot = null)
    {
        if (GameInstallation.IsValidRoot(customRoot))
        {
            return new GameInstallation(Path.GetFullPath(customRoot!), GameSource.Custom, IsSteamInstall(customRoot!)) { BuildId = ManifestFor(customRoot!)?.BuildId };
        }

        var envRoot = _env("L4D2_DIR");
        if (!string.IsNullOrWhiteSpace(envRoot))
        {
            return !GameInstallation.IsValidRoot(envRoot) ? null
                : new GameInstallation(Path.GetFullPath(envRoot), GameSource.Environment, IsSteamInstall(envRoot)) { BuildId = ManifestFor(envRoot)?.BuildId };
        }

        var all = LocateAllInSteam();
        return all.Count > 0 ? all[0] : null;
    }

    /// <summary>Every valid installation registered in any Steam library.</summary>
    public IReadOnlyList<GameInstallation> LocateAllInSteam()
    {
        var steamRoot = steam.FindSteamRoot();
        if (steamRoot is null)
        {
            return [];
        }

        var found = new List<GameInstallation>();
        foreach (var library in steam.GetLibraryFolders(steamRoot))
        {
            var steamapps = Path.Combine(library, "steamapps");
            var manifest = AppManifest.TryLoad(Path.Combine(steamapps, $"appmanifest_{GameInstallation.AppId}.acf"));
            var installDir = manifest?.InstallDir ?? "Left 4 Dead 2";
            var root = Path.Combine(steamapps, "common", installDir);
            if (GameInstallation.IsValidRoot(root))
            {
                found.Add(new GameInstallation(Path.GetFullPath(root), GameSource.SteamLibrary, IsSteam: manifest is not null) { BuildId = manifest?.BuildId });
            }
        }

        return found;
    }

    /// <summary>True when the root sits at &lt;library&gt;/steamapps/common/&lt;dir&gt; next to an appmanifest_550.acf.</summary>
    public static bool IsSteamInstall(string root) => ManifestPathFor(root) is { } manifest && File.Exists(manifest);

    /// <summary>The game's Steam manifest when the root is inside a Steam library, or null.</summary>
    public static AppManifest? ManifestFor(string root) => ManifestPathFor(root) is { } manifest ? AppManifest.TryLoad(manifest) : null;

    private static string? ManifestPathFor(string root)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var common = Path.GetDirectoryName(full);
        var steamapps = common is null ? null : Path.GetDirectoryName(common);
        return common is not null && steamapps is not null && Path.GetFileName(common).Equals("common", StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(steamapps, $"appmanifest_{GameInstallation.AppId}.acf")
            : null;
    }
}
