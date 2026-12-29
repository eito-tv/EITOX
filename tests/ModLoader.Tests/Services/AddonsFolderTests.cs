using ModLoader.Core;
using ModLoader.Services.Mods;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Services;

/// <summary>What changed in the folders of the game while the player was somewhere else (Steam, a browser, the game).</summary>
public class AddonsFolderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TheMarkOnlyChangesWhenAModComesGoesOrChanges()
    {
        using var dir = new TempDir();
        var game = new GameInstallation(FakeSteam.CreateGame(dir.Combine("lib")), GameSource.Custom, true);
        var empty = AddonsFolder.Mark(game);

        File.WriteAllText(Path.Combine(game.WorkshopDir, "111.jpg"), "foto");
        Assert.Equal(empty, AddonsFolder.Mark(game));

        var mod = Path.Combine(game.WorkshopDir, "111.vpk");
        File.WriteAllText(mod, "x");
        var one = AddonsFolder.Mark(game);
        Assert.NotEqual(empty, one);
        Assert.Equal(one, AddonsFolder.Mark(game));

        File.WriteAllText(mod, "más largo");
        Assert.NotEqual(one, AddonsFolder.Mark(game));

        File.Delete(mod);
        Assert.Equal(empty, AddonsFolder.Mark(game));
    }

    [Fact]
    public void WithoutTheFoldersThereIsNothingAndNoError()
    {
        using var dir = new TempDir();
        Assert.Equal(string.Empty, AddonsFolder.Mark(new GameInstallation(dir.Combine("nada"), GameSource.Custom, true)));
    }

    [Fact]
    public void TheModsJustSubscribedAndNotDownloadedAreWaiting()
    {
        using var dir = new TempDir();
        var game = new GameInstallation(FakeSteam.CreateGame(dir.Combine("lib")), GameSource.Custom, true);
        File.WriteAllText(Path.Combine(game.WorkshopDir, "1.vpk"), "x");
        var steam = dir.Combine("Steam");
        Subscriptions(dir, "10", Now.AddHours(-1), (1, Now.AddHours(-2)), (2, Now.AddHours(-1)), (3, Now.AddMonths(-3)));

        // Another account of the same computer, not used lately: its mods are nobody's business here.
        Subscriptions(dir, "20", Now.AddMonths(-2), (7, Now.AddHours(-1)));

        Assert.Equal([2UL], AddonsFolder.Waiting(steam, game, Now));
        Assert.Empty(AddonsFolder.Waiting(null, game, Now));
        Assert.Empty(AddonsFolder.Waiting(dir.Combine("otro"), game, Now));
    }

    private static void Subscriptions(TempDir dir, string account, DateTimeOffset written, params (int Id, DateTimeOffset When)[] mods)
    {
        var body = string.Join("\n", mods.Select((m, i) => $"\"{i}\" {{ \"publishedfileid\" \"{m.Id}\" \"time_subscribed\" \"{m.When.ToUnixTimeSeconds()}\" }}"));
        var file = dir.WriteFile($"Steam/userdata/{account}/ugc/550_subscriptions.vdf", $"\"subscribedfiles\" {{ {body} }}");
        File.SetLastWriteTimeUtc(file, written.UtcDateTime);
    }
}
