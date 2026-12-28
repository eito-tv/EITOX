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

    [Fact]
    public void SkippingItKeepsTheOptionsOfThePlayer()
    {
        Assert.Equal("-applaunch 550 -novid", SteamLaunch.WithoutIntro(550, ""));
        Assert.Equal("-applaunch 550 -console +exec mio -novid", SteamLaunch.WithoutIntro(550, " -console +exec mio "));
        // A wrapper («programa %command%») is for Steam alone: it cannot go in the line of the game.
        Assert.Equal("-applaunch 550 -novid", SteamLaunch.WithoutIntro(550, "gamemode %command% -console"));
    }
}
