namespace ModLoader.Core;

public enum GameSource
{
    Custom,
    Environment,
    SteamLibrary,
}

/// <summary>A located Left 4 Dead 2 installation and the well known paths inside it.</summary>
public sealed record GameInstallation(string Root, GameSource Source, bool IsSteam)
{
    public const int AppId = 550;

    /// <summary>Steam's build number of the installed game (from appmanifest_550.acf), or null when unknown.</summary>
    public string? BuildId { get; init; }
    public const string GameFolderName = "left4dead2";

    public string GameDir => Path.Combine(Root, GameFolderName);
    public string GameInfoPath => Path.Combine(GameDir, "gameinfo.txt");
    public string AddonListPath => Path.Combine(GameDir, "addonlist.txt");
    public string AddonsDir => Path.Combine(GameDir, "addons");
    public string WorkshopDir => Path.Combine(AddonsDir, "workshop");
    public string CfgDir => Path.Combine(GameDir, "cfg");
    public string AutoexecPath => Path.Combine(CfgDir, "autoexec.cfg");
    public string ConsoleLogPath => Path.Combine(GameDir, "console.log");

    /// <summary>A directory is a usable L4D2 root when it contains left4dead2/gameinfo.txt.</summary>
    public static bool IsValidRoot(string? root) =>
        !string.IsNullOrWhiteSpace(root) && File.Exists(Path.Combine(root, GameFolderName, "gameinfo.txt"));
}
