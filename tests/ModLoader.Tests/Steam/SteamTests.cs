using ModLoader.Core;
using ModLoader.Steam;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Steam;

public class KeyValuesParserTests
{
    [Fact]
    public void SteamClient_ProcessesEscapes()
    {
        var root = KeyValuesParser.Parse("\"a\" { \"path\" \"C:\\\\Program Files (x86)\\\\Steam\" }", KvParseOptions.SteamClient);
        Assert.Equal(@"C:\Program Files (x86)\Steam", root["a"]!.GetValue("path"));
    }

    [Fact]
    public void GameFile_KeepsBackslashesLiteral()
    {
        // Real addonlist.txt format: workshop\<id>.vpk without escaping.
        var root = KeyValuesParser.Parse("\"AddonList\"\n{\n\t\"workshop\\1087086518.vpk\"\t\t\"0\"\n\t\"260848171.vpk\"\t\t\"1\"\n}", KvParseOptions.GameFile);
        var list = root["AddonList"]!;
        Assert.Equal("0", list.GetValue(@"workshop\1087086518.vpk"));
        Assert.Equal("1", list.GetValue("260848171.vpk"));
    }

    [Fact]
    public void ParsesUnquotedTokensCommentsAndNesting()
    {
        var root = KeyValuesParser.Parse(FakeSteam.StockGameInfo, KvParseOptions.GameFile);
        var sp = root["GameInfo"]!["FileSystem"]!["SearchPaths"]!;
        Assert.Equal(6, sp.Children.Count);
        Assert.All(sp.Children, c => Assert.Equal("Game", c.Key));
        Assert.Equal("|gameinfo_path|.", sp.Children[4].Value);
        Assert.Equal("550", root["GameInfo"]!["FileSystem"]!.GetValue("SteamAppId"));
    }

    [Fact]
    public void IgnoresConditionalsAndIsCaseInsensitive()
    {
        var root = KeyValuesParser.Parse("\"X\" { \"Key\" \"v\" [$WIN32] }", KvParseOptions.GameFile);
        Assert.Equal("v", root["x"]!.GetValue("KEY"));
    }

    [Fact]
    public void ToleratesUnbalancedInput()
    {
        var root = KeyValuesParser.Parse("\"A\" { \"b\" \"1\" ", KvParseOptions.GameFile);
        Assert.Equal("1", root["A"]!.GetValue("b"));
    }
}

public class SteamLocatorTests
{
    [Fact]
    public void ReadsNewFormatLibraryFolders()
    {
        using var t = new TempDir();
        var lib2 = t.Combine("Lib2");
        Directory.CreateDirectory(lib2);
        var steam = FakeSteam.CreateSteam(t, lib2);
        var libs = new SteamLocator(new FakeSteam.FakeRegistry(steam)).GetLibraryFolders(steam);
        Assert.Equal([steam, lib2], libs);
    }

    [Fact]
    public void ReadsLegacyLibraryFolders()
    {
        using var t = new TempDir();
        var lib = t.Combine("Old");
        Directory.CreateDirectory(lib);
        t.WriteFile("Steam/steamapps/libraryfolders.vdf",
            $"\"LibraryFolders\"\n{{\n\t\"TimeNextStatsReport\"\t\"1\"\n\t\"1\"\t\t\"{lib.Replace("\\", "\\\\", StringComparison.Ordinal)}\"\n}}");
        var steam = t.Combine("Steam");
        var libs = new SteamLocator(new FakeSteam.FakeRegistry(steam)).GetLibraryFolders(steam);
        Assert.Contains(lib, libs);
        Assert.Equal(2, libs.Count);
    }

    [Fact]
    public void MissingSteamReturnsNull() =>
        Assert.Null(new SteamLocator(new FakeSteam.FakeRegistry(null)).FindSteamRoot());
}

public class GameLocatorTests
{
    [Fact]
    public void FindsGameInSecondaryLibraryUsingManifestInstallDir()
    {
        using var t = new TempDir();
        var lib2 = t.Combine("Lib2");
        var steam = FakeSteam.CreateSteam(t, lib2);
        var root = FakeSteam.CreateGame(lib2, installDir: "L4D2 Custom");
        var game = new GameLocator(new SteamLocator(new FakeSteam.FakeRegistry(steam)), _ => null).Locate();
        Assert.NotNull(game);
        Assert.Equal(root, game!.Root);
        Assert.Equal(GameSource.SteamLibrary, game.Source);
        Assert.True(game.IsSteam);
    }

