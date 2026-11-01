namespace ModLoader.Core;

/// <summary>ModLoader's own per-user storage. The root is injectable so tests never touch the real profile.</summary>
public sealed class AppDataPaths
{
    public AppDataPaths(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = Path.GetFullPath(root);
    }

    /// <summary>%LOCALAPPDATA%\ModLoader, or MODLOADER_DATA when set (used for isolated test runs).</summary>
    public static AppDataPaths Default() =>
        new(Environment.GetEnvironmentVariable("MODLOADER_DATA") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ModLoader"));

    public string Root { get; }
    public string Config => Ensure("config");
    public string Library => Ensure("library");
    public string Backups => Ensure("backups");
    public string Journal => Ensure("journal");
    public string Trash => Ensure("trash");
    public string Cache => Ensure("cache");
    public string Logs => Ensure("logs");
    public string Profiles => Ensure("profiles");
    public string Storage => Ensure("storage");

    private string Ensure(string name)
    {
        var path = Path.Combine(Root, name);
        Directory.CreateDirectory(path);
        return path;
    }
}
