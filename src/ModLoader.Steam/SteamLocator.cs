using System.Runtime.Versioning;
using ModLoader.Core;

namespace ModLoader.Steam;

/// <summary>Abstraction over the Windows registry so detection is testable.</summary>
public interface ISteamRegistry
{
    string? GetSteamPath();
}

public sealed class WindowsSteamRegistry : ISteamRegistry
{
    public string? GetSteamPath() => OperatingSystem.IsWindows() ? ReadWindows() : null;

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