    [Fact]
    public void CustomPathWinsOverSteam()
    {
        using var t = new TempDir();
        var steam = FakeSteam.CreateSteam(t);
        FakeSteam.CreateGame(steam);
        var custom = FakeSteam.CreateGame(t.Combine("Portable"), withManifest: false);
        var game = new GameLocator(new SteamLocator(new FakeSteam.FakeRegistry(steam)), _ => null).Locate(custom);
        Assert.Equal(GameSource.Custom, game!.Source);
        Assert.False(game.IsSteam);
    }

    [Fact]
    public void EnvironmentVariableIsSecondChoice()
    {
        using var t = new TempDir();
        var envRoot = FakeSteam.CreateGame(t.Combine("EnvLib"));
        var game = new GameLocator(new SteamLocator(new FakeSteam.FakeRegistry(null)), k => k == "L4D2_DIR" ? envRoot : null).Locate("Z:\\nope");
        Assert.Equal(GameSource.Environment, game!.Source);
        Assert.True(game.IsSteam);
    }

    [Fact]
    public void AFolderOfTestsThatIsNotAGameNeverEndsInTheRealOne()
    {
        using var t = new TempDir();
        var steam = FakeSteam.CreateSteam(t);
        FakeSteam.CreateGame(steam);
        var locator = new GameLocator(new SteamLocator(new FakeSteam.FakeRegistry(steam)), k => k == "L4D2_DIR" ? t.Combine("mal escrita") : null);
        Assert.Null(locator.Locate());
    }

    [Fact]
    public void ReturnsNullWhenNothingFound()
    {
        using var t = new TempDir();
        var steam = FakeSteam.CreateSteam(t);
        Assert.Null(new GameLocator(new SteamLocator(new FakeSteam.FakeRegistry(steam)), _ => null).Locate());
    }

    [Fact]
    public void GameInstallationPaths()
    {
        var g = new GameInstallation(@"C:\G", GameSource.Custom, false);
        Assert.Equal(@"C:\G\left4dead2\addons\workshop", g.WorkshopDir);
        Assert.Equal(@"C:\G\left4dead2\addonlist.txt", g.AddonListPath);
    }
}

public class WorkshopSubscriptionsTests
{
    [Fact]
    public void ParsesRealFormat()
    {
        const string vdf = """
            "subscribedfiles"
            {
            	"appid"		"550"
            	"time_last_updated"		"1793432343"
            	"0"
            	{
            		"publishedfileid"		"2045656755"
            		"time_subscribed"		"1793433070"
            		"disabled_locally"		"0"
            	}
            	"1"
            	{
            		"publishedfileid"		"3444909233"
            		"time_subscribed"		"1793432953"
            		"disabled_locally"		"1"
            	}
            }
            """;
        var subs = WorkshopSubscriptions.Parse(vdf).ToList();
        Assert.Equal(2, subs.Count);
        Assert.Equal(2045656755UL, subs[0].PublishedFileId);
        Assert.False(subs[0].DisabledLocally);
        Assert.True(subs[1].DisabledLocally);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1793433070), subs[0].Subscribed);
    }

    [Fact]
    public void MergesAccountsAndIgnoresMissing()
    {
        using var t = new TempDir();
        t.WriteFile("Steam/userdata/1/ugc/550_subscriptions.vdf", "\"subscribedfiles\" { \"0\" { \"publishedfileid\" \"5\" } }");
        t.WriteFile("Steam/userdata/2/ugc/550_subscriptions.vdf", "\"subscribedfiles\" { \"0\" { \"publishedfileid\" \"5\" } \"1\" { \"publishedfileid\" \"6\" } }");
        Directory.CreateDirectory(t.Combine("Steam", "userdata", "3"));
        Assert.Equal(2, WorkshopSubscriptions.Load(t.Combine("Steam")).Count);
    }
}
