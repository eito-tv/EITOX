using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services.SteamLook;
using ModLoader.Steam;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests;

/// <summary>«Saltar la intro»: the game opens without its video, and what the player has written in Steam still counts.</summary>
public sealed class SteamLaunchTests : IDisposable
{
    private readonly TempDir _tmp = new();

    public void Dispose() => _tmp.Dispose();

    private void Account(string id, string? options, int daysAgo)
    {
        var path = _tmp.Combine("userdata", id, "config", "localconfig.vdf");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var line = options is null ? string.Empty : $"\"LaunchOptions\" \"{options}\"";
        File.WriteAllText(path, $$"""
            "UserLocalConfigStore" { "Software" { "Valve" { "Steam" { "apps" { "440" { "LaunchOptions" "-otro" } "550" { "LastPlayed" "1" {{line}} } } } } } }
            """);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-daysAgo));
    }

    [Fact]
    public void TheOptionsAreTheOnesOfTheLastAccountUsed()
    {
        Account("1", "-vieja", daysAgo: 30);
        Account("2", "-console -novid", daysAgo: 0);

        Assert.Equal("-console -novid", SteamLaunch.OwnOptions(_tmp.Path, 550));
    }

    [Fact]
    public void WithoutSteamOrWithoutOptionsThereAreNone()
    {
        Assert.Empty(SteamLaunch.OwnOptions(null, 550));
        Assert.Empty(SteamLaunch.OwnOptions(_tmp.Path, 550));
        Account("1", null, daysAgo: 0);
        Assert.Empty(SteamLaunch.OwnOptions(_tmp.Path, 550));
        File.WriteAllText(_tmp.Combine("userdata", "1", "config", "localconfig.vdf"), "\"roto\" {{{");
        Assert.Empty(SteamLaunch.OwnOptions(_tmp.Path, 550));
    }

    [Theory]
    [InlineData("-console -NoVid", true)]
    [InlineData("-novidia", false)]
    [InlineData("", false)]
    public void ItIsKnownWhenSteamAlreadySkipsIt(string options, bool skips) => Assert.Equal(skips, SteamLaunch.SkipsIntro(options));

    [Theory]
    [InlineData("-console -novid +exec mio", "-console +exec mio")]
    [InlineData("-NoVid", "")]
    [InlineData("-novid -novid -high", "-high")]
    [InlineData("gamemode %command% -novid", "gamemode %command%")]
    [InlineData("+name \\\"a -novida\\\" -novid", "+name \\\"a -novida\\\"")]
    public void TheVideoComesBackAndNothingElseOfSteamChanges(string options, string left)
    {
        string File(string o) => $$"""
            "UserLocalConfigStore"
            {
            	"friends" { "PersonaName" "Ni\u00f1o \"-novid\" { 550" }
            	"Software" { "valve" { "Steam" {
            		"LaunchOptions"		"-novid"
            		"Apps" { "440" { "LaunchOptions" "-novid" } "550" { "cloud" { "LaunchOptions" "-novid" } "LaunchOptions"		"{{o}}" "LastPlayed" "1" } "5500" { "LaunchOptions" "-novid" } }
            	} } }
            }
            """;

        Assert.Equal(File(left), SteamLaunch.WithIntro(File(options), 550));
    }

    [Fact]
    public void AConfigurationThatDoesNotSkipItIsLeftAsItIs()
    {
        Assert.Null(SteamLaunch.WithIntro("\"UserLocalConfigStore\" { \"Software\" { \"Valve\" { \"Steam\" { \"apps\" { \"550\" { \"LaunchOptions\" \"-console\" } } } } } }", 550));
        Assert.Null(SteamLaunch.WithIntro("\"UserLocalConfigStore\" { \"Software\" {", 550));
        Assert.Null(SteamLaunch.WithIntro("\"roto", 550));
        Assert.Null(SteamLaunch.WithIntro(string.Empty, 550));
    }

    [Fact]
    public async Task WithSteamClosedTheVideoComesBackAndACopyIsKept()
    {
        Account("1", "-vieja -novid", daysAgo: 30);
        Account("2", "-console -novid", daysAgo: 0);
        var file = _tmp.Combine("userdata", "2", "config", "localconfig.vdf");
        var before = File.ReadAllBytes(file);
        var steam = new SteamLocator(new FakeSteam.FakeRegistry(_tmp.Path));
        var paths = new AppDataPaths(_tmp.Combine("datos"));
        var intro = new SteamIntro(steam, new SteamClient(steam), paths, new MemoryOperationLog());

        Assert.True(intro.IsSkipped);
        await intro.ShowAgainAsync();

        Assert.False(intro.IsSkipped);
        Assert.Equal("-console", SteamLaunch.OwnOptions(_tmp.Path, 550));
        Assert.Contains("-vieja -novid", File.ReadAllText(_tmp.Combine("userdata", "1", "config", "localconfig.vdf")), StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllBytes(Directory.EnumerateFiles(paths.Storage, "localconfig.vdf", SearchOption.AllDirectories).Single()));
        await intro.ShowAgainAsync(); // twice does nothing
    }

    [Fact]
    public void SkippingItKeepsTheOptionsOfThePlayer()
    {
        Assert.Equal("-applaunch 550 -novid", SteamLaunch.WithoutIntro(550, ""));
        Assert.Equal("-applaunch 550 -console +exec mio -novid", SteamLaunch.WithoutIntro(550, " -console +exec mio "));
        // A wrapper («programa %command%») is for Steam alone: it cannot go in the line of the game.
        Assert.Equal("-applaunch 550 -novid", SteamLaunch.WithoutIntro(550, "gamemode %command% -console"));
    }
}
