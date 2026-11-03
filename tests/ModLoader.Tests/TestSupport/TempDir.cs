namespace ModLoader.Tests.TestSupport;

/// <summary>Disposable scratch directory; every test works only inside one of these.</summary>
public sealed class TempDir : IDisposable
{
    public TempDir()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "modloader-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Combine(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);

    public string WriteFile(string relative, string content)
    {
        var full = Combine(relative);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
        return full;
    }

    public string WriteFile(string relative, byte[] content)
    {
        var full = Combine(relative);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, content);
        return full;
    }

    public void Dispose()
    {
        try
        {
            foreach (var f in Directory.EnumerateFiles(Path, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(f, FileAttributes.Normal);
            }

            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

/// <summary>Builds a fake Steam + L4D2 layout mirroring the real formats observed on the user's machine.</summary>
public static class FakeSteam
{
    // LF whatever line endings git checked this file out with.
    public static readonly string StockGameInfo = """
        "GameInfo"
        {
        	game	"Left 4 Dead 2"	// Window title
        	type multiplayer_only
        	FileSystem
        	{
        		SteamAppId				550		// comment
        		ToolsAppId				563
        		SearchPaths
        		{
        			Game				update
        			Game				left4dead2_dlc3
        			Game				left4dead2_dlc2
        			Game				left4dead2_dlc1
        			Game				|gameinfo_path|.
        			Game				hl2
        		}
        	}
        }
        """.ReplaceLineEndings("\n");

    public static string CreateSteam(TempDir dir, params string[] extraLibraries)
    {
        var steam = dir.Combine("Steam");
        List<string> entries = [steam, .. extraLibraries];
        var body = string.Join("\n", entries.Select((p, i) =>
            $"\t\"{i}\"\n\t{{\n\t\t\"path\"\t\t\"{p.Replace("\\", "\\\\", StringComparison.Ordinal)}\"\n\t\t\"label\"\t\t\"\"\n\t}}"));
        dir.WriteFile(Path.Combine("Steam", "steamapps", "libraryfolders.vdf"), $"\"libraryfolders\"\n{{\n{body}\n}}\n");
        return steam;
    }

    public static string CreateGame(string libraryRoot, string installDir = "Left 4 Dead 2", bool withManifest = true)
    {
        var steamapps = Path.Combine(libraryRoot, "steamapps");
        var root = Path.Combine(steamapps, "common", installDir);
        Directory.CreateDirectory(Path.Combine(root, "left4dead2", "addons", "workshop"));
        Directory.CreateDirectory(Path.Combine(root, "left4dead2", "cfg"));
        File.WriteAllText(Path.Combine(root, "left4dead2", "gameinfo.txt"), StockGameInfo);
        if (withManifest)
        {
            File.WriteAllText(Path.Combine(steamapps, "appmanifest_550.acf"),
                $"\"AppState\"\n{{\n\t\"appid\"\t\t\"550\"\n\t\"installdir\"\t\t\"{installDir}\"\n\t\"buildid\"\t\t\"123\"\n}}\n");
        }

        return root;
    }

    public sealed class FakeRegistry(string? path) : ModLoader.Steam.ISteamRegistry
    {
        public string? GetSteamPath() => path;
    }
}
