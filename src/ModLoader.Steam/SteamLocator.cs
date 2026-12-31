using System.Runtime.Versioning;
using ModLoader.Core;

namespace ModLoader.Steam;

/// <summary>Abstraction over the Windows registry so detection is testable.</summary>
public interface ISteamRegistry
{
    string? GetSteamPath();

    /// <summary>The account signed in to Steam now; 0 when nobody is.</summary>
    uint GetActiveUser() => 0;
}

public sealed class WindowsSteamRegistry : ISteamRegistry
{
    /// <summary>A folder to use as if it were Steam, for tests: the real one is not even looked at.</summary>
    private const string OtherSteam = "EITOX_STEAM_DIR";

    public string? GetSteamPath() => Environment.GetEnvironmentVariable(OtherSteam) is { Length: > 0 } other ? other : OperatingSystem.IsWindows() ? ReadWindows() : null;

    public uint GetActiveUser() => Environment.GetEnvironmentVariable(OtherSteam) is { Length: > 0 } || !OperatingSystem.IsWindows() ? 0 : ReadUser();

    [SupportedOSPlatform("windows")]
    private static uint ReadUser()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess");
            return key?.GetValue("ActiveUser") is int id ? unchecked((uint)id) : 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return 0;
        }
    }

    [SupportedOSPlatform("windows")]
    private static string? ReadWindows()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            var value = key?.GetValue("SteamPath") as string;
            return string.IsNullOrWhiteSpace(value) ? null : Path.GetFullPath(value.Replace('/', Path.DirectorySeparatorChar));
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException or ArgumentException)
        {
            // A key that cannot be read or holds an invalid path is the same as no Steam: the user can still choose the game folder.
            return null;
        }
    }
}

/// <summary>Finds the Steam root and all Steam library folders.</summary>
public sealed class SteamLocator(ISteamRegistry registry)
{
    /// <summary>The account signed in to Steam now; 0 when nobody is.</summary>
    public uint ActiveUser => registry.GetActiveUser();

    public string? FindSteamRoot()
    {
        var path = registry.GetSteamPath();
        return path is not null && Directory.Exists(path) ? path : null;
    }

    /// <summary>Library roots (each containing steamapps/). The Steam root itself is always first when present.</summary>
    public IReadOnlyList<string> GetLibraryFolders(string steamRoot)
    {
        var result = new List<string>();
        void Add(string p)
        {
            var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(p));
            if (Directory.Exists(full) && !result.Contains(full, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(full);
            }
        }

        Add(steamRoot);
        var vdf = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
        if (!File.Exists(vdf))
        {
            return result;
        }

        var root = KeyValuesParser.ParseFile(vdf, KvParseOptions.SteamClient);
        var folders = root.Children.FirstOrDefault(c => c.Key.Equals("libraryfolders", StringComparison.OrdinalIgnoreCase));
        foreach (var child in folders?.Children ?? [])
        {
            // New format: "0" { "path" "..." }. Legacy format: "1" "D:\\SteamLibrary".
            var path = child.IsBlock ? child.GetValue("path") : (int.TryParse(child.Key, out _) ? child.Value : null);
            if (!string.IsNullOrWhiteSpace(path))
            {
                Add(path);
            }
        }

        return result;
    }
}

/// <summary>Parsed appmanifest_550.acf.</summary>
public sealed record AppManifest(int AppId, string InstallDir, string? BuildId, string? LastOwner)
{
    public static AppManifest? TryLoad(string acfPath)
    {
        if (!File.Exists(acfPath))
        {
            return null;
        }

        var state = KeyValuesParser.ParseFile(acfPath, KvParseOptions.SteamClient)["AppState"];
        if (state is null || !int.TryParse(state.GetValue("appid"), out var appId) || state.GetValue("installdir") is not { Length: > 0 } dir)
        {
            return null;
        }

        return new AppManifest(appId, dir, state.GetValue("buildid"), state.GetValue("LastOwner"));
    }
}
