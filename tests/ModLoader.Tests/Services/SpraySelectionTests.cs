using ModLoader.Core;
using ModLoader.Services;
using ModLoader.Tests.Install;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Services;

/// <summary>Which spray the game uses: read from and written to the EITOX block of autoexec.cfg, with config.cfg as the game's own answer.</summary>
public class SpraySelectionTests
{
    private static (GameServices Game, string Cfg) NewGame(ModLoaderContext ctx)
    {
        var gs = ctx.RequireGame();
        Directory.CreateDirectory(gs.Game.CfgDir);
        return (gs, gs.Game.CfgDir);
    }

    private static ModLoaderContext NewContext(TempDir t)
    {
        var root = FakeSteam.CreateGame(t.Combine("lib"));
        var ctx = ModLoaderContext.Create(new AppDataPaths(t.Combine("app")), new FakeSteam.FakeRegistry(null), new EngineFixture.FakeMonitor());
        ctx.SetCustomGamePath(root);
        return ctx;
    }

    [Fact]
    public void UsingASprayWritesItsLineAndKeepsTheUsersAutoexec()
    {
        using var t = new TempDir();
        using var ctx = NewContext(t);
        var (gs, _) = NewGame(ctx);
        File.WriteAllText(gs.Game.AutoexecPath, "fps_max 300\r\nbind \"f\" \"impulse 100\"\r\n");
        Assert.Null(gs.SpraySelection.Current());

        gs.SpraySelection.Use("mi_spray");
        gs.SpraySelection.Use("otro");

        var text = File.ReadAllText(gs.Game.AutoexecPath);
        Assert.Equal("otro", gs.SpraySelection.Current());
        Assert.Contains("cl_logofile \"materials/vgui/logos/custom/otro.vtf\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("mi_spray", text, StringComparison.Ordinal);
        Assert.StartsWith("fps_max 300", text, StringComparison.Ordinal);
        Assert.Contains("impulse 100", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("cl_logofile \"materials/vgui/logos/custom/bocchi.vtf\"", "bocchi")]
    [InlineData("cl_logofile \"materials\\vgui\\logos\\custom\\bocchi.vtf\"", "bocchi")]
    [InlineData("volume \"0.5\"", null)]
    public void WithoutAChoiceOfEitoxTheOneTheGameSavedCounts(string line, string? expected)
    {
        using var t = new TempDir();
        using var ctx = NewContext(t);
        var (gs, cfg) = NewGame(ctx);
        File.WriteAllText(Path.Combine(cfg, "config.cfg"), $"unbindall\r\n{line}\r\nname \"Eito\"\r\n");

        Assert.Equal(expected, gs.SpraySelection.Current());

        gs.SpraySelection.Use("mi_spray");
        Assert.Equal("mi_spray", gs.SpraySelection.Current());
    }

    [Fact]
    public void ForgettingOnlyDropsTheSprayThatIsChosen()
    {
        using var t = new TempDir();
        using var ctx = NewContext(t);
        var (gs, _) = NewGame(ctx);
        gs.SpraySelection.Use("mi_spray_2");

        gs.SpraySelection.Forget("spray_2");
        gs.SpraySelection.Forget("mi_spray");
        Assert.Equal("mi_spray_2", gs.SpraySelection.Current());

        gs.SpraySelection.Forget("MI_SPRAY_2");
        Assert.Null(gs.SpraySelection.Current());
    }
}
