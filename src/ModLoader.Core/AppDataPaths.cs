namespace ModLoader.Core;

/// <summary>EITOX's own per-user storage. The root is injectable so tests never touch the real profile.</summary>
public sealed class AppDataPaths
{
    public AppDataPaths(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = Path.GetFullPath(root);
    }

    /// <summary>What happened to the data folder the last time <see cref="Default"/> ran (written to the log at start).</summary>
    public static DataFolderMigrationResult? LastResolution { get; private set; }

    /// <summary>
    /// %LOCALAPPDATA%\EITOX, or EITOX_DATA (MODLOADER_DATA is still honoured) when set, for isolated test runs. The data of
    /// earlier versions (%LOCALAPPDATA%\ModLoader) is moved here once; see <see cref="DataFolderMigration"/>. With
    /// <paramref name="migrate"/> false (the CLI) the old folder is used as it is and only the app moves it.
    /// </summary>
    public static AppDataPaths Default(bool migrate = true)
    {
        var result = DataFolderMigration.Resolve(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Environment.GetEnvironmentVariable, migrate);
        LastResolution = result;
        return new AppDataPaths(result.Root);
    }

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
