namespace ModLoader.Tests.Install;

/// <summary>What happens to the package behind the back of EITOX. An update of the game, or «verificar archivos», puts gameinfo.txt back as it came and the game stops using the mods.</summary>
public class SteamUpdateTests
{
    [Fact]
    public void OnePressMakesTheGameUseTheModsAgain()
    {
        using var f = new EngineFixture();
        var asItCame = File.ReadAllText(f.Game.GameInfoPath);
        f.AddInstalled("a.vpk", b => b.AddText("scripts/a.txt", "1"));
        f.Engine.Mount(f.Scan());
        var withMods = File.ReadAllText(f.Game.GameInfoPath);
        File.WriteAllText(f.Game.GameInfoPath, asItCame);
        Assert.True(f.Engine.GetMountState().IsInconsistent);

        f.Engine.RepairMountMarks();

        Assert.Equal(withMods, File.ReadAllText(f.Game.GameInfoPath));
        Assert.True(f.Engine.GetMountState().IsMounted);
    }

    [Fact]
    public void ThePackageIsRecognisedByItsMarkWhenEitoxStartsWithoutItsData()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("scripts/a.txt", "1"));
        f.Engine.Mount(f.Scan());
        f.Ownership.Unregister(f.Engine.MountDir); // another disk, or EITOX installed again
        f.Ownership.SetPackage(null);

        Assert.True(f.Engine.GetMountState().IsMounted);
        Assert.Equal(["local/a.vpk"], f.Engine.GetMountState().ModIds);

        f.Engine.Unmount();
        Assert.False(File.Exists(Path.Combine(f.Engine.MountDir, ModLoader.Install.InstallEngine.PakName)));
    }

    [Fact]
    public void WithoutThePackageFileThereIsNothingToUseAndNothingIsLeftBehind()
    {
        using var f = new EngineFixture();
        var asItCame = File.ReadAllText(f.Game.GameInfoPath);
        f.AddInstalled("a.vpk", b => b.AddText("scripts/a.txt", "1"));
        f.Engine.Mount(f.Scan());
        File.WriteAllText(f.Game.GameInfoPath, asItCame);
        File.Delete(Path.Combine(f.Engine.MountDir, ModLoader.Install.InstallEngine.PakName));

        f.Engine.RepairMountMarks();

        Assert.Equal(asItCame, File.ReadAllText(f.Game.GameInfoPath));
        Assert.False(f.Engine.GetMountState().FolderPresent);
    }
}
