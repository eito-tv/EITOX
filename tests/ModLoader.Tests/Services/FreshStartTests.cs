using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Services;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Services;

public sealed class FreshStartTests : IDisposable
{
    private sealed class Monitor : IGameProcessMonitor
    {
        public bool Running { get; set; }

        public bool IsGameRunning() => Running;
    }

    private readonly TempDir _dir = new();
    private readonly Monitor _monitor = new();
    private readonly ModLoaderContext _context;
    private readonly string _mod, _gameInfo;

    public FreshStartTests()
    {
        var steam = FakeSteam.CreateSteam(_dir);
        var root = FakeSteam.CreateGame(steam);
        _mod = Path.Combine(root, "left4dead2", "addons", "workshop", "123456.vpk");
        new RawVpkBuilder().AddText("materials/a.vmt", "a").Build(_mod);
        _context = ModLoaderContext.Create(new AppDataPaths(_dir.Combine("app")), new FakeSteam.FakeRegistry(steam), _monitor);
        _gameInfo = File.ReadAllText(Game.Game.GameInfoPath);
        File.WriteAllText(Game.Game.AutoexecPath, "bind x kill\n");
    }

    private GameServices Game => _context.RequireGame();

    private IReadOnlyList<ModRecord> Scan() => _context.ScanLibraryAsync().GetAwaiter().GetResult();

    /// <summary>A mod in the package and something of «Autoexec», as a player who has been trying things.</summary>
    private void Play()
    {
        var mods = Scan();
        Game.Engine.ApplyVersusSet(mods, [], mods);
        Game.Autoexec.SaveManual("bind x kill\nfps_max 60\n");
        Assert.NotEqual(_gameInfo, File.ReadAllText(Game.Game.GameInfoPath));
    }

    [Fact]
    public void LeavesTheGameAsItWasWithEveryModOff()
    {
        Play();

        var result = Game.FreshStart.Run(Scan);

        Assert.True(result.Whole, string.Join(", ", result.Left));
        Assert.False(result.ForSteam);
        Assert.Equal(_gameInfo, File.ReadAllText(Game.Game.GameInfoPath));
        Assert.False(Game.Engine.GetMountState().IsMounted);
        Assert.Equal("bind x kill\n", File.ReadAllText(Game.Game.AutoexecPath));

        // Off by name: the game switches on by itself the ones that are not in the list.
        Assert.False(AddonListFile.Load(Game.Game.AddonListPath).Get(Scan().Single().AddonListKey));
        Assert.True(File.Exists(_mod));
    }

    [Fact]
    public void OnAGameNobodyTouchedOnlySwitchesTheModsOff()
    {
        var result = Game.FreshStart.Run(Scan);

        Assert.True(result.Whole, string.Join(", ", result.Left));
        Assert.Equal(_gameInfo, File.ReadAllText(Game.Game.GameInfoPath));
        Assert.Equal("bind x kill\n", File.ReadAllText(Game.Game.AutoexecPath));
    }

    [Fact]
    public void APartThatFailsIsToldAndTheOthersAreDone()
    {
        Play();
        using var held = File.Open(Game.Game.AutoexecPath, FileMode.Open, FileAccess.Read, FileShare.None);

        var result = Game.FreshStart.Run(Scan);

        Assert.Equal("Los ajustes de «Autoexec»", Assert.Single(result.Left));
        Assert.Equal(_gameInfo, File.ReadAllText(Game.Game.GameInfoPath));
        Assert.False(AddonListFile.Load(Game.Game.AddonListPath).Get(Scan().Single().AddonListKey));
    }

    [Fact]
    public void WithTheGameOpenNothingChanges()
    {
        Play();
        var mounted = File.ReadAllText(Game.Game.GameInfoPath);
        _monitor.Running = true;

        Assert.Equal(ErrorCode.GameRunning, Assert.Throws<ModLoaderException>(() => Game.FreshStart.Run(Scan)).Code);

        Assert.Equal(mounted, File.ReadAllText(Game.Game.GameInfoPath));
    }

    [Fact]
    public void RepairsTheEasyThingsInOneGo()
    {
        Play();

        // Steam checked the files: the package is there, the game does not use it. And the list names a mod that is gone.
        File.WriteAllText(Game.Game.GameInfoPath, _gameInfo);
        File.WriteAllText(Game.Game.AddonListPath, "\"AddonList\"\n{\n\t\"workshop\\999.vpk\"\t\t\"1\"\n}\n");

        Assert.Equal(2, Game.Diagnostics.RepairEasy(Scan));

        Assert.True(Game.Engine.GetMountState().IsMounted);
        Assert.DoesNotContain(Game.Diagnostics.Run(Scan()).Issues, i => i.IsEasy);
    }

    public void Dispose()
    {
        _context.Dispose();
        _dir.Dispose();
    }
}
